namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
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
    /// Each thread owns a private window. <see cref="Rent"/> and <see cref="Return"/> touch only the
    /// calling thread's window, so they take no lock and perform no model-wide accounting. A
    /// critical trim swaps every cache window with an empty one, which preserves the process-wide
    /// trim contract without synchronizing the fast path. A thread paused inside a rent/return may
    /// briefly hold its retired window; the window is bounded, is never returned to the reusable
    /// pool, and becomes unreachable when that operation completes. Idle trim applies immediately
    /// to the calling thread's window and is deferred to the owning thread for other live caches.
    /// </para>
    /// </remarks>
    internal static class CallStackItemPool
    {
        private const int MaxPoolSize = 64;
        internal const int MaxRetainedLocalScopeSize = 16;
        private const int EstimatedItemBytes = 128;
        private const int EstimatedValueSlotBytes = 48;
        private const int LocalScopeHeaderBytes = 24;
        private static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(60);

        [ThreadStatic]
        private static CallStackCache ThreadLocalPool;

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
        private static readonly object CacheRegistrySyncRoot = new();
        private static readonly List<WeakReference<CallStackCache>> Caches = new();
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

        private sealed class PoolWindow
        {
            internal readonly Stack<PoolEntry> _items = new(16);
            internal int _count;
            internal int _scopeBytes;
            internal int _peakCount;
            internal int _peakScopeBytes;
        }

        private sealed class CallStackCache
        {
            internal PoolWindow _window = new();
            internal int _pendingIdleTrim;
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

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static CallStackCache GetPool(bool applyPendingIdleTrim)
        {
            CallStackCache cache = ThreadLocalPool;
            if (cache == null)
            {
                cache = new CallStackCache();
                ThreadLocalPool = cache;
                RegisterCache(cache);
            }

            if (applyPendingIdleTrim && Volatile.Read(ref cache._pendingIdleTrim) != 0)
            {
                Volatile.Write(ref cache._pendingIdleTrim, 0);
                TrimIdle(cache._window, SharedPoolRegistry.Clock.GetTimestamp());
            }

            return cache;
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
        /// Rents a <see cref="CallStackItem"/> from the current thread's cache.
        /// </summary>
        /// <returns>A pooled or new call stack item, reset to default state.</returns>
        /// <remarks>
        /// Always pair with <see cref="Return"/> to avoid memory leaks.
        /// Prefer using the <see cref="Get(out CallStackItem)"/> method with a using statement instead.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static CallStackItem Rent()
        {
            CallStackCache cache = GetPool(applyPendingIdleTrim: true);
            PoolWindow window = Volatile.Read(ref cache._window);
            if (window._count > 0)
            {
                PoolEntry entry = window._items.Pop();
                window._count--;
                window._scopeBytes -= entry.ScopeBytes;
                return entry.Item;
            }

            return new CallStackItem();
        }

        /// <summary>
        /// Returns a rented <see cref="CallStackItem"/> to the current thread's cache.
        /// </summary>
        /// <param name="item">The item to return. May be null (no-op).</param>
        public static void Return(CallStackItem item)
        {
            if (item == null)
            {
                return;
            }

            item.Reset();

            CallStackCache cache = GetPool(applyPendingIdleTrim: false);
            PoolWindow window = Volatile.Read(ref cache._window);
            if (window._count < MaxPoolSize)
            {
                int scopeBytes = GetRetainedLocalScopeBytes(item);
                window._items.Push(
                    new PoolEntry(item, SharedPoolRegistry.Clock.GetTimestamp(), scopeBytes)
                );
                window._count++;
                window._scopeBytes += scopeBytes;
                if (window._count > window._peakCount)
                {
                    window._peakCount = window._count;
                }
                if (window._scopeBytes > window._peakScopeBytes)
                {
                    window._peakScopeBytes = window._scopeBytes;
                }
                return;
            }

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
            int retainedCount = 0;
            int retainedScopeBytes = 0;
            long peakBytes = 0L;
            CallStackCache[] caches = SnapshotCaches();
            for (int i = 0; i < caches.Length; i++)
            {
                PoolWindow window = Volatile.Read(ref caches[i]._window);
                retainedCount += Volatile.Read(ref window._count);
                retainedScopeBytes += Volatile.Read(ref window._scopeBytes);
                peakBytes +=
                    ((long)Volatile.Read(ref window._peakCount) * EstimatedItemBytes)
                    + Volatile.Read(ref window._peakScopeBytes);
            }

            long retainedBytes = ((long)retainedCount * EstimatedItemBytes) + retainedScopeBytes;
            UpdatePeak(ref PeakRetainedBytes, Math.Max(retainedBytes, peakBytes));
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
            return level == PoolTrimLevel.Idle ? TrimIdleCaches() : TrimCriticalCaches();
        }

        private static PoolTrimResult TrimCriticalCaches()
        {
            int trimmedCount = 0;
            long releasedBytes = 0L;
            CallStackCache[] caches = SnapshotCaches();
            for (int i = 0; i < caches.Length; i++)
            {
                PoolWindow retired = Interlocked.Exchange(ref caches[i]._window, new PoolWindow());
                int count = Volatile.Read(ref retired._count);
                int scopeBytes = Volatile.Read(ref retired._scopeBytes);
                trimmedCount += count;
                releasedBytes += ((long)count * EstimatedItemBytes) + scopeBytes;
            }

            if (trimmedCount > 0)
            {
                Interlocked.Add(ref DroppedCount, trimmedCount);
            }

            return new PoolTrimResult(trimmedCount, releasedBytes);
        }

        private static PoolTrimResult TrimIdleCaches()
        {
            long now = SharedPoolRegistry.Clock.GetTimestamp();
            CallStackCache current = ThreadLocalPool;
            int trimmedCount = 0;
            long releasedBytes = 0L;
            if (current != null)
            {
                PoolTrimResult result = TrimIdle(current._window, now);
                trimmedCount += result.TrimmedCount;
                releasedBytes += result.EstimatedReleasedBytes;
            }

            CallStackCache[] caches = SnapshotCaches();
            for (int i = 0; i < caches.Length; i++)
            {
                CallStackCache cache = caches[i];
                if (!ReferenceEquals(cache, current))
                {
                    Volatile.Write(ref cache._pendingIdleTrim, 1);
                }
            }

            return new PoolTrimResult(trimmedCount, releasedBytes);
        }

        private static PoolTrimResult TrimIdle(PoolWindow window, long now)
        {
            if (window._count == 0)
            {
                return PoolTrimResult.Empty;
            }

            long idleTimeoutTicks = SharedPoolRegistry.Clock.ToTimestampTicks(IdleTimeout);
            Stack<PoolEntry> kept = new(window._count);
            int keptCount = 0;
            int keptScopeBytes = 0;
            int trimmed = 0;
            long trimmedScopeBytes = 0L;
            while (window._count > 0)
            {
                PoolEntry entry = window._items.Pop();
                window._count--;
                window._scopeBytes -= entry.ScopeBytes;
                if (now - entry.ReturnedAt >= idleTimeoutTicks)
                {
                    trimmed++;
                    trimmedScopeBytes += entry.ScopeBytes;
                }
                else
                {
                    kept.Push(entry);
                    keptCount++;
                    keptScopeBytes += entry.ScopeBytes;
                }
            }

            while (kept.Count > 0)
            {
                window._items.Push(kept.Pop());
            }

            window._count = keptCount;
            window._scopeBytes = keptScopeBytes;
            if (trimmed > 0)
            {
                Interlocked.Add(ref DroppedCount, trimmed);
            }

            return new PoolTrimResult(
                trimmed,
                ((long)trimmed * EstimatedItemBytes) + trimmedScopeBytes
            );
        }

        private static void RegisterCache(CallStackCache cache)
        {
            lock (CacheRegistrySyncRoot)
            {
                Caches.Add(new WeakReference<CallStackCache>(cache));
            }
        }

        private static CallStackCache[] SnapshotCaches()
        {
            lock (CacheRegistrySyncRoot)
            {
                List<CallStackCache> caches = new(Caches.Count);
                for (int i = Caches.Count - 1; i >= 0; i--)
                {
                    WeakReference<CallStackCache> weakReference = Caches[i];
                    if (weakReference.TryGetTarget(out CallStackCache cache))
                    {
                        caches.Add(cache);
                    }
                    else
                    {
                        Caches.RemoveAt(i);
                    }
                }

                return caches.ToArray();
            }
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
