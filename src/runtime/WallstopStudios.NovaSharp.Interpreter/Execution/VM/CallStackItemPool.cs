namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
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
    /// The pool is a bounded process-wide LIFO backed by a fixed array allocated once with the type,
    /// so steady-state rent/return cycles allocate nothing. A short user-space spin lock guards the
    /// array; trims take the same lock, so critical and idle trims cannot interleave and statistics
    /// observe one consistent state. If a thread is aborted while holding the lock, the normal
    /// exception unwinding releases it, and an abandoned frame simply is not retained.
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
        private static readonly CallStackItem[] Items = new CallStackItem[MaxPoolSize];
        private static readonly long[] ReturnedAt = new long[MaxPoolSize];
        private static readonly int[] RetainedScopeBytesBySlot = new int[MaxPoolSize];
        private static SpinLock PoolLock = new(enableThreadOwnerTracking: false);
        private static int Count;
        private static long RetainedScopeBytes;
        private static long TrimCount;
        private static long DroppedCount;
        private static long PeakRetainedBytes;

        static CallStackItemPool()
        {
            SharedPoolRegistry.Register(new CallStackItemPoolTrimTarget());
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
            CallStackItem item = null;
            // Defer thread aborts while the stack is mutated, so a partially applied update can
            // never duplicate or lose a pooled frame.
            Thread.BeginCriticalRegion();
            bool lockTaken = false;
            try
            {
                PoolLock.Enter(ref lockTaken);
                if (Count > 0)
                {
                    Count--;
                    int index = Count;
                    item = Items[index];
                    Items[index] = null;
                    ReturnedAt[index] = 0L;
                    RetainedScopeBytes -= RetainedScopeBytesBySlot[index];
                    RetainedScopeBytesBySlot[index] = 0;
                }
            }
            finally
            {
                if (lockTaken)
                {
                    PoolLock.Exit();
                }

                Thread.EndCriticalRegion();
            }

            return item ?? new CallStackItem();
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
            long returnedAt = SharedPoolRegistry.Clock.GetTimestamp();

            // Defer thread aborts while the stack is mutated, so a partially applied update can
            // never duplicate or lose a pooled frame.
            Thread.BeginCriticalRegion();
            bool lockTaken = false;
            try
            {
                PoolLock.Enter(ref lockTaken);
                if (Count >= MaxPoolSize)
                {
                    DroppedCount++;
                    return;
                }

                int index = Count;
                Items[index] = item;
                ReturnedAt[index] = returnedAt;
                RetainedScopeBytesBySlot[index] = scopeBytes;
                RetainedScopeBytes += scopeBytes;
                Count++;

                long retainedBytes = ((long)Count * EstimatedItemBytes) + RetainedScopeBytes;
                if (retainedBytes > PeakRetainedBytes)
                {
                    PeakRetainedBytes = retainedBytes;
                }
            }
            finally
            {
                if (lockTaken)
                {
                    PoolLock.Exit();
                }

                Thread.EndCriticalRegion();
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
            Thread.BeginCriticalRegion();
            bool lockTaken = false;
            try
            {
                PoolLock.Enter(ref lockTaken);
                long retainedBytes = ((long)Count * EstimatedItemBytes) + RetainedScopeBytes;
                if (retainedBytes > PeakRetainedBytes)
                {
                    PeakRetainedBytes = retainedBytes;
                }

                return new PoolStatistics(
                    nameof(CallStackItemPool),
                    Count,
                    retainedBytes,
                    PeakRetainedBytes,
                    TrimCount,
                    DroppedCount
                );
            }
            finally
            {
                if (lockTaken)
                {
                    PoolLock.Exit();
                }

                Thread.EndCriticalRegion();
            }
        }

        internal static PoolTrimResult Trim(PoolTrimLevel level)
        {
            // Defer thread aborts for the whole drain; an idle trim moves entries, and a half
            // applied move could leave the same frame in two slots.
            Thread.BeginCriticalRegion();
            bool lockTaken = false;
            try
            {
                PoolLock.Enter(ref lockTaken);
                TrimCount++;
                return level == PoolTrimLevel.Idle ? TrimIdleLocked() : TrimCriticalLocked();
            }
            finally
            {
                if (lockTaken)
                {
                    PoolLock.Exit();
                }

                Thread.EndCriticalRegion();
            }
        }

        private static PoolTrimResult TrimCriticalLocked()
        {
            int trimmedCount = Count;
            long trimmedScopeBytes = RetainedScopeBytes;
            for (int i = 0; i < Count; i++)
            {
                Items[i] = null;
                ReturnedAt[i] = 0L;
                RetainedScopeBytesBySlot[i] = 0;
            }

            Count = 0;
            RetainedScopeBytes = 0L;
            DroppedCount += trimmedCount;
            return new PoolTrimResult(
                trimmedCount,
                ((long)trimmedCount * EstimatedItemBytes) + trimmedScopeBytes
            );
        }

        private static PoolTrimResult TrimIdleLocked()
        {
            long now = SharedPoolRegistry.Clock.GetTimestamp();
            long idleTimeoutTicks = SharedPoolRegistry.Clock.ToTimestampTicks(IdleTimeout);
            int keptCount = 0;
            int trimmedCount = 0;
            long trimmedScopeBytes = 0L;
            for (int i = 0; i < Count; i++)
            {
                if (now - ReturnedAt[i] >= idleTimeoutTicks)
                {
                    trimmedCount++;
                    trimmedScopeBytes += RetainedScopeBytesBySlot[i];
                    Items[i] = null;
                    ReturnedAt[i] = 0L;
                    RetainedScopeBytesBySlot[i] = 0;
                    continue;
                }

                if (keptCount != i)
                {
                    Items[keptCount] = Items[i];
                    ReturnedAt[keptCount] = ReturnedAt[i];
                    RetainedScopeBytesBySlot[keptCount] = RetainedScopeBytesBySlot[i];
                    Items[i] = null;
                    ReturnedAt[i] = 0L;
                    RetainedScopeBytesBySlot[i] = 0;
                }

                keptCount++;
            }

            Count = keptCount;
            RetainedScopeBytes -= trimmedScopeBytes;
            DroppedCount += trimmedCount;
            return new PoolTrimResult(
                trimmedCount,
                ((long)trimmedCount * EstimatedItemBytes) + trimmedScopeBytes
            );
        }
    }
}
