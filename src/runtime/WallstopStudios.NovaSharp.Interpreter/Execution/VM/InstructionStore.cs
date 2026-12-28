namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using global::NovaSharp;
    using DataTypes;
    using Debugging;

    /// <summary>
    /// A literal operand stored beside the instruction stream.
    /// </summary>
    internal struct InstructionValue
    {
        internal LuaValue _value;
    }

    /// <summary>
    /// Storage for a chunk's instructions and literal operands.
    /// </summary>
    /// <remarks>
    /// Compilation appends instructions into fixed-size pages so a large chunk never copies the
    /// instructions already emitted. Before the first execution the store compacts those pages
    /// into one contiguous array, releasing the pages, so the dispatch loop fetches directly from
    /// a single array. Appends after execution continue into pages while the executed array
    /// remains an immutable prefix, avoiding copies for compile-only appends. On the next
    /// execution entry the prefix and tail compact into one array with bounded slack, so the
    /// dispatch loop keeps its one-array fetch while retained capacity stays within a small
    /// fraction of the stream and repeated append/execute cycles stay amortized constant. If
    /// compaction or growth is unavailable, the prefix and pages remain a segmented fallback,
    /// keeping the whole-store fast path free of a range check. Refs returned by
    /// <see cref="Append"/> remain valid for the lifetime of the chunk while it is segmented;
    /// once flat, callers must consume the ref before the next append.
    /// </remarks>
    internal sealed class InstructionStore : IEnumerable<Instruction>
    {
        private const int PageShift = 3;

        /// <summary>
        /// Number of instructions stored in each instruction page.
        /// </summary>
        internal const int PageSize = 1 << PageShift;

        /// <summary>
        /// Initial capacity of the page-directory array.
        /// </summary>
        internal const int InitialPageDirectoryLength = 8;

        private const int PageMask = PageSize - 1;

        /// <summary>
        /// Divisor for post-execution flat growth slack: each growth adds at least one page and
        /// otherwise at most one eighth of the current capacity, bounding retained flat slack
        /// while keeping copy cost amortized constant per appended instruction.
        /// </summary>
        internal const int FlatGrowthSlackDivisor = 8;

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
        private Instruction[] _flat;
        private Instruction[] _flatPrefix;
        private bool _pagedOnly;
        private readonly object _executionLock = new();

        private InstructionValue[][] _valuePages;
        private int _valuePageCount;
        private int _valueCount;
        private InstructionValue[] _valueFlat;
        private InstructionValue[] _valueFlatPrefix;
        private NamedIndexCacheEntry[] _namedIndexCache;

        private const int NamedIndexCacheSize = 64;
        private const int NamedIndexCacheMask = NamedIndexCacheSize - 1;

        private struct NamedIndexCacheEntry
        {
            public LuaValue inlineValue;
            public WeakReference valueReference;
            public WeakReference tableReference;
            public long tableVersion;
            public int instructionIndex;
            public int valueIndex;
            public DataType valueType;
        }

        /// <summary>
        /// Gets the contiguous execution view when the store is flat, or an empty span when the
        /// store is paged-only. The full backing array is used when it fits inside the emitted
        /// count so dispatch setup avoids a redundant slice range check on ordinary chunks.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal ReadOnlySpan<Instruction> GetExecutionSpan()
        {
            Instruction[] flat = Flat;
            if (flat == null)
            {
                return default;
            }

            int count = _count;
            return flat.Length <= count
                ? new ReadOnlySpan<Instruction>(flat)
                : new ReadOnlySpan<Instruction>(flat, 0, count);
        }

        /// <summary>
        /// Gets the number of emitted instructions.
        /// </summary>
        internal int Count => _count;

        /// <summary>
        /// Gets the contiguous execution array, or <c>null</c> until compaction succeeds or
        /// when execution remains on the paged fallback. After post-execution appends the
        /// retained flat prefix is exposed here while appended instructions live in pages
        /// until the next execution compacts them.
        /// </summary>
        internal Instruction[] Flat => _flat ?? _flatPrefix;

        /// <summary>
        /// Gets the contiguous execution array only when it covers the entire stream, or
        /// <c>null</c> for segmented or paged execution. Unlike <see cref="Flat"/>, this never
        /// exposes a prefix that omits appended instructions.
        /// </summary>
        internal Instruction[] FlatExecutable => _flat;

        /// <summary>
        /// Tries to read a cached non-nil named-index lookup for the supplied table and
        /// instruction. Entries are invalidated by the table's mutation version; table identity
        /// and the cached value are held weakly so the cache never extends Lua object lifetimes.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal bool TryGetNamedIndexCached(
            int instructionIndex,
            int valueIndex,
            Table table,
            out LuaValue value
        )
        {
            NamedIndexCacheEntry[] cache = _namedIndexCache;
            if (cache != null)
            {
                ref NamedIndexCacheEntry entry = ref cache[instructionIndex & NamedIndexCacheMask];
                if (
                    entry.instructionIndex == instructionIndex
                    && entry.valueIndex == valueIndex
                    && entry.tableVersion == table.Version
                    && ReferenceEquals(entry.tableReference?.Target, table)
                )
                {
                    DataType valueType = entry.valueType;
                    if (
                        valueType == DataType.Number
                        || valueType == DataType.Boolean
                        || valueType == DataType.Nil
                        || valueType == DataType.Void
                    )
                    {
                        value = entry.inlineValue;
                        return true;
                    }

                    object payload = entry.valueReference?.Target;
                    if (payload != null)
                    {
                        value = LuaValue.FromReferencePayload(valueType, payload);
                        return true;
                    }
                }
            }

            value = default;
            return false;
        }

        /// <summary>
        /// Stores a named-index lookup result in the direct-mapped inline cache. Inline scalar
        /// values are copied directly; reference payloads and table identity are retained
        /// through reused <see cref="WeakReference"/> instances so dropped Lua objects remain
        /// collectible.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void StoreNamedIndexCached(
            int instructionIndex,
            int valueIndex,
            Table table,
            in LuaValue value
        )
        {
            NamedIndexCacheEntry[] cache = _namedIndexCache;
            if (cache == null)
            {
                cache = EnsureNamedIndexCache();
            }

            ref NamedIndexCacheEntry entry = ref cache[instructionIndex & NamedIndexCacheMask];
            DataType valueType = value.Type;
            WeakReference tableReference = entry.tableReference;
            if (tableReference == null)
            {
                entry.tableReference = new WeakReference(table);
            }
            else
            {
                tableReference.Target = table;
            }

            entry.tableVersion = table.Version;
            entry.instructionIndex = instructionIndex;
            entry.valueIndex = valueIndex;
            entry.valueType = valueType;
            if (
                valueType == DataType.Number
                || valueType == DataType.Boolean
                || valueType == DataType.Nil
                || valueType == DataType.Void
            )
            {
                entry.inlineValue = value;
                return;
            }

            entry.inlineValue = default;
            object payload = value.ReferencePayload;
            WeakReference weakReference = entry.valueReference;
            if (weakReference == null)
            {
                entry.valueReference = new WeakReference(payload);
                return;
            }

            weakReference.Target = payload;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private NamedIndexCacheEntry[] EnsureNamedIndexCache()
        {
            NamedIndexCacheEntry[] cache = new NamedIndexCacheEntry[NamedIndexCacheSize];
            _namedIndexCache = cache;
            return cache;
        }

        /// <summary>
        /// Clears the named-index inline cache.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void ClearNamedIndexCache()
        {
            NamedIndexCacheEntry[] cache = _namedIndexCache;
            if (cache != null)
            {
                Array.Clear(cache, 0, cache.Length);
            }
        }

        /// <summary>
        /// Disables compaction for a test so execution exercises the paged fallback path.
        /// </summary>
        internal bool DisableExecutionCompactionForTests { get; set; }

        /// <summary>
        /// Forces post-execution segmented-tail recompaction to fail for a test so appends
        /// exercise the segmented paged tail and execution stays on the paged fallback.
        /// </summary>
        internal bool FailFlatGrowthForTests { get; set; }

        /// <summary>
        /// Compacts the paged instruction storage into one contiguous array for the dispatch
        /// loop. Executed once per chunk and again when post-execution appends have accumulated
        /// in the segmented tail. If the contiguous array cannot be allocated, execution stays
        /// on the paged storage.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void PrepareForExecution()
        {
            if (
                Volatile.Read(ref _pagedOnly)
                || (Volatile.Read(ref _flat) != null && Volatile.Read(ref _valueFlat) != null)
            )
            {
                return;
            }

            PrepareForExecutionSlow();
        }

        private void PrepareForExecutionSlow()
        {
            lock (_executionLock)
            {
                if (_pagedOnly)
                {
                    return;
                }

                if (DisableExecutionCompactionForTests)
                {
                    Volatile.Write(ref _pagedOnly, true);
                    return;
                }

                try
                {
                    if (_flat == null)
                    {
                        Instruction[] prefix = _flatPrefix;
                        if (prefix == null)
                        {
                            Instruction[] flat =
                                _count == 0 ? Array.Empty<Instruction>() : new Instruction[_count];

                            for (int index = 0; index < _count; index++)
                            {
                                flat[index] = _pages[index >> PageShift][index & PageMask];
                            }

                            Volatile.Write(ref _flat, flat);
                            _pages = null;
                            _pageCount = 0;
                        }
                        else if (FailFlatGrowthForTests)
                        {
                            Volatile.Write(ref _pagedOnly, true);
                            return;
                        }
                        else if (_count == prefix.Length)
                        {
                            Volatile.Write(ref _flat, prefix);
                            _flatPrefix = null;
                        }
                        else
                        {
                            int slack = Math.Max(PageSize, _count / FlatGrowthSlackDivisor);
                            Instruction[] recompacted = new Instruction[_count + slack];
                            Array.Copy(prefix, recompacted, prefix.Length);
                            int tailLength = _count - prefix.Length;
                            for (int index = 0; index < tailLength; index++)
                            {
                                recompacted[prefix.Length + index] = _pages[index >> PageShift][
                                    index & PageMask
                                ];
                            }

                            Volatile.Write(ref _flat, recompacted);
                            _flatPrefix = null;
                            _pages = null;
                            _pageCount = 0;
                        }
                    }

                    if (_valueFlat == null)
                    {
                        InstructionValue[] valuePrefix = _valueFlatPrefix;
                        InstructionValue[] values;
                        if (valuePrefix == null)
                        {
                            values =
                                _valueCount == 0
                                    ? Array.Empty<InstructionValue>()
                                    : new InstructionValue[_valueCount];
                            for (int index = 0; index < _valueCount; index++)
                            {
                                values[index] = _valuePages[index >> PageShift][index & PageMask];
                            }
                        }
                        else
                        {
                            int slack = Math.Max(PageSize, _valueCount / FlatGrowthSlackDivisor);
                            values = new InstructionValue[_valueCount + slack];
                            Array.Copy(valuePrefix, values, valuePrefix.Length);
                            int tailLength = _valueCount - valuePrefix.Length;
                            for (int index = 0; index < tailLength; index++)
                            {
                                values[valuePrefix.Length + index] = _valuePages[
                                    index >> PageShift
                                ][index & PageMask];
                            }
                        }

                        Volatile.Write(ref _valueFlat, values);
                        _valueFlatPrefix = null;
                        _valuePages = null;
                        _valuePageCount = 0;
                    }
                }
                catch (OutOfMemoryException)
                {
                    Volatile.Write(ref _pagedOnly, true);
                }
            }
        }

        /// <summary>
        /// Gets a read-only reference to the executable instruction at the specified index,
        /// using the contiguous array when available or the paged fallback otherwise.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal ref readonly Instruction GetExecutable(int index)
        {
            if ((uint)index >= (uint)_count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return ref ResolveStorage(index);
        }

        /// <summary>
        /// Gets a read-only reference to an executable instruction whose index was already validated.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal ref readonly Instruction GetExecutableUnchecked(int index)
        {
            return ref ResolveStorage(index);
        }

        /// <summary>
        /// Gets a read-only reference to the instruction at the specified index.
        /// </summary>
        internal ref readonly Instruction this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return ref GetExecutable(index); }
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

            return ref ResolveStorage(index);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private ref Instruction ResolveStorage(int index)
        {
            // _flat always covers the whole instruction stream when present; the segmented
            // fallback moves its retained prefix off _flat so the hot path needs no range check.
            Instruction[] flat = _flat;
            if (flat != null)
            {
                return ref flat[index];
            }

            return ref ResolvePagedStorage(index);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private ref Instruction ResolvePagedStorage(int index)
        {
            Instruction[] prefix = _flatPrefix;
            if (prefix != null)
            {
                if ((uint)index < (uint)prefix.Length)
                {
                    return ref prefix[index];
                }

                index -= prefix.Length;
            }

            Instruction[][] pages = _pages;
            if (pages == null)
            {
                throw new InvalidOperationException("Instruction storage is unavailable.");
            }

            return ref pages[index >> PageShift][index & PageMask];
        }

        /// <summary>
        /// Appends an instruction initialized with the supplied source reference and returns a
        /// reference to its storage for immediate initialization. Callers must consume the
        /// reference before the next append or execution compaction, which can move or replace the
        /// backing storage.
        /// </summary>
        internal ref Instruction Append(SourceRef sourceRef)
        {
            int index = _count;
            ref Instruction instruction = ref GetAppendSlot(index);
            instruction = default;
            instruction.ValueIndex = -1;
            instruction.SourceCodeRef = sourceRef;
            _count = index + 1;
            return ref instruction;
        }

        private ref Instruction GetAppendSlot(int index)
        {
            Instruction[] flat = _flat;
            if (flat != null)
            {
                if ((uint)index < (uint)flat.Length)
                {
                    return ref flat[index];
                }

                // Keep the executed array as an immutable prefix without copying it, then
                // append later instructions into pages. Clearing _flat preserves the
                // invariant that a non-null _flat covers the entire stream.
                Volatile.Write(ref _flatPrefix, flat);
                Volatile.Write(ref _flat, null);
                return ref GetSegmentedAppendSlot(index, flat.Length);
            }

            Instruction[] prefix = _flatPrefix;
            if (prefix != null)
            {
                return ref GetSegmentedAppendSlot(index, prefix.Length);
            }

            return ref GetPagedAppendSlot(index);
        }

        private ref Instruction GetSegmentedAppendSlot(int index, int flatLength)
        {
            int offset = index - flatLength;
            int page = offset >> PageShift;
            if (page >= _pageCount)
            {
                EnsurePage(page);
            }

            return ref _pages[page][offset & PageMask];
        }

        private ref Instruction GetPagedAppendSlot(int index)
        {
            int page = index >> PageShift;
            if (page >= _pageCount)
            {
                EnsurePage(page);
            }

            return ref _pages[page][index & PageMask];
        }

        /// <summary>
        /// Appends a literal operand and returns its index.
        /// </summary>
        internal int AddValue(LuaValue value)
        {
            int index = _valueCount;
            InstructionValue[] flat = _valueFlat;
            if (flat != null)
            {
                if ((uint)index < (uint)flat.Length)
                {
                    flat[index]._value = value;
                    _valueCount = index + 1;
                    return index;
                }

                // Keep the executed literal array as an immutable prefix without copying it,
                // then append later literals into a fresh relative-indexed page set.
                Volatile.Write(ref _valueFlatPrefix, flat);
                Volatile.Write(ref _valueFlat, null);
                _valuePages = null;
                _valuePageCount = 0;
            }

            InstructionValue[] valuePrefix = _valueFlatPrefix;
            int page =
                valuePrefix == null
                    ? index >> PageShift
                    : (index - valuePrefix.Length) >> PageShift;
            if (page >= _valuePageCount)
            {
                EnsureValuePage(page);
            }

            int slot =
                valuePrefix == null ? index & PageMask : (index - valuePrefix.Length) & PageMask;
            _valuePages[page][slot]._value = value;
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
            InstructionValue[] flat = _valueFlat;
            if (flat != null)
            {
                return flat[valueIndex]._value;
            }

            return GetPagedValue(valueIndex);
        }

        /// <summary>
        /// Gets a read-only reference to the value at the specified literal index.
        /// </summary>
        /// <remarks>
        /// Callers must consume the reference before any operation that could append literals
        /// and reallocate a literal page.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal ref readonly LuaValue GetValueReferenceAt(int valueIndex)
        {
            InstructionValue[] flat = _valueFlat;
            if (flat != null)
            {
                return ref flat[valueIndex]._value;
            }

            return ref GetPagedValueReference(valueIndex);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue GetPagedValue(int valueIndex)
        {
            return GetPagedValueReference(valueIndex);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private ref readonly LuaValue GetPagedValueReference(int valueIndex)
        {
            InstructionValue[] prefix = _valueFlatPrefix;
            if (prefix != null)
            {
                if ((uint)valueIndex < (uint)prefix.Length)
                {
                    return ref prefix[valueIndex]._value;
                }

                valueIndex -= prefix.Length;
            }

            return ref _valuePages[valueIndex >> PageShift][valueIndex & PageMask]._value;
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
            long bytes = 0;
            Instruction[] flat = _flat;
            if (flat != null)
            {
                bytes += (long)flat.Length * InstructionSizeBytes;
            }

            Instruction[] prefix = _flatPrefix;
            if (prefix != null)
            {
                bytes += (long)prefix.Length * InstructionSizeBytes;
            }

            bytes += (long)_pageCount * PageSize * InstructionSizeBytes;
            if (_pages != null)
            {
                bytes += (long)_pages.Length * IntPtr.Size;
            }

            InstructionValue[] flatValues = _valueFlat;
            if (flatValues != null)
            {
                bytes += (long)flatValues.Length * ValueSizeBytes;
            }

            InstructionValue[] valuePrefix = _valueFlatPrefix;
            if (valuePrefix != null)
            {
                bytes += (long)valuePrefix.Length * ValueSizeBytes;
            }

            bytes += (long)_valuePageCount * PageSize * ValueSizeBytes;
            if (_valuePages != null)
            {
                bytes += (long)_valuePages.Length * IntPtr.Size;
            }

            NamedIndexCacheEntry[] namedIndexCache = _namedIndexCache;
            if (namedIndexCache != null)
            {
                int entryBytes =
                    ValueSizeBytes + (2 * IntPtr.Size) + sizeof(long) + (3 * sizeof(int));
                int entryAlignment = IntPtr.Size;
                int alignedEntryBytes = (entryBytes + entryAlignment - 1) & ~(entryAlignment - 1);
                bytes += (long)namedIndexCache.Length * alignedEntryBytes;
                // Each cached reference pair allocates two WeakReference holders lazily.
                const int WeakReferenceOverheadBytes = 32;
                for (int i = 0; i < namedIndexCache.Length; i++)
                {
                    if (namedIndexCache[i].tableReference != null)
                    {
                        bytes += WeakReferenceOverheadBytes;
                    }

                    if (namedIndexCache[i].valueReference != null)
                    {
                        bytes += WeakReferenceOverheadBytes;
                    }
                }
            }

            return bytes;
        }

        private void EnsurePage(int page)
        {
            if (_pages == null)
            {
                _pages = new Instruction[InitialPageDirectoryLength][];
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
                _valuePages = new InstructionValue[InitialPageDirectoryLength][];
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
