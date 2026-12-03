namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;

    /// <summary>
    /// Provides pooled <see cref="CallStackItem"/> instances to reduce allocations in the VM hot path.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every function call in the interpreter creates a new <see cref="CallStackItem"/> for tracking
    /// locals, closures, error handlers, and debugging information. This pool reuses these objects
    /// to avoid heap allocations on each call.
    /// </para>
    /// <para>
    /// The pool is a bounded process-wide multi-producer/multi-consumer ring. Slots are allocated
    /// once with the type, so steady-state rent/return cycles allocate nothing. Trim operations
    /// drain the ring immediately and are serialized with each other, so a critical trim can never
    /// race an idle trim and leave retained frames behind.
    /// </para>
    /// <para>
    /// Usage pattern with automatic cleanup:
    /// </para>
    /// <code>
    /// using (PooledResource&lt;CallStackItem&gt; pooled = CallStackItemPool.Get(out CallStackItem item))
    /// {
    ///     item.BasePointer = currentBase;
    ///     item.ReturnAddress = returnAddr;
    ///     // ...use item...
    /// } // Automatically returned to pool here
    /// </code>
    /// </remarks>
    internal static class CallStackItemPool
    {
        internal const int MaxPoolSize = 64;
        internal const int MaxRetainedLocalScopeSize = 16;
        private const int EstimatedItemBytes = 128;
        private const int EstimatedValueSlotBytes = 48;
        private const int LocalScopeHeaderBytes = 24;
        private const int SlotMask = MaxPoolSize - 1;
        private static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(60);

        [ThreadStatic]
        private static long LocalScopeRentalCount;

        internal static long LocalScopeRentalCountForTests
        {
            get { return LocalScopeRentalCount; }
        }

        internal static void ResetLocalScopeRentalCountForTests()
        {
            LocalScopeRentalCount = 0;
        }

        internal static void RecordLocalScopeRentalForTests()
        {
            LocalScopeRentalCount++;
        }

        private static readonly Action<CallStackItem> ReturnToPool = item => Return(item);

        // Bounded MPMC ring (Vyukov). Like every lock-free ring, a producer claims a position and
        // publishes the slot through its sequence number; a consumer claims a position and releases
        // the slot for the next lap. Positions and sequences wrap after int.MaxValue operations and
        // are compared as unchecked differences, so wrapping stays correct.
        private static readonly Slot[] Slots = CreateSlots();

        // Host-only; serializes idle and critical trims so a critical trim always sees every frame
        // that a concurrent idle trim decided to keep.
        private static readonly object TrimSyncRoot = new();
        private static long EnqueuePosition;
        private static long DequeuePosition;
        private static long TrimCount;
        private static long DroppedCount;
        private static long PeakRetainedBytes;

        static CallStackItemPool()
        {
            SharedPoolRegistry.Register(new CallStackItemPoolTrimTarget());
        }

        private struct Slot
        {
            internal PoolEntry _entry;
            internal long _sequence;
        }

        private readonly struct PoolEntry
        {
            internal PoolEntry(CallStackItem item, long returnedAt, int scopeBytes)
            {
                Item = item;
                ReturnedAt = returnedAt;
                ScopeBytes = scopeBytes;
            }

            internal CallStackItem Item { get; }

            internal long ReturnedAt { get; }

            internal int ScopeBytes { get; }
        }

        private sealed class CallStackItemPoolTrimTarget : IPoolTrimTarget
        {
            public string Name
            {
                get { return nameof(CallStackItemPool); }
            }

            public PoolStatistics GetStatistics()
            {
                return CallStackItemPool.GetStatistics();
            }

            public PoolTrimResult Trim(PoolTrimLevel level)
            {
                return CallStackItemPool.Trim(level);
            }
        }

        private static Slot[] CreateSlots()
        {
            Slot[] slots = new Slot[MaxPoolSize];
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i]._sequence = i;
            }

            return slots;
        }

        /// <summary>
        /// Gets a pooled <see cref="CallStackItem"/> and outputs it for immediate use.
        /// </summary>
        /// <param name="item">The rented call stack item, reset to default state.</param>
        /// <returns>A <see cref="PooledResource{T}"/> that returns the item to the pool when disposed.</returns>
        public static PooledResource<CallStackItem> Get(out CallStackItem item)
        {
            item = Rent();
            return new PooledResource<CallStackItem>(item, ReturnToPool);
        }

        /// <summary>
        /// Rents a <see cref="CallStackItem"/> from the pool.
        /// </summary>
        /// <returns>A pooled or new call stack item, reset to default state.</returns>
        /// <remarks>
        /// Always pair with <see cref="Return"/> to avoid memory leaks.
        /// Prefer using the <see cref="Get(out CallStackItem)"/> method with a using statement instead.
        /// </remarks>
        public static CallStackItem Rent()
        {
            if (TryDequeue(out PoolEntry entry))
            {
                return entry.Item;
            }

            return new CallStackItem();
        }

        /// <summary>
        /// Returns a rented <see cref="CallStackItem"/> to the pool for reuse.
        /// </summary>
        /// <param name="item">The item to return. May be null (no-op).</param>
        public static void Return(CallStackItem item)
        {
            if (item == null)
            {
                return;
            }

            item.Reset();

            int scopeBytes = GetRetainedLocalScopeBytes(item);
            if (!TryEnqueue(item, SharedPoolRegistry.Clock.GetTimestamp(), scopeBytes))
            {
                Interlocked.Increment(ref DroppedCount);
            }
        }

        private static bool TryEnqueue(CallStackItem item, long returnedAt, int scopeBytes)
        {
            long position = Volatile.Read(ref EnqueuePosition);
            while (true)
            {
                int index = (int)(position & SlotMask);
                long sequence = Volatile.Read(ref Slots[index]._sequence);
                long difference = unchecked(sequence - position);
                if (difference == 0)
                {
                    if (
                        Interlocked.CompareExchange(
                            ref EnqueuePosition,
                            unchecked(position + 1),
                            position
                        ) == position
                    )
                    {
                        Slots[index]._entry = new PoolEntry(item, returnedAt, scopeBytes);
                        Volatile.Write(ref Slots[index]._sequence, unchecked(position + 1));
                        return true;
                    }

                    position = Volatile.Read(ref EnqueuePosition);
                }
                else if (difference < 0)
                {
                    return false;
                }
                else
                {
                    position = Volatile.Read(ref EnqueuePosition);
                }
            }
        }

        private static bool TryDequeueForTrim(out PoolEntry entry)
        {
            // A producer can pause between claiming a position and publishing the slot. Its critical
            // section only stores the entry and a volatile sequence, so wait it out (yielding to the
            // scheduler after a short spin) instead of reporting the ring empty while published
            // frames sit behind the unpublished slot. This matches the old cache lock, which also
            // waited for an in-flight return before a trim could report completion.
            SpinWait spin = default;
            while (true)
            {
                if (TryDequeue(out entry))
                {
                    return true;
                }

                if (Volatile.Read(ref EnqueuePosition) == Volatile.Read(ref DequeuePosition))
                {
                    return false;
                }

                spin.SpinOnce();
            }
        }

        private static bool TryDequeue(out PoolEntry entry)
        {
            long position = Volatile.Read(ref DequeuePosition);
            while (true)
            {
                int index = (int)(position & SlotMask);
                long sequence = Volatile.Read(ref Slots[index]._sequence);
                long difference = unchecked(sequence - (position + 1));
                if (difference == 0)
                {
                    if (
                        Interlocked.CompareExchange(
                            ref DequeuePosition,
                            unchecked(position + 1),
                            position
                        ) == position
                    )
                    {
                        entry = Slots[index]._entry;
                        Slots[index]._entry = default;
                        Volatile.Write(
                            ref Slots[index]._sequence,
                            unchecked(position + MaxPoolSize)
                        );
                        return true;
                    }

                    position = Volatile.Read(ref DequeuePosition);
                }
                else if (difference < 0)
                {
                    entry = default;
                    return false;
                }
                else
                {
                    position = Volatile.Read(ref DequeuePosition);
                }
            }
        }

        private static long EstimateLocalScopeBytes(int length)
        {
            return LocalScopeHeaderBytes + ((long)length * EstimatedValueSlotBytes);
        }

        private static int GetRetainedLocalScopeBytes(CallStackItem item)
        {
            if (
                item.LocalScope == null
                || item.LocalScope.Length == 0
                || item.LocalScope.Length > MaxRetainedLocalScopeSize
            )
            {
                return 0;
            }

            return (int)EstimateLocalScopeBytes(item.LocalScope.Length);
        }

        internal static PoolStatistics GetStatistics()
        {
            long enqueuePosition = Volatile.Read(ref EnqueuePosition);
            long dequeuePosition = Volatile.Read(ref DequeuePosition);
            long retained = unchecked(enqueuePosition - dequeuePosition);
            if (retained < 0 || retained > MaxPoolSize)
            {
                retained = Math.Min(Math.Max(retained, 0L), MaxPoolSize);
            }

            int retainedCount = (int)retained;
            long retainedScopeBytes = 0L;
            for (int i = 0; i < retainedCount; i++)
            {
                int index = (int)(unchecked(dequeuePosition + i) & SlotMask);
                retainedScopeBytes += Slots[index]._entry.ScopeBytes;
            }

            long retainedBytes = ((long)retainedCount * EstimatedItemBytes) + retainedScopeBytes;
            UpdatePeak(ref PeakRetainedBytes, retainedBytes);
            return new PoolStatistics(
                nameof(CallStackItemPool),
                retainedCount,
                retainedBytes,
                Volatile.Read(ref PeakRetainedBytes),
                Volatile.Read(ref TrimCount),
                Volatile.Read(ref DroppedCount)
            );
        }

        internal static PoolTrimResult Trim(PoolTrimLevel level)
        {
            lock (TrimSyncRoot)
            {
                Interlocked.Increment(ref TrimCount);
                return level == PoolTrimLevel.Idle ? TrimIdle() : TrimCritical();
            }
        }

        private static PoolTrimResult TrimCritical()
        {
            int trimmedCount = 0;
            long trimmedScopeBytes = 0L;
            for (int remaining = MaxPoolSize; remaining > 0; remaining--)
            {
                if (!TryDequeueForTrim(out PoolEntry entry))
                {
                    break;
                }

                trimmedCount++;
                trimmedScopeBytes += entry.ScopeBytes;
            }

            if (trimmedCount > 0)
            {
                Interlocked.Add(ref DroppedCount, trimmedCount);
            }

            return new PoolTrimResult(
                trimmedCount,
                ((long)trimmedCount * EstimatedItemBytes) + trimmedScopeBytes
            );
        }

        private static PoolTrimResult TrimIdle()
        {
            long now = SharedPoolRegistry.Clock.GetTimestamp();
            long idleTimeoutTicks = SharedPoolRegistry.Clock.ToTimestampTicks(IdleTimeout);
            List<PoolEntry> kept = new();
            int trimmedCount = 0;
            long trimmedScopeBytes = 0L;
            for (int remaining = MaxPoolSize; remaining > 0; remaining--)
            {
                if (!TryDequeueForTrim(out PoolEntry entry))
                {
                    break;
                }

                if (now - entry.ReturnedAt >= idleTimeoutTicks)
                {
                    trimmedCount++;
                    trimmedScopeBytes += entry.ScopeBytes;
                }
                else
                {
                    kept.Add(entry);
                }
            }

            for (int i = 0; i < kept.Count; i++)
            {
                PoolEntry entry = kept[i];
                if (!TryEnqueue(entry.Item, entry.ReturnedAt, entry.ScopeBytes))
                {
                    // A concurrent return can refill the ring while kept entries are re-enqueued.
                    // Those frames are still released rather than retained.
                    trimmedCount++;
                    trimmedScopeBytes += entry.ScopeBytes;
                }
            }

            if (trimmedCount > 0)
            {
                Interlocked.Add(ref DroppedCount, trimmedCount);
            }

            return new PoolTrimResult(
                trimmedCount,
                ((long)trimmedCount * EstimatedItemBytes) + trimmedScopeBytes
            );
        }

        private static void UpdatePeak(ref long target, long value)
        {
            long snapshot;
            do
            {
                snapshot = Volatile.Read(ref target);
                if (value <= snapshot)
                {
                    return;
                }
            } while (Interlocked.CompareExchange(ref target, value, snapshot) != snapshot);
        }
    }
}
