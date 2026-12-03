namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
    using System.Collections.Concurrent;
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
    /// The pool is a bounded process-wide <see cref="ConcurrentQueue{T}"/>. Rent/Return are lock-free
    /// and trim operations drain the queue immediately, so critical/idle trim keeps its process-wide
    /// contract without a thread-local window or a Monitor lock.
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
        private static readonly ConcurrentQueue<PoolEntry> Pool = new();
        private static int RetainedCount;
        private static long TrimCount;
        private static long DroppedCount;
        private static long PeakRetainedBytes;

        static CallStackItemPool()
        {
            SharedPoolRegistry.Register(new CallStackItemPoolTrimTarget());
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
            if (Pool.TryDequeue(out PoolEntry entry))
            {
                Interlocked.Decrement(ref RetainedCount);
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

            // Reserve a slot before enqueueing so concurrent returns can never exceed the cap.
            int reserved = Interlocked.Increment(ref RetainedCount);
            if (reserved <= MaxPoolSize)
            {
                int scopeBytes = GetRetainedLocalScopeBytes(item);
                Pool.Enqueue(
                    new PoolEntry(item, SharedPoolRegistry.Clock.GetTimestamp(), scopeBytes)
                );
                return;
            }

            Interlocked.Decrement(ref RetainedCount);
            Interlocked.Increment(ref DroppedCount);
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
            PoolEntry[] entries = Pool.ToArray();
            int retainedCount = entries.Length;
            long retainedScopeBytes = 0L;
            for (int i = 0; i < entries.Length; i++)
            {
                retainedScopeBytes += entries[i].ScopeBytes;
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
            Interlocked.Increment(ref TrimCount);
            return level == PoolTrimLevel.Idle ? TrimIdle() : TrimCritical();
        }

        private static PoolTrimResult TrimCritical()
        {
            int trimmedCount = 0;
            long trimmedScopeBytes = 0L;
            while (Pool.TryDequeue(out PoolEntry entry))
            {
                trimmedCount++;
                trimmedScopeBytes += entry.ScopeBytes;
            }

            if (trimmedCount > 0)
            {
                Interlocked.Add(ref RetainedCount, -trimmedCount);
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
            while (Pool.TryDequeue(out PoolEntry entry))
            {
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
                Pool.Enqueue(kept[i]);
            }

            if (trimmedCount > 0)
            {
                Interlocked.Add(ref RetainedCount, -trimmedCount);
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
