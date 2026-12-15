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
    /// observe one consistent state. Mutations shrink the visible range before clearing or moving
    /// slots, so a thread abort can only make a frame invisible, never visible twice; an abandoned
    /// frame is simply not retained.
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
        internal const int MaxPoolSize = 256;
        internal const int MaxRetainedLocalScopeSize = 16;
        internal const int EstimatedItemBytes = 128;
        private const int EstimatedValueSlotBytes = 48;
        private const int LocalScopeHeaderBytes = 24;
        internal const int MaxRetainedLocalScopeBytes =
            LocalScopeHeaderBytes + (MaxRetainedLocalScopeSize * EstimatedValueSlotBytes);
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
            int rentedIndex = -1;
            bool completed = false;
            bool lockTaken = false;
            try
            {
                PoolLock.Enter(ref lockTaken);
                if (Count > 0)
                {
                    int index = Count - 1;
                    rentedIndex = index;
                    item = Items[index];
                    Count = index;
                    Items[index] = null;
                    ReturnedAt[index] = 0L;
                    RetainedScopeBytes -= RetainedScopeBytesBySlot[index];
                    RetainedScopeBytesBySlot[index] = 0;
                }

                completed = true;
            }
            finally
            {
                if (lockTaken)
                {
                    if (!completed && rentedIndex >= 0 && rentedIndex >= Count)
                    {
                        // The slot is already outside the visible range; drop its reference and
                        // heal accounting instead of leaving the frame retained until a trim.
                        Items[rentedIndex] = null;
                        ReturnedAt[rentedIndex] = 0L;
                        RetainedScopeBytesBySlot[rentedIndex] = 0;
                        ReconcileRetainedBytesLocked();
                    }

                    PoolLock.Exit();
                }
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
            ReturnAlreadyReset(item);
        }

        /// <summary>
        /// Returns a <see cref="CallStackItem"/> whose fields and retained scope were already reset
        /// to the pool without resetting it a second time.
        /// </summary>
        /// <param name="item">The already-reset item to return. May be null (no-op).</param>
        /// <remarks>
        /// The caller must exclusively own <paramref name="item"/>, and
        /// <see cref="CallStackItem.Reset"/> must already have cleared its fields and retained
        /// scope. Passing a live frame would leak Lua references into the shared pool.
        /// </remarks>
        internal static void ReturnAlreadyReset(CallStackItem item)
        {
            if (item == null)
            {
                return;
            }

            int scopeBytes = GetRetainedLocalScopeBytes(item);
            int publishedIndex = -1;
            bool completed = false;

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
                publishedIndex = index;
                ReturnedAt[index] = SharedPoolRegistry.Clock.GetTimestamp();
                RetainedScopeBytesBySlot[index] = scopeBytes;
                Items[index] = item;

                // Count moves last, so it never includes a slot whose frame or metadata is only
                // partially published. An abort before this write leaves the frame just outside the
                // visible range, where rent ignores it and the next trim clears it.
                Count = index + 1;
                RetainedScopeBytes += scopeBytes;

                long retainedBytes = ((long)Count * EstimatedItemBytes) + RetainedScopeBytes;
                if (retainedBytes > PeakRetainedBytes)
                {
                    PeakRetainedBytes = retainedBytes;
                }

                completed = true;
            }
            finally
            {
                if (lockTaken)
                {
                    if (!completed && publishedIndex >= 0)
                    {
                        if (publishedIndex >= Count)
                        {
                            // The frame never became visible; drop its reference immediately.
                            Items[publishedIndex] = null;
                            ReturnedAt[publishedIndex] = 0L;
                            RetainedScopeBytesBySlot[publishedIndex] = 0;
                        }
                        else
                        {
                            ReconcileRetainedBytesLocked();
                        }
                    }

                    PoolLock.Exit();
                }
            }
        }

        private static void ReconcileRetainedBytesLocked()
        {
            long retainedScopeBytes = 0L;
            for (int i = 0; i < Count; i++)
            {
                retainedScopeBytes += RetainedScopeBytesBySlot[i];
            }

            RetainedScopeBytes = retainedScopeBytes;
            long retainedBytes = ((long)Count * EstimatedItemBytes) + retainedScopeBytes;
            if (retainedBytes > PeakRetainedBytes)
            {
                PeakRetainedBytes = retainedBytes;
            }
        }

        private static long EstimateLocalScopeBytes(int length)
        {
            return LocalScopeHeaderBytes + ((long)length * EstimatedValueSlotBytes);
        }

        /// <summary>
        /// Gets the estimated retained bytes for a frame's small local-scope array, or zero when
        /// the frame has no retained scope.
        /// </summary>
        internal static int GetRetainedLocalScopeBytes(CallStackItem item)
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
            bool lockTaken = false;
            try
            {
                PoolLock.Enter(ref lockTaken);

                // Recompute scope bytes from the visible slots so an aborted mutation can never
                // leave the retained-byte estimate permanently skewed.
                ReconcileRetainedBytesLocked();
                long retainedBytes = ((long)Count * EstimatedItemBytes) + RetainedScopeBytes;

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
            }
        }

        internal static PoolTrimResult Trim(PoolTrimLevel level)
        {
            int countBefore = -1;
            bool completed = false;
            bool lockTaken = false;
            try
            {
                PoolLock.Enter(ref lockTaken);
                TrimCount++;
                countBefore = Count;
                PoolTrimResult result =
                    level == PoolTrimLevel.Idle ? TrimIdleLocked() : TrimCriticalLocked();
                completed = true;
                return result;
            }
            finally
            {
                if (lockTaken)
                {
                    if (countBefore >= 0)
                    {
                        // Both the completed and interrupted paths record drops exactly once from
                        // the same baseline; Count decreases by one per removed frame.
                        DroppedCount += countBefore - Count;
                    }

                    if (!completed)
                    {
                        PurgeHiddenSlotsLocked();
                        ReconcileRetainedBytesLocked();
                    }

                    PoolLock.Exit();
                }
            }
        }

        private static void PurgeHiddenSlotsLocked()
        {
            for (int i = Count; i < MaxPoolSize; i++)
            {
                Items[i] = null;
                ReturnedAt[i] = 0L;
                RetainedScopeBytesBySlot[i] = 0;
            }
        }

        private static PoolTrimResult TrimCriticalLocked()
        {
            int trimmedCount = Count;
            long trimmedScopeBytes = 0L;
            for (int i = 0; i < trimmedCount; i++)
            {
                trimmedScopeBytes += RetainedScopeBytesBySlot[i];
            }

            Count = 0;
            RetainedScopeBytes = 0L;

            // Clear the whole array, not only the former visible range, so references stranded by
            // an interrupted rent, return, or idle move are purged by the next transfer too.
            for (int i = 0; i < MaxPoolSize; i++)
            {
                Items[i] = null;
                ReturnedAt[i] = 0L;
                RetainedScopeBytesBySlot[i] = 0;
            }

            return new PoolTrimResult(
                trimmedCount,
                ((long)trimmedCount * EstimatedItemBytes) + trimmedScopeBytes
            );
        }

        private static PoolTrimResult TrimIdleLocked()
        {
            long now = SharedPoolRegistry.Clock.GetTimestamp();
            long idleTimeoutTicks = SharedPoolRegistry.Clock.ToTimestampTicks(IdleTimeout);
            int trimmedCount = 0;
            long trimmedScopeBytes = 0L;
            int index = 0;
            while (index < Count)
            {
                if (now - ReturnedAt[index] < idleTimeoutTicks)
                {
                    index++;
                    continue;
                }

                int last = Count - 1;
                trimmedCount++;
                trimmedScopeBytes += RetainedScopeBytesBySlot[index];

                if (index == last)
                {
                    Count = last;
                    Items[last] = null;
                    ReturnedAt[last] = 0L;
                    RetainedScopeBytesBySlot[last] = 0;
                    continue;
                }

                // Hide the destination and the tail until the move is complete. If a thread abort
                // interrupts the move, every affected slot is outside the visible range, so no
                // frame can be observed with another frame's metadata.
                CallStackItem movedItem = Items[last];
                long movedReturnedAt = ReturnedAt[last];
                int movedScopeBytes = RetainedScopeBytesBySlot[last];
                Count = index;
                Items[index] = movedItem;
                ReturnedAt[index] = movedReturnedAt;
                RetainedScopeBytesBySlot[index] = movedScopeBytes;
                Items[last] = null;
                ReturnedAt[last] = 0L;
                RetainedScopeBytesBySlot[last] = 0;
                Count = last;
            }

            long keptScopeBytes = 0L;
            for (int i = 0; i < Count; i++)
            {
                keptScopeBytes += RetainedScopeBytesBySlot[i];
            }

            for (int i = Count; i < MaxPoolSize; i++)
            {
                Items[i] = null;
                ReturnedAt[i] = 0L;
                RetainedScopeBytesBySlot[i] = 0;
            }

            RetainedScopeBytes = keptScopeBytes;
            return new PoolTrimResult(
                trimmedCount,
                ((long)trimmedCount * EstimatedItemBytes) + trimmedScopeBytes
            );
        }
    }
}
