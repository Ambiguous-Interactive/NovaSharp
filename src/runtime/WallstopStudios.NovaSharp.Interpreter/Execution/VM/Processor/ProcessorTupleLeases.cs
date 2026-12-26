namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;

    /// <content>
    /// Reuses short-lived tuple arrays on hot coroutine paths.
    /// </content>
    /// <remarks>
    /// Lua has no first-class multiple values: the VM value stack is the supported owner of a
    /// tuple while it is in flight. Local, upvalue, and table stores scalarize tuples, so a
    /// buffer may be reused once no stack slot references its array. Callers that can retain a
    /// tuple outside the value stack (returns, continuations, and host boundaries) copy it first
    /// through <see cref="CopyBorrowedTupleIfNeeded"/>. Any future instruction or host path that
    /// keeps a tuple wholesale outside the value stack must copy it first.
    /// </remarks>
    internal sealed partial class Processor
    {
        /// <summary>
        /// Largest tuple arity served from the per-processor borrow cache. Larger tuples keep
        /// the existing one-allocation-per-call behavior.
        /// </summary>
        internal const int MaxBorrowedTupleLength = 8;

        /// <summary>
        /// Caps retained buffers so a pathological expression with many simultaneous results
        /// cannot grow the cache without bound. Beyond the cap, tuples are allocated normally.
        /// </summary>
        private const int MaxBorrowedTupleBuffers = 16;
        private const int MaxTupleTraversalNodes = 256;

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

            if (_borrowedTupleBuffers.Count >= MaxBorrowedTupleBuffers)
            {
                // The cap keeps adversarial nested expressions from retaining one buffer per
                // simultaneously live result; beyond it, fall back to an ordinary allocation.
                return LuaValue.NewTuple(AllocateBorrowedTuple(length));
            }

            LuaValue[] buffer = AllocateBorrowedTuple(length);
            _borrowedTupleBuffers.Add(buffer);
            return LuaValue.NewTuple(buffer);
        }

        private static LuaValue[] AllocateBorrowedTuple(int length)
        {
#pragma warning disable NS1001 // Deliberate tuple storage; the caller controls reuse and escape.
            return new LuaValue[length];
#pragma warning restore NS1001
        }

        /// <summary>
        /// Copies a borrowed tuple before it can outlive the value stack or cross a host boundary.
        /// </summary>
        /// <param name="value">Candidate value, replaced in place when it borrows storage.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void CopyBorrowedTupleIfNeeded(ref LuaValue value)
        {
            if (value.Type != DataType.Tuple || _borrowedTupleBuffers == null)
            {
                return;
            }

            CopyBorrowedTupleIfNeededSlow(ref value);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void CopyBorrowedTupleIfNeededSlow(ref LuaValue value)
        {
            int budget = MaxTupleTraversalNodes;
            bool containsBorrowedTuple = ContainsBorrowedTuple(value, ref budget);
            if (!containsBorrowedTuple && budget > 0)
            {
                return;
            }

            // Either a borrowed tuple was found, or the traversal budget expired and the
            // remaining graph is unknown. Copy the whole tuple graph with a visited map so
            // every array (including cyclic and heavily shared host tuples) is owned.
            value = CopyTupleGraph(value);
        }

        private static LuaValue CopyTupleGraph(LuaValue value)
        {
            LuaValue[] root = value.Tuple;
            bool hasNestedTuples = false;
            for (int i = 0; i < root.Length; i++)
            {
                if (root[i].Type == DataType.Tuple)
                {
                    hasNestedTuples = true;
                    break;
                }
            }

            LuaValue[] rootCopy = AllocateBorrowedTuple(root.Length);
            if (!hasNestedTuples)
            {
                Array.Copy(root, rootCopy, root.Length);
                return LuaValue.NewTuple(rootCopy);
            }

            Dictionary<LuaValue[], LuaValue[]> copies = new();
            Stack<LuaValue[]> pending = new();
            copies.Add(root, rootCopy);
            pending.Push(root);

            while (pending.Count > 0)
            {
                LuaValue[] source = pending.Pop();
                LuaValue[] target = copies[source];
                for (int i = 0; i < source.Length; i++)
                {
                    LuaValue element = source[i];
                    if (element.Type != DataType.Tuple)
                    {
                        target[i] = element;
                        continue;
                    }

                    LuaValue[] child = element.Tuple;
                    if (!copies.TryGetValue(child, out LuaValue[] childCopy))
                    {
                        childCopy = AllocateBorrowedTuple(child.Length);
                        copies.Add(child, childCopy);
                        pending.Push(child);
                    }

                    target[i] = LuaValue.NewTuple(childCopy);
                }
            }

            return LuaValue.NewTuple(rootCopy);
        }

        private bool ContainsBorrowedTuple(LuaValue value, ref int budget)
        {
            if (budget <= 0)
            {
                return false;
            }

            budget--;
            LuaValue[] tuple = value.Tuple;
            if (IsBorrowedTupleArray(tuple))
            {
                return true;
            }

            for (int i = 0; i < tuple.Length; i++)
            {
                LuaValue element = tuple[i];
                if (element.Type == DataType.Tuple && ContainsBorrowedTuple(element, ref budget))
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsBorrowedTupleArray(LuaValue[] tuple)
        {
            for (int i = 0; i < _borrowedTupleBuffers.Count; i++)
            {
                if (ReferenceEquals(_borrowedTupleBuffers[i], tuple))
                {
                    return true;
                }
            }

            return false;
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
                LuaValue[] buffer = _borrowedTupleBuffers[i];
                Array.Clear(buffer, 0, buffer.Length);
            }
        }

        /// <summary>
        /// Clears every borrowed buffer that no value-stack slot currently references.
        /// </summary>
        internal void ReleaseUnreferencedBorrowedTuples()
        {
            if (_borrowedTupleBuffers == null)
            {
                return;
            }

            for (int i = 0; i < _borrowedTupleBuffers.Count; i++)
            {
                LuaValue[] buffer = _borrowedTupleBuffers[i];
                if (!IsTupleReferencedOnValueStack(buffer))
                {
                    Array.Clear(buffer, 0, buffer.Length);
                }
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
                if (value.Type != DataType.Tuple)
                {
                    continue;
                }

                int budget = MaxTupleTraversalNodes;
                if (TupleTreeReferences(value, buffer, ref budget))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TupleTreeReferences(LuaValue value, LuaValue[] buffer, ref int budget)
        {
            if (budget <= 0)
            {
                // The scan is bounded; assume the candidate is live rather than clear or
                // reuse storage that a deeper node might still reference.
                return true;
            }

            budget--;
            LuaValue[] tuple = value.Tuple;
            if (ReferenceEquals(tuple, buffer))
            {
                return true;
            }

            for (int i = 0; i < tuple.Length; i++)
            {
                LuaValue element = tuple[i];
                if (
                    element.Type == DataType.Tuple
                    && TupleTreeReferences(element, buffer, ref budget)
                )
                {
                    return true;
                }
            }

            return false;
        }
    }
}
