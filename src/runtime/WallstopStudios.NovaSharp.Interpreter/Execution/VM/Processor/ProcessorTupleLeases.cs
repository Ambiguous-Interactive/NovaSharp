namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
    using System.Collections.Generic;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;

    /// <content>
    /// Reuses short-lived tuple arrays on hot coroutine paths.
    /// </content>
    /// <remarks>
    /// Lua has no first-class multiple values: a tuple is visible to the VM only while one or
    /// more value-stack slots reference it. A buffer may therefore be reused once no stack slot
    /// references its array. Callers that can retain a tuple outside the value stack (returns,
    /// continuations, and host boundaries) copy it first through
    /// <see cref="CopyBorrowedTupleIfNeeded"/>.
    /// </remarks>
    internal sealed partial class Processor
    {
        /// <summary>
        /// Largest tuple arity served from the per-processor borrow cache. Larger tuples keep
        /// the existing one-allocation-per-call behavior.
        /// </summary>
        internal const int MaxBorrowedTupleLength = 8;

        private List<LuaValue[]> _borrowedTupleBuffers;

        /// <summary>
        /// Returns a tuple of the requested arity backed by a processor-owned buffer.
        /// </summary>
        /// <param name="length">Tuple arity; must be at least two.</param>
        /// <returns>A tuple whose backing array is reused once no value-stack slot references it.</returns>
        internal LuaValue BorrowTuple(int length)
        {
            if (length < 2 || length > MaxBorrowedTupleLength)
            {
                throw new ArgumentOutOfRangeException(nameof(length));
            }

            if (_borrowedTupleBuffers == null)
            {
                _borrowedTupleBuffers = new List<LuaValue[]>();
            }

            for (int i = 0; i < _borrowedTupleBuffers.Count; i++)
            {
                LuaValue[] candidate = _borrowedTupleBuffers[i];
                if (candidate.Length == length && !IsTupleReferencedOnValueStack(candidate))
                {
                    return LuaValue.NewTuple(candidate);
                }
            }

#pragma warning disable NS1001 // Borrowed tuple storage is retained by the processor and reused; see the type remarks.
            LuaValue[] buffer = new LuaValue[length];
#pragma warning restore NS1001
            _borrowedTupleBuffers.Add(buffer);
            return LuaValue.NewTuple(buffer);
        }

        /// <summary>
        /// Copies a borrowed tuple before it can outlive the value stack or cross a host boundary.
        /// </summary>
        /// <param name="value">Candidate value.</param>
        /// <returns>The original value, or a fresh tuple when the value is borrowed.</returns>
        internal LuaValue CopyBorrowedTupleIfNeeded(LuaValue value)
        {
            if (value.Type != DataType.Tuple || _borrowedTupleBuffers == null)
            {
                return value;
            }

            LuaValue[] tuple = value.Tuple;
            for (int i = 0; i < _borrowedTupleBuffers.Count; i++)
            {
                if (ReferenceEquals(_borrowedTupleBuffers[i], tuple))
                {
#pragma warning disable NS1001 // Escaping borrowed tuples must own their storage; this is the escape boundary.
                    LuaValue[] copy = new LuaValue[tuple.Length];
#pragma warning restore NS1001
                    Array.Copy(tuple, copy, tuple.Length);
                    return LuaValue.NewTuple(copy);
                }
            }

            return value;
        }

        /// <summary>
        /// Drops the values retained by borrowed buffers, for processor reuse.
        /// </summary>
        internal void ClearBorrowedTupleBuffers()
        {
            if (_borrowedTupleBuffers == null)
            {
                return;
            }

            for (int i = 0; i < _borrowedTupleBuffers.Count; i++)
            {
                Array.Clear(_borrowedTupleBuffers[i], 0, _borrowedTupleBuffers[i].Length);
            }
        }

        /// <summary>
        /// Gets the approximate bytes retained by borrowed tuple buffers.
        /// </summary>
        internal long GetEstimatedBorrowedTupleBytes()
        {
            if (_borrowedTupleBuffers == null)
            {
                return 0;
            }

            long bytes = IntPtr.Size + ((long)_borrowedTupleBuffers.Capacity * IntPtr.Size);
            for (int i = 0; i < _borrowedTupleBuffers.Count; i++)
            {
                bytes +=
                    (2L * IntPtr.Size)
                    + (
                        (long)_borrowedTupleBuffers[i].Length
                        * PoolElementSize<LuaValue>.EstimatedBytes
                    );
            }

            return bytes;
        }

        private bool IsTupleReferencedOnValueStack(LuaValue[] buffer)
        {
            int count = _valueStack.Count;
            if (count == 0 || !_valueStack.TryGetSpan(0, count, out ReadOnlySpan<LuaValue> span))
            {
                return false;
            }

            for (int i = 0; i < span.Length; i++)
            {
                LuaValue value = span[i];
                if (value.Type == DataType.Tuple && ReferenceEquals(value.Tuple, buffer))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
