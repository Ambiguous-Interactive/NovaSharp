namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
    using global::NovaSharp;
    using Debugging;

    /// <summary>
    /// A literal operand stored beside the instruction stream.
    /// </summary>
    internal struct InstructionValue
    {
        private LuaValue _value;

        internal LuaValue Value
        {
            readonly get { return _value; }
            set { _value = value; }
        }
    }

    /// <summary>
    /// Growth-free, paged storage for a chunk's instructions and literal operands.
    /// </summary>
    /// <remarks>
    /// Instructions are value types. Appending allocates fixed-size pages instead of growing one
    /// contiguous buffer, so a large chunk never copies the instructions already emitted and the
    /// runtime keeps them in dense arrays. Pages are never resized or released, which keeps the
    /// refs returned by <see cref="Append"/> valid for the lifetime of the chunk.
    /// </remarks>
    internal sealed class InstructionStore : IEnumerable<Instruction>
    {
        private const int PageShift = 3;
        private const int PageSize = 1 << PageShift;
        private const int PageMask = PageSize - 1;

        /// <summary>
        /// Instruction size in bytes: four ints plus four references.
        /// </summary>
        internal static int InstructionSizeBytes => 16 + (4 * IntPtr.Size);

        /// <summary>
        /// Literal operand size in bytes: a <see cref="LuaValue"/>.
        /// </summary>
        internal static int ValueSizeBytes => 24;

        private Instruction[][] _pages;
        private int _pageCount;
        private int _count;

        private InstructionValue[][] _valuePages;
        private int _valuePageCount;
        private int _valueCount;

        /// <summary>
        /// Gets the number of emitted instructions.
        /// </summary>
        internal int Count => _count;

        /// <summary>
        /// Gets a read-only reference to the instruction at the specified index.
        /// </summary>
        internal ref readonly Instruction this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                if ((uint)index >= (uint)_count)
                {
                    throw new ArgumentOutOfRangeException(nameof(index));
                }

                return ref _pages[index >> PageShift][index & PageMask];
            }
        }

        /// <summary>
        /// Gets a mutable reference to the instruction at the specified index.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal ref Instruction GetReference(int index)
        {
            if ((uint)index >= (uint)_count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return ref _pages[index >> PageShift][index & PageMask];
        }

        /// <summary>
        /// Appends an instruction initialized with the supplied source reference and returns a
        /// stable reference to its storage.
        /// </summary>
        internal ref Instruction Append(SourceRef sourceRef)
        {
            int index = _count;
            int page = index >> PageShift;

            if (page >= _pageCount)
            {
                EnsurePage(page);
            }

            ref Instruction instruction = ref _pages[page][index & PageMask];
            instruction = default;
            instruction.ValueIndex = -1;
            instruction.SourceCodeRef = sourceRef;
            _count = index + 1;
            return ref instruction;
        }

        /// <summary>
        /// Appends a literal operand and returns its index.
        /// </summary>
        internal int AddValue(LuaValue value)
        {
            int index = _valueCount;
            int page = index >> PageShift;

            if (page >= _valuePageCount)
            {
                EnsureValuePage(page);
            }

            _valuePages[page][index & PageMask].Value = value;
            _valueCount = index + 1;
            return index;
        }

        /// <summary>
        /// Gets the literal operand carried by the instruction at the specified index, or nil
        /// when the instruction has no operand.
        /// </summary>
        internal LuaValue GetValue(int instructionIndex)
        {
            ref readonly Instruction instruction = ref this[instructionIndex];

            if (instruction.ValueIndex < 0)
            {
                return LuaValue.Nil;
            }

            return GetValueAt(instruction.ValueIndex);
        }

        /// <summary>
        /// Gets the value at the specified literal index.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal LuaValue GetValueAt(int valueIndex)
        {
            return _valuePages[valueIndex >> PageShift][valueIndex & PageMask].Value;
        }

        /// <summary>
        /// Enumerates a snapshot of the current instructions.
        /// </summary>
        public IEnumerator<Instruction> GetEnumerator()
        {
            int count = _count;

            for (int i = 0; i < count; i++)
            {
                yield return this[i];
            }
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        /// <summary>
        /// Estimates the bytes retained by instruction and literal pages for memory statistics.
        /// </summary>
        internal long GetEstimatedRetainedBytes()
        {
            long bytes = (long)_pageCount * PageSize * InstructionSizeBytes;
            bytes += (long)_valuePageCount * PageSize * ValueSizeBytes;
            if (_pages != null)
            {
                bytes += (long)_pages.Length * IntPtr.Size;
            }

            if (_valuePages != null)
            {
                bytes += (long)_valuePages.Length * IntPtr.Size;
            }
            return bytes;
        }

        private void EnsurePage(int page)
        {
            if (_pages == null)
            {
                _pages = new Instruction[8][];
            }

            if (page >= _pages.Length)
            {
                Array.Resize(ref _pages, _pages.Length * 2);
            }

            _pages[page] = new Instruction[PageSize];
            _pageCount = page + 1;
        }

        private void EnsureValuePage(int page)
        {
            if (_valuePages == null)
            {
                _valuePages = new InstructionValue[8][];
            }

            if (page >= _valuePages.Length)
            {
                Array.Resize(ref _valuePages, _valuePages.Length * 2);
            }

            _valuePages[page] = new InstructionValue[PageSize];
            _valuePageCount = page + 1;
        }
    }
}
