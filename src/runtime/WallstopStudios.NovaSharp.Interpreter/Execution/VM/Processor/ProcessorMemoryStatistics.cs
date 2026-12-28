namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
    using System.Threading;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;

    /// <content>
    /// Provides approximate retained-memory diagnostics for processor-owned stacks.
    /// </content>
    internal sealed partial class Processor
    {
        /// <summary>
        /// Gets the approximate retained bytes for the processor's stack backing storage.
        /// </summary>
        internal long GetEstimatedRetainedStackBytesForMemoryStatistics()
        {
            long valueStackBytes =
                IntPtr.Size
                + ((long)_valueStack.Capacity * PoolElementSize<LuaValue>.EstimatedBytes);
            long executionStackBytes = IntPtr.Size + ((long)_executionStack.Capacity * 128L);
            NamedIndexCache namedIndexCache = _namedIndexCache;
            long namedIndexCacheBytes =
                namedIndexCache != null ? namedIndexCache.EstimatedBytes : 0L;
            return valueStackBytes
                + executionStackBytes
                + GetEstimatedRetainedCallFrameBytes()
                + GetEstimatedBorrowedTupleBytes()
                + namedIndexCacheBytes;
        }

        /// <summary>
        /// Gets the approximate retained bytes for spare call frames held by this processor.
        /// </summary>
        private long GetEstimatedRetainedCallFrameBytes()
        {
            CallStackItem[] retained = Volatile.Read(ref _retainedCallFrames);
            if (retained == null)
            {
                return 0L;
            }

            // The executing thread owns the cache, so read only the count and never inspect
            // frames: a concurrent rent can change one. Count the largest retained scope for
            // every cached frame instead, which is a safe upper bound for this approximate
            // diagnostic.
            int count = Volatile.Read(ref _retainedCallFrameCount);
            return IntPtr.Size
                + ((long)retained.Length * IntPtr.Size)
                + (
                    (long)count
                    * (
                        CallStackItemPool.EstimatedItemBytes
                        + CallStackItemPool.MaxRetainedLocalScopeBytes
                    )
                );
        }
    }
}
