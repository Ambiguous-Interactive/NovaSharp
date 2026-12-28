#if !USE_DYNAMIC_STACKS
namespace WallstopStudios.NovaSharp.Interpreter.DataStructs
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
    using WallstopStudios.NovaSharp.Interpreter.Errors;

    /// <summary>
    /// Array-backed stack used by the VM for hot paths. The stack grows on demand while keeping contiguous storage,
    /// up to an optional ceiling beyond which growth raises a deterministic Lua stack overflow error.
    /// </summary>
    /// <typeparam name="T">Element type stored in the stack.</typeparam>
    internal class FastStack<T> : IList<T>
    {
        private T[] _storage;
        private int _headIdx;

        /// <summary>
        /// Highest head lowered by a crop since the last <see cref="ClearDeadRange"/>.
        /// Slots in <c>[Count, _deferredClearTop)</c> are dead but may still hold references.
        /// </summary>
        private int _deferredClearTop;

        private readonly int _maxCapacity;

        /// <summary>
        /// Creates an array-backed stack.
        /// </summary>
        /// <param name="startingCapacity">Initial backing-array capacity.</param>
        /// <param name="maxCapacity">
        /// Maximum backing-array capacity the stack may grow to. A value of <c>0</c> or less means unbounded growth.
        /// </param>
        public FastStack(int startingCapacity, int maxCapacity = 0)
        {
            if (maxCapacity > 0 && startingCapacity > maxCapacity)
            {
                startingCapacity = maxCapacity;
            }

            _storage = startingCapacity == 0 ? Array.Empty<T>() : new T[startingCapacity];
            _maxCapacity = maxCapacity;
        }

        /// <summary>
        /// Gets or sets the element at the given index.
        /// </summary>
        /// <remarks>
        /// Writes through this indexer above <see cref="Count"/> bypass the deferred-clear
        /// high-water. Production code writes only through <see cref="Push"/>,
        /// <see cref="Set"/>, and <see cref="ReplaceTop"/>; the VM never stores above the head.
        /// </remarks>
        public T this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return _storage[index]; }
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set { _storage[index] = value; }
        }

        /// <summary>
        /// Pushes a value onto the stack, returning the same value for fluent usage.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T Push(T item)
        {
            int index = _headIdx;
            if ((uint)index < (uint)_storage.Length)
            {
                _storage[index] = item;
                _headIdx = index + 1;
                return item;
            }

            EnsureCapacity(index + 1);
            _storage[_headIdx++] = item;
            return item;
        }

        /// <summary>
        /// Reserves the next stack slot and returns a reference to it for in-place writes.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal ref T AppendReference()
        {
            int index = _headIdx;
            if ((uint)index < (uint)_storage.Length)
            {
                _headIdx = index + 1;
                return ref _storage[index];
            }

            return ref AppendReferenceSlow();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private ref T AppendReferenceSlow()
        {
            EnsureCapacity(_headIdx + 1);
            int index = _headIdx++;
            return ref _storage[index];
        }

        /// <summary>
        /// Reserves contiguous slots at the top of the stack for the caller to initialize.
        /// </summary>
        /// <remarks>
        /// Capacity and ceiling checks run before the head advances, so a failed reservation leaves
        /// the stack unchanged. The returned span aliases the backing storage and is invalidated by
        /// any later operation that can resize it.
        /// </remarks>
        /// <param name="count">Number of slots to reserve.</param>
        /// <returns>A writable span covering the reserved slots.</returns>
        internal Span<T> AppendUninitialized(int count)
        {
            if (count <= 0)
            {
                return Span<T>.Empty;
            }

            int head = _headIdx;
            int required = head + count;
            if (required > _storage.Length)
            {
                EnsureCapacity(required);
            }

            _headIdx = required;
            return new Span<T>(_storage, head, count);
        }

        /// <summary>
        /// Advances the head by a raw amount (used when the caller knows the slots are already initialized).
        /// </summary>
        /// <remarks>
        /// Slots advanced over may still hold values from a previous crop; callers must write
        /// them with <see cref="Set"/> before reading. Production code does not call this.
        /// </remarks>
        public void Expand(int size)
        {
            if (size <= 0)
            {
                return;
            }

            EnsureCapacity(_headIdx + size);
            _headIdx += size;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void EnsureCapacity(int requiredCapacity)
        {
            if (requiredCapacity <= _storage.Length)
            {
                return;
            }

            if (_maxCapacity > 0 && requiredCapacity > _maxCapacity)
            {
                throw ScriptRuntimeException.StackOverflow();
            }

            // Grow geometrically for amortized O(1) appends. Guard the doubling against int overflow:
            // a very large ceiling can push _storage.Length past Int32.MaxValue / 2, so fall back to the
            // exact required size (bounded by the ceiling above) instead of looping on a wrapped value.
            int newCapacity = _storage.Length == 0 ? 4 : _storage.Length * 2;
            if (newCapacity < requiredCapacity)
            {
                newCapacity = requiredCapacity;
            }

            if (_maxCapacity > 0 && newCapacity > _maxCapacity)
            {
                newCapacity = _maxCapacity;
            }

            Array.Resize(ref _storage, newCapacity);
        }

        private void Zero(int index)
        {
            _storage[index] = default(T);
        }

        /// <summary>
        /// Returns the element at the given offset from the top without removing it.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T Peek(int idxofs = 0)
        {
            return _storage[_headIdx - 1 - idxofs];
        }

        /// <summary>
        /// Returns a reference to the element at the given offset from the top.
        /// </summary>
        /// <remarks>
        /// The reference is only valid until the next operation that can resize the backing
        /// storage. Hot VM handlers use it to read and write several top slots with one bounds
        /// check per slot instead of repeating a lookup for every access.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref T PeekReference(int idxofs = 0)
        {
            return ref _storage[_headIdx - 1 - idxofs];
        }

        /// <summary>
        /// Gets the backing array for VM hot paths that validate a small top window once.
        /// </summary>
        /// <remarks>
        /// The array is only valid until the next operation that can resize the stack; callers
        /// must not retain it or mutate slots above <see cref="HeadIndex"/>.
        /// </remarks>
        internal T[] RawStorage => _storage;

        /// <summary>
        /// Gets the number of occupied slots without routing through the interface.
        /// </summary>
        internal int HeadIndex => _headIdx;

        /// <summary>
        /// Tries to expose a contiguous read-only span over a range currently stored in the stack.
        /// </summary>
        public bool TryGetSpan(int from, int length, out ReadOnlySpan<T> span)
        {
            if (from < 0 || length < 0 || from > _headIdx - length)
            {
                span = default;
                return false;
            }

            span = new ReadOnlySpan<T>(_storage, from, length);
            return true;
        }

        /// <summary>
        /// Overwrites the element at the given offset from the top.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(int idxofs, in T item)
        {
            _storage[_headIdx - 1 - idxofs] = item;
        }

        /// <summary>
        /// Replaces the element on top of the stack without changing its depth.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void ReplaceTop(in T item)
        {
            _storage[_headIdx - 1] = item;
        }

        /// <summary>
        /// Trims the stack so only the first <paramref name="p"/> entries remain.
        /// </summary>
        /// <remarks>
        /// The removed slots keep their old values until <see cref="ClearDeadRange"/> runs at an
        /// execution boundary. The VM crops once per Lua call return; clearing the two or three
        /// temporaries there costs more than the dispatch work it protects, and the slots are
        /// normally overwritten by the caller before any garbage collection observes them.
        /// </remarks>
        public void CropAtCount(int p)
        {
            // Callers crop to a baseline they recorded on this stack.
            System.Diagnostics.Debug.Assert(p >= 0 && p <= _headIdx);

            int head = _headIdx;
            // One unsigned compare keeps the 99% case to a single range test before the
            // rarely-taken high-water update below.
            if ((uint)p < (uint)head)
            {
                if (head > _deferredClearTop)
                {
                    _deferredClearTop = head;
                }

                _headIdx = p;
            }
        }

        /// <summary>
        /// Moves the top entry down to <paramref name="p"/> and trims every slot above it.
        /// </summary>
        /// <remarks>
        /// A function return keeps its result while discarding the returning frame's slots. Moving
        /// the array element directly avoids materializing the result in a caller local, which
        /// tiered PGO can inline into the dispatch loop and keep live across later host callbacks.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void CropAtCountKeepingTop(int p)
        {
            System.Diagnostics.Debug.Assert(p >= 0 && p < _headIdx);

            int oldHead = _headIdx;
            _storage[p] = _storage[oldHead - 1];
            if ((uint)(p + 1) < (uint)oldHead)
            {
                if (oldHead > _deferredClearTop)
                {
                    _deferredClearTop = oldHead;
                }

                _headIdx = p + 1;
            }
        }

        /// <summary>
        /// Clears the slots that crops left dead above the current head.
        /// </summary>
        /// <remarks>
        /// The CLR garbage collector scans the entire backing array, so dead slots above the head
        /// still keep their values alive. Callers invoke this at execution boundaries (processor
        /// leave, coroutine suspension/death, stack reuse) to bound retention to the active
        /// execution without paying a clear on every pop. Only the crop tail is cleared, so the
        /// cost is proportional to the removed temporaries rather than the stack capacity.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void ClearDeadRange()
        {
            int head = _headIdx;
            int deferredTop = _deferredClearTop;
            _deferredClearTop = head;

            if (deferredTop > head)
            {
                Array.Clear(_storage, head, deferredTop - head);
            }
        }

        /// <summary>
        /// Removes a number of elements from the top, zeroing the slots for GC friendliness.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void RemoveLast(int cnt = 1)
        {
            if (cnt <= 0)
            {
                return;
            }

            if (cnt == 1)
            {
                --_headIdx;
                _storage[_headIdx] = default(T);
                return;
            }

            int oldhead = _headIdx;
            if (cnt > oldhead)
            {
                throw new ArgumentOutOfRangeException(nameof(cnt));
            }

            int newhead = oldhead - cnt;
            _headIdx = newhead;
            if (cnt <= 8)
            {
                // Tiny removals dominate the VM (binary operands, index base/key pairs).
                // A short zero-store loop avoids the Array.Clear helper call there.
                for (int index = newhead; index < oldhead; index++)
                {
                    _storage[index] = default(T);
                }
            }
            else
            {
                Array.Clear(_storage, newhead, cnt);
            }
        }

        /// <summary>
        /// Removes a number of top elements while deferring their clearing until the next
        /// execution boundary.
        /// </summary>
        /// <remarks>
        /// VM temporaries are normally overwritten by the instructions that follow, so paying a
        /// zero-store loop on every operand or table-index removal is wasted work. The removed
        /// slots stay above the head and are released by <see cref="ClearDeadRange"/> at host
        /// callbacks, coroutine suspension, and execution end, matching <see cref="CropAtCount"/>.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void RemoveLastDeferred(int cnt = 1)
        {
            if (cnt <= 0)
            {
                return;
            }

            int oldHead = _headIdx;
            if (cnt > oldHead)
            {
                throw new ArgumentOutOfRangeException(nameof(cnt));
            }

            _headIdx = oldHead - cnt;
            if (oldHead > _deferredClearTop)
            {
                _deferredClearTop = oldHead;
            }
        }

        /// <summary>
        /// Pops the top element off the stack and returns it.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T Pop()
        {
            --_headIdx;
            T retval = _storage[_headIdx];
            _storage[_headIdx] = default(T);
            return retval;
        }

        /// <summary>
        /// Clears the entire storage backing array and resets the head index.
        /// </summary>
        public void Clear()
        {
            Array.Clear(_storage, 0, _storage.Length);
            _headIdx = 0;
            _deferredClearTop = 0;
        }

        /// <summary>
        /// Resets the stack for reuse, releasing any slots deferred by a crop.
        /// </summary>
        public void ClearUsed()
        {
            // A crop can defer slots above the head; clear the written region only so reuse
            // does not pay for capacity the stack has not touched.
            int top = _headIdx > _deferredClearTop ? _headIdx : _deferredClearTop;
            if (top > 0)
            {
                Array.Clear(_storage, 0, top);
            }

            _headIdx = 0;
            _deferredClearTop = 0;
        }

        /// <summary>
        /// Gets whether a crop left dead slots above the current head that still hold references.
        /// </summary>
        internal bool HasDeferredClear => _deferredClearTop > _headIdx;

        /// <summary>
        /// Gets the highest slot a crop left for the next boundary clear (test helper).
        /// </summary>
        internal int DeferredClearTopForTests => _deferredClearTop;

        /// <summary>
        /// Exposes internal helpers for unit tests without relying on reflection.
        /// </summary>
        internal static class TestHooks
        {
            /// <summary>
            /// Internal hook so tests can zero a specific slot without reflection.
            /// </summary>
            public static void ZeroSlot(FastStack<T> stack, int index)
            {
                stack.Zero(index);
            }
        }

        /// <summary>
        /// Gets the number of items currently stored on the stack.
        /// </summary>
        public int Count
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return _headIdx; }
        }

        /// <summary>
        /// Gets the current backing storage capacity.
        /// </summary>
        internal int Capacity
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return _storage.Length; }
        }

        /// <summary>
        /// Gets the maximum backing storage capacity, or <c>0</c> when growth is unbounded.
        /// </summary>
        internal int MaxCapacity
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return _maxCapacity; }
        }

        int IList<T>.IndexOf(T item)
        {
            throw new NotImplementedException();
        }

        void IList<T>.Insert(int index, T item)
        {
            throw new NotImplementedException();
        }

        void IList<T>.RemoveAt(int index)
        {
            throw new NotImplementedException();
        }

        T IList<T>.this[int index]
        {
            get { return this[index]; }
            set { this[index] = value; }
        }

        void ICollection<T>.Add(T item)
        {
            Push(item);
        }

        void ICollection<T>.Clear()
        {
            Clear();
        }

        bool ICollection<T>.Contains(T item)
        {
            throw new NotImplementedException();
        }

        void ICollection<T>.CopyTo(T[] array, int arrayIndex)
        {
            throw new NotImplementedException();
        }

        int ICollection<T>.Count
        {
            get { return Count; }
        }

        bool ICollection<T>.IsReadOnly
        {
            get { return false; }
        }

        bool ICollection<T>.Remove(T item)
        {
            throw new NotImplementedException();
        }

        IEnumerator<T> IEnumerable<T>.GetEnumerator()
        {
            throw new NotImplementedException();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            throw new NotImplementedException();
        }
    }
}

#endif
