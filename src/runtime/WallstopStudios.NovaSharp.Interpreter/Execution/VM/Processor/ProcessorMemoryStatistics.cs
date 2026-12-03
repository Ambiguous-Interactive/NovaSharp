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
            return valueStackBytes
                + executionStackBytes
                + GetEstimatedRetainedCallFrameBytes()
                + GetEstimatedBorrowedTupleBytes();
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

            bool lockTaken = false;
            _retainedCallFrameLock.Enter(ref lockTaken);
            try
            {
                long bytes = IntPtr.Size + ((long)retained.Length * IntPtr.Size);
                int count = Volatile.Read(ref _retainedCallFrameCount);

                // Do not inspect rented frames: a concurrent rent can change LocalScope.
                // Count the largest retained scope for every cached frame instead, which
                // is a safe upper bound for this approximate diagnostic.
                bytes +=
                    (long)count
                    * (
                        CallStackItemPool.EstimatedItemBytes
                        + CallStackItemPool.MaxRetainedLocalScopeBytes
                    );
                return bytes;
            }
            finally
            {
                if (lockTaken)
                {
                    _retainedCallFrameLock.Exit();
                }
            }
        }
    }
}
