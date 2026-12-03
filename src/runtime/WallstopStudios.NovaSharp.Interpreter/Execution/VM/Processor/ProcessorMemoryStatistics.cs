namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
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
            long retainedFrameBytes = 0L;
            if (_retainedCallFrames != null)
            {
                retainedFrameBytes = IntPtr.Size + ((long)_retainedCallFrames.Length * IntPtr.Size);
                for (int i = 0; i < _retainedCallFrameCount; i++)
                {
                    CallStackItem frame = _retainedCallFrames[i];
                    retainedFrameBytes +=
                        CallStackItemPool.EstimatedItemBytes
                        + CallStackItemPool.GetRetainedLocalScopeBytes(frame);
                }
            }
            return valueStackBytes
                + executionStackBytes
                + retainedFrameBytes
                + GetEstimatedBorrowedTupleBytes();
        }
    }
}
