namespace WallstopStudios.NovaSharp.Interpreter.DataTypes
{
    using System;
    using System.Runtime.CompilerServices;
    using global::NovaSharp;
    using Compatibility;

    /// <summary>
    /// Weak-key and weak-value backing store for a Lua table whose metatable carries a
    /// <c>__mode</c> mode. Entries retain collectible keys and values only through host weak
    /// references so the CLR collector can reclaim them. Lua 5.2 and newer use ephemeron
    /// retention for weak keys with strong values; Lua 5.1 retains the value strongly.
    /// </summary>
    internal sealed class WeakTableStorage
    {
        internal const byte ModeWeakKeys = 1;
        internal const byte ModeWeakValues = 2;

        private const int MinCapacity = 4;
        private const int ArrayObjectOverhead = 24;
        private const int EntryEstimatedBytes = 80;

        [Flags]
        private enum EntryFlags : byte
        {
            None = 0,
            WeakKey = 1,
            WeakValue = 2,
            Ephemeron = 4,
            Collected = 8,
            PresentNil = 16,
        }

        private struct Entry
        {
            public LuaValue strongKey;
            public LuaValue strongValue;
            public WeakReference<object> weakKey;
            public WeakReference<object> weakValue;
            public int hash;
            public int next;
            public byte flags;
            public DataType keyType;
            public DataType valueType;
        }

        private sealed class EphemeronValue
        {
            /// <summary>Gets the strong value retained while the ephemeron key is alive.</summary>
            public LuaValue Value { get; }

            public EphemeronValue(LuaValue value)
            {
                Value = value;
            }
        }

        private Entry[] _entries;
        private int[] _buckets;
        private int _entryCount;
        private int _count;
        private int _deadCount;
        private int _collectedCount;
        private int _presentNilCount;
        private int _logicalArrayCapacity;
        private bool _logicalArrayCapacityDirty;
        private long _version;
        private long _structureVersion;
        private byte _mode;
        private readonly bool _useEphemerons;
        private ConditionalWeakTable<object, EphemeronValue> _ephemerons;

        public WeakTableStorage(byte mode, LuaCompatibilityVersion version)
        {
            _mode = mode;
            _useEphemerons = version != LuaCompatibilityVersion.Lua51;
        }

        /// Gets the active weak-table mode bits.
        internal byte Mode => _mode;

        /// Returns whether the current mode and ephemeron profile match the requested one.
        internal bool Matches(byte mode, LuaCompatibilityVersion version)
        {
            return _mode == mode && _useEphemerons == (version != LuaCompatibilityVersion.Lua51);
        }

        /// Gets the number of live entries after lazily dropping collected weak references.
        public int Count
        {
            get
            {
                if (_entries != null)
                {
                    SweepWeakReferences();
                }

                return _count + _presentNilCount;
            }
        }

        /// Gets the allocated entry capacity.
        public int ArrayCapacity => _entries == null ? 0 : _entries.Length;

        /// Gets the value-change version token.
        internal long Version => _version;

        /// Gets the layout-change version token.
        internal long StructureVersion => _structureVersion;

        /// Raises the version counters so a storage swap keeps published tokens monotonic.
        internal void SeedVersionCounters(long version, long structureVersion)
        {
            if (_version < version)
            {
                _version = version;
            }

            if (_structureVersion < structureVersion)
            {
                _structureVersion = structureVersion;
            }
        }

        /// Gets an estimate of the bytes retained by the entry and bucket arrays.
        public long StructuralBytes
        {
            get
            {
                long bytes = 0;
                if (_entries is { Length: > 0 })
                {
                    bytes += ArrayObjectOverhead + ((long)_entries.Length * EntryEstimatedBytes);
                }

                if (_buckets is { Length: > 0 })
                {
                    bytes += ArrayObjectOverhead + ((long)_buckets.Length * sizeof(int));
                }

                return bytes;
            }
        }

        /// Removes every entry while retaining the weak-table mode.
        public void Clear()
        {
            _entries = null;
            _buckets = null;
            _entryCount = 0;
            _count = 0;
            _deadCount = 0;
            _collectedCount = 0;
            _presentNilCount = 0;
            _logicalArrayCapacity = 0;
            _logicalArrayCapacityDirty = false;
            _ephemerons = null;
            unchecked
            {
                _version++;
                _structureVersion++;
            }
        }

        /// Reserves capacity for a newly created weak table.
        public void Preallocate(int sequenceCapacity, int recordCapacity)
        {
            int requested = sequenceCapacity + recordCapacity;
            if (requested <= 0)
            {
                return;
            }

            EnsureCapacity(Math.Min(requested, 1 << 16));
        }

        /// Tries to read a positive integer key.
        public bool TryGetInt(int key, out LuaValue value)
        {
            return TryGetCore(LuaValue.FromInteger(key), out value);
        }

        /// Tries to copy a non-nil positive integer entry into a destination.
        public bool TryCopyNonNilIntTo(int key, ref LuaValue destination)
        {
            if (!TryGetCore(LuaValue.FromInteger(key), out LuaValue value) || value.IsNil)
            {
                return false;
            }

            value.CopyTo(ref destination);
            return true;
        }

        /// Tries to read a string key.
        public bool TryGetString(string key, out LuaValue value)
        {
            if (key == null)
            {
                value = LuaValue.Nil;
                return false;
            }

            return TryGetCore(LuaValue.NewString(key), out value);
        }

        /// Tries to read a string key using a precomputed hash.
        public bool TryGetStringHashed(string key, int hash, out LuaValue value)
        {
            return TryGetString(key, out value);
        }

        /// Tries to read a non-nil string entry and report its node index.
        public bool TryGetNonNilStringHashedNode(
            string key,
            int hash,
            ref LuaValue value,
            out int node
        )
        {
            int index = FindEntryByKey(key == null ? LuaValue.Nil : LuaValue.NewString(key), true);
            node = index;
            if (index < 0)
            {
                return false;
            }

            ref Entry entry = ref _entries[index];
            if (!TryResolveValue(ref entry, out LuaValue candidate) || candidate.IsNil)
            {
                return false;
            }

            value = candidate;
            return true;
        }

        /// Finds the node index for a string key.
        internal bool TryFindStringNode(string key, out int node)
        {
            node = key == null ? -1 : FindEntryByKey(LuaValue.NewString(key), true);
            return node >= 0;
        }

        /// Reads a non-nil value from a cached node index.
        internal bool TryGetNodeNonNilValue(int node, out LuaValue value)
        {
            if (!TryValidateNode(node, out int index))
            {
                value = default;
                return false;
            }

            ref Entry entry = ref _entries[index];
            if (!TryResolveValue(ref entry, out LuaValue candidate) || candidate.IsNil)
            {
                value = default;
                return false;
            }

            value = candidate;
            return true;
        }

        /// Reads a validated cached node index.
        internal bool TryGetValidatedNodeNonNilValue(int node, out LuaValue value)
        {
            if (_entries == null || (uint)node >= (uint)_entryCount)
            {
                value = default;
                return false;
            }

            ref Entry entry = ref _entries[node];
            if (
                entry.hash < 0
                || (entry.flags & (byte)EntryFlags.Collected) != 0
                || !TryResolveValue(ref entry, out LuaValue candidate)
                || candidate.IsNil
            )
            {
                value = default;
                return false;
            }

            value = candidate;
            return true;
        }

        /// Updates an existing string node and reports its index and previous value.
        internal bool TrySetStringNodeExistingHashed(
            string key,
            int hash,
            in LuaValue value,
            out int node,
            out LuaValue previous
        )
        {
            node = key == null ? -1 : FindEntryByKey(LuaValue.NewString(key), true);
            if (node < 0)
            {
                previous = LuaValue.Nil;
                return false;
            }

            ref Entry entry = ref _entries[node];
            if (!TryResolveValue(ref entry, out previous) || previous.IsNil)
            {
                previous = LuaValue.Nil;
                return false;
            }

            UpdateEntry(node, value, out _);
            unchecked
            {
                _version++;
            }

            return true;
        }

        /// Updates a cached node index.
        internal void SetNodeValue(int node, in LuaValue value)
        {
            if (!TryValidateNode(node, out int index))
            {
                return;
            }

            if (!UpdateEntry(index, value, out _))
            {
                MarkDead(index);
                return;
            }
            unchecked
            {
                _version++;
            }
        }

        /// Updates an existing non-nil node without inserting.
        internal bool TrySetExistingNodeNonNil(int node, in LuaValue value)
        {
            if (!TryValidateNode(node, out int index))
            {
                return false;
            }

            ref Entry entry = ref _entries[index];
            if (entry.hash < 0 || (entry.flags & (byte)EntryFlags.Collected) != 0)
            {
                return false;
            }

            if (!TryResolveValue(ref entry, out LuaValue previous) || previous.IsNil)
            {
                return false;
            }

            if (!UpdateEntry(index, value, out _))
            {
                MarkDead(index);
                return false;
            }
            unchecked
            {
                _version++;
            }

            return true;
        }

        /// Updates a validated existing non-nil node.
        internal bool TrySetValidatedExistingNodeNonNil(int node, in LuaValue value)
        {
            return TrySetExistingNodeNonNil(node, value);
        }

        /// Tries to read an arbitrary Lua key.
        public bool TryGetValue(LuaValue key, out LuaValue value)
        {
            return TryGetCore(key, out value);
        }

        /// Stores a positive integer entry and reports whether it existed.
        public bool SetInt(int key, LuaValue value, out LuaValue previous)
        {
            return SetCore(LuaValue.FromInteger(key), value, out previous);
        }

        /// Updates an existing positive integer entry without inserting.
        public bool TrySetIntExisting(int key, LuaValue value, out LuaValue previous)
        {
            return TrySetExistingCore(LuaValue.FromInteger(key), value, out previous);
        }

        /// Updates an existing non-nil positive integer entry and reports a NaN replacement.
        public bool TrySetIntExistingNonNil(int key, in LuaValue value, out bool previousWasNaN)
        {
            if (!TrySetExistingCore(LuaValue.FromInteger(key), value, out LuaValue previous))
            {
                previousWasNaN = false;
                return false;
            }

            previousWasNaN = previous.IsNaNNumber();
            return true;
        }

        /// Updates an existing string entry without inserting.
        public bool TrySetStringExisting(string key, LuaValue value, out LuaValue previous)
        {
            return TrySetExistingCore(LuaValue.NewString(key), value, out previous);
        }

        /// Updates an existing hashed string entry without inserting.
        public bool TrySetStringExistingHashed(
            string key,
            int hash,
            LuaValue value,
            out LuaValue previous
        )
        {
            return TrySetStringExisting(key, value, out previous);
        }

        /// Updates an existing arbitrary key without inserting.
        public bool TrySetValueExisting(LuaValue key, LuaValue value, out LuaValue previous)
        {
            return TrySetExistingCore(key, value, out previous);
        }

        /// Stores a string entry and reports whether it existed.
        public bool SetString(string key, LuaValue value, out LuaValue previous)
        {
            return SetCore(LuaValue.NewString(key), value, out previous);
        }

        /// Stores an arbitrary key entry and reports whether it existed.
        public bool SetValue(LuaValue key, LuaValue value, out LuaValue previous)
        {
            return SetCore(key, value, out previous);
        }

        /// Removes a positive integer entry.
        public bool RemoveInt(int key)
        {
            return RemoveCore(LuaValue.FromInteger(key));
        }

        /// Removes a string entry.
        public bool RemoveString(string key)
        {
            return key != null && RemoveCore(LuaValue.NewString(key));
        }

        /// Removes an arbitrary Lua key entry.
        public bool RemoveValue(LuaValue key)
        {
            return RemoveCore(key);
        }

        /// Drops collected weak entries and present-nil entries.
        public void CollectDeadKeys()
        {
            bool needsRebuild = RebuildEntries(
                minimumCapacity: 1,
                dropNilValues: true,
                dropCollectedEntries: true
            );
            if (needsRebuild)
            {
                unchecked
                {
                    _version++;
                    _structureVersion++;
                }
            }
        }

        /// Drops entries whose weak references have been collected.
        internal bool SweepWeakReferences()
        {
            bool changed = false;
            if (_entries == null)
            {
                return false;
            }

            int entryCount = _entryCount;
            for (int i = 0; i < entryCount; i++)
            {
                ref Entry entry = ref _entries[i];
                if (entry.hash < 0)
                {
                    continue;
                }

                if ((entry.flags & (byte)EntryFlags.Collected) != 0)
                {
                    if (!TryGetEntryKey(ref entry, out _))
                    {
                        MarkDead(i);
                        changed = true;
                    }

                    continue;
                }

                if (!TryGetEntryKey(ref entry, out _))
                {
                    MarkDead(i);
                    changed = true;
                    continue;
                }

                if (
                    (entry.flags & (byte)EntryFlags.WeakValue) != 0
                    && !TryResolveValue(ref entry, out _)
                )
                {
                    MarkCollected(i);
                    changed = true;
                    continue;
                }

                if (
                    (entry.flags & (byte)EntryFlags.Ephemeron) != 0
                    && !TryResolveValue(ref entry, out _)
                )
                {
                    MarkDead(i);
                    changed = true;
                    continue;
                }

                if (TryResolveValue(ref entry, out LuaValue value) && value.IsNil)
                {
                    MarkCollected(i, presentNil: true);
                    changed = true;
                }
            }

            // Compaction is deferred to insertion/rebuild or an explicit CollectDeadKeys call so
            // numeric enumerator cursors remain stable across implicit weak-reference sweeps.
            if (changed)
            {
                unchecked
                {
                    _version++;
                    _structureVersion++;
                }
            }

            return changed;
        }

        /// Advances iteration over live entries.
        public bool TryAdvance(
            ref int arrayIndex,
            ref int nodeIndex,
            bool skipNilValues,
            out TablePair pair
        )
        {
            return TryAdvanceCore(
                ref arrayIndex,
                ref nodeIndex,
                skipNilValues,
                includeCollected: false,
                out pair
            );
        }

        /// Advances iteration over live entries and collected cursor tombstones during mode
        /// migration. Tombstones with live keys are yielded with a nil value so cursor validation
        /// and traversal order survive the storage replacement.
        internal bool TryAdvanceIncludingCollected(
            ref int arrayIndex,
            ref int nodeIndex,
            out TablePair pair
        )
        {
            return TryAdvanceCore(
                ref arrayIndex,
                ref nodeIndex,
                skipNilValues: false,
                includeCollected: true,
                out pair
            );
        }

        /// Copies traversal entries into a replacement storage while preserving collected cursor
        /// tombstones and present-nil entries as distinct states.
        internal void CopyEntriesTo(WeakTableStorage destination)
        {
            int logicalArrayCapacity = GetLogicalArrayCapacity();
            if (_entries == null)
            {
                return;
            }

            for (int intKey = 1; intKey <= logicalArrayCapacity; intKey++)
            {
                int slot = FindEntryByKey(
                    LuaValue.FromInteger(intKey),
                    cleanDead: true,
                    includeCollected: true
                );
                if (slot >= 0)
                {
                    CopySlotTo(destination, slot);
                }
            }

            for (int slot = 0; slot < _entryCount; slot++)
            {
                ref Entry entry = ref _entries[slot];
                if (entry.hash < 0)
                {
                    continue;
                }

                if (!TryGetEntryKey(ref entry, out LuaValue key))
                {
                    continue;
                }

                if (
                    TableStorage.TryGetPositiveIntKey(key, out int intKey)
                    && intKey <= logicalArrayCapacity
                )
                {
                    continue;
                }

                CopySlotTo(destination, slot);
            }
        }

        private void CopySlotTo(WeakTableStorage destination, int slot)
        {
            ref Entry entry = ref _entries[slot];
            if (entry.hash < 0 || !TryGetEntryKey(ref entry, out LuaValue key))
            {
                return;
            }

            if ((entry.flags & (byte)EntryFlags.Collected) != 0)
            {
                if ((entry.flags & (byte)EntryFlags.PresentNil) != 0)
                {
                    destination.SetCore(key, LuaValue.Nil, out _);
                }
                else
                {
                    destination.InsertCollectedTombstone(key);
                }

                return;
            }

            if (!TryResolveValue(ref entry, out LuaValue value))
            {
                if ((entry.flags & (byte)EntryFlags.WeakValue) != 0)
                {
                    destination.InsertCollectedTombstone(key);
                }

                return;
            }

            destination.SetCore(key, value, out _);
        }

        private void InsertCollectedTombstone(LuaValue key)
        {
            EnsureCapacity(_entryCount + 1);
            _logicalArrayCapacityDirty = true;
            int slot = _entryCount++;
            ref Entry newEntry = ref _entries[slot];
            newEntry = default;
            newEntry.hash = HashKey(key);
            newEntry.next = -1;
            int bucket = newEntry.hash & (_buckets.Length - 1);
            newEntry.next = _buckets[bucket] - 1;
            _buckets[bucket] = slot + 1;
            newEntry.keyType = key.Type;
            newEntry.valueType = DataType.Nil;
            byte flags = (byte)EntryFlags.Collected;
            if (IsWeakCollectible(key, out object keyPayload, out DataType keyType))
            {
                newEntry.strongKey = LuaValue.Nil;
                newEntry.weakKey = new WeakReference<object>(keyPayload);
                newEntry.keyType = keyType;
                flags |= (byte)EntryFlags.WeakKey;
            }
            else
            {
                newEntry.strongKey = key;
                newEntry.weakKey = null;
            }

            newEntry.flags = flags;
            newEntry.strongValue = LuaValue.Nil;
            newEntry.weakValue = null;
            _collectedCount++;
            unchecked
            {
                _version++;
                _structureVersion++;
            }
        }

        private bool TryAdvanceCore(
            ref int arrayIndex,
            ref int nodeIndex,
            bool skipNilValues,
            bool includeCollected,
            out TablePair pair
        )
        {
            int logicalArrayCapacity = GetLogicalArrayCapacity();
            if (arrayIndex < 0)
            {
                arrayIndex = 0;
            }

            if (arrayIndex < logicalArrayCapacity)
            {
                while (arrayIndex < logicalArrayCapacity)
                {
                    int intKey = ++arrayIndex;
                    int slot = FindEntryByKey(
                        LuaValue.FromInteger(intKey),
                        cleanDead: true,
                        includeCollected: includeCollected
                    );
                    if (slot >= 0 && TryReadSlot(slot, skipNilValues, includeCollected, out pair))
                    {
                        return true;
                    }
                }
            }

            while (_entries != null && nodeIndex < _entryCount)
            {
                int slot = nodeIndex++;
                ref Entry entry = ref _entries[slot];
                if (entry.hash < 0)
                {
                    continue;
                }

                if (!TryGetEntryKey(ref entry, out LuaValue key))
                {
                    MarkDead(slot);
                    continue;
                }

                if (
                    TableStorage.TryGetPositiveIntKey(key, out int intKey)
                    && intKey <= logicalArrayCapacity
                )
                {
                    continue;
                }

                if (TryReadSlot(slot, skipNilValues, includeCollected, out pair))
                {
                    return true;
                }
            }

            pair = default;
            return false;
        }

        private bool TryReadSlot(
            int slot,
            bool skipNilValues,
            bool includeCollected,
            out TablePair pair
        )
        {
            ref Entry entry = ref _entries[slot];
            if (entry.hash < 0)
            {
                pair = default;
                return false;
            }

            bool collected = (entry.flags & (byte)EntryFlags.Collected) != 0;
            bool presentNil = (entry.flags & (byte)EntryFlags.PresentNil) != 0;
            if (collected && !includeCollected && !presentNil)
            {
                pair = default;
                return false;
            }

            if (!TryGetEntryKey(ref entry, out LuaValue key))
            {
                MarkDead(slot);
                pair = default;
                return false;
            }

            if (collected)
            {
                if (skipNilValues)
                {
                    pair = default;
                    return false;
                }

                pair = new TablePair(key, LuaValue.Nil);
                return true;
            }

            if (!TryResolveValue(ref entry, out LuaValue value))
            {
                if ((entry.flags & (byte)EntryFlags.WeakValue) != 0)
                {
                    MarkCollected(slot);
                }
                else
                {
                    MarkDead(slot);
                }

                pair = default;
                return false;
            }

            if (skipNilValues && value.IsNil)
            {
                pair = default;
                return false;
            }

            pair = new TablePair(key, value);
            return true;
        }

        private int GetLogicalArrayCapacity()
        {
            if (!_logicalArrayCapacityDirty)
            {
                return _logicalArrayCapacity;
            }

            if (_entries == null)
            {
                _logicalArrayCapacity = 0;
                _logicalArrayCapacityDirty = false;
                return 0;
            }

            Span<int> nums = stackalloc int[32];
            nums.Clear();
            int totalIntKeys = 0;
            for (int i = 0; i < _entryCount; i++)
            {
                ref Entry entry = ref _entries[i];
                if (entry.hash < 0)
                {
                    continue;
                }

                if (!TryGetEntryKey(ref entry, out LuaValue storedKey))
                {
                    continue;
                }

                if (TableStorage.TryGetPositiveIntKey(storedKey, out int intKey))
                {
                    nums[TableStorage.CeilLog2((uint)intKey)]++;
                    totalIntKeys++;
                }
            }

            _logicalArrayCapacity = TableStorage.ComputeArrayCapacity(nums, totalIntKeys);
            _logicalArrayCapacityDirty = false;
            return _logicalArrayCapacity;
        }

        /// Reports whether a positive integer key belongs to the logical array part under the
        /// same sizing heuristic used by strong table storage. This preserves Lua 5.3 cursor
        /// validation for integral float keys without maintaining separate array storage.
        internal bool IsLogicalArrayKey(int key)
        {
            return key > 0 && key <= GetLogicalArrayCapacity();
        }

        /// Locates the traversal cursor after a positive integer key.
        public bool TryLocateInt(int key, out int arrayIndex, out int nodeIndex)
        {
            if (key > 0 && key <= GetLogicalArrayCapacity())
            {
                arrayIndex = key;
                nodeIndex = 0;
                return true;
            }

            return TryLocateCore(LuaValue.FromInteger(key), out arrayIndex, out nodeIndex);
        }

        /// Locates the traversal cursor after a string key.
        public bool TryLocateString(string key, out int arrayIndex, out int nodeIndex)
        {
            if (key == null)
            {
                arrayIndex = 0;
                nodeIndex = 0;
                return false;
            }

            return TryLocateCore(LuaValue.NewString(key), out arrayIndex, out nodeIndex);
        }

        /// Locates the traversal cursor after an arbitrary key.
        public bool TryLocateValue(LuaValue key, out int arrayIndex, out int nodeIndex)
        {
            return TryLocateCore(key, out arrayIndex, out nodeIndex);
        }

        private bool TryGetCore(LuaValue key, out LuaValue value)
        {
            int index = FindEntryByKey(key, true);
            if (index < 0)
            {
                value = LuaValue.Nil;
                return false;
            }

            ref Entry entry = ref _entries[index];
            if (!TryResolveValue(ref entry, out value))
            {
                if ((entry.flags & (byte)EntryFlags.WeakValue) != 0)
                {
                    MarkCollected(index);
                }
                else
                {
                    MarkDead(index);
                }

                value = LuaValue.Nil;
                return false;
            }

            return true;
        }

        private bool TrySetExistingCore(LuaValue key, LuaValue value, out LuaValue previous)
        {
            int index = FindEntryByKey(key, true);
            if (index < 0)
            {
                previous = LuaValue.Nil;
                return false;
            }

            ref Entry entry = ref _entries[index];
            if (
                !TryResolveValue(ref entry, out previous)
                || previous.IsNil
                || !UpdateEntry(index, value, out _)
            )
            {
                previous = LuaValue.Nil;
                return false;
            }
            unchecked
            {
                _version++;
            }

            return true;
        }

        private bool SetCore(LuaValue key, LuaValue value, out LuaValue previous)
        {
            int index = FindEntryByKey(key, true, includeCollected: true);
            if (index >= 0)
            {
                ref Entry entry = ref _entries[index];
                if (
                    (entry.flags & (byte)EntryFlags.Collected) != 0
                    || !TryResolveValue(ref entry, out previous)
                )
                {
                    previous = LuaValue.Nil;
                }

                if (!UpdateEntry(index, value, out _))
                {
                    MarkDead(index);
                    previous = LuaValue.Nil;
                }
                unchecked
                {
                    _version++;
                }

                return true;
            }

            EnsureCapacity(_entryCount + 1);
            _logicalArrayCapacityDirty = true;
            int slot = _entryCount++;
            ref Entry newEntry = ref _entries[slot];
            newEntry = default;
            newEntry.hash = HashKey(key);
            newEntry.next = -1;
            int bucket = newEntry.hash & (_buckets.Length - 1);
            newEntry.next = _buckets[bucket] - 1;
            _buckets[bucket] = slot + 1;
            AssignEntryPayload(ref newEntry, key, value);
            _count++;
            if (value.IsNil)
            {
                MarkCollected(slot, presentNil: true);
            }
            previous = LuaValue.Nil;
            unchecked
            {
                _version++;
                _structureVersion++;
            }

            return false;
        }

        private bool RemoveCore(LuaValue key)
        {
            int index = FindEntryByKey(key, true);
            if (index < 0)
            {
                return false;
            }

            MarkDead(index);
            return true;
        }

        private bool TryLocateCore(LuaValue key, out int arrayIndex, out int nodeIndex)
        {
            int index = FindEntryByKey(key, true, includeCollected: true);
            if (index < 0)
            {
                arrayIndex = 0;
                nodeIndex = 0;
                return false;
            }

            int logicalArrayCapacity = GetLogicalArrayCapacity();
            if (
                TableStorage.TryGetPositiveIntKey(key, out int intKey)
                && intKey <= logicalArrayCapacity
            )
            {
                arrayIndex = intKey;
                nodeIndex = 0;
                return true;
            }

            arrayIndex = logicalArrayCapacity;
            nodeIndex = index + 1;
            return true;
        }

        private bool TryValidateNode(int node, out int index)
        {
            if (_entries == null || (uint)node >= (uint)_entryCount)
            {
                index = -1;
                return false;
            }

            ref Entry entry = ref _entries[node];
            if (entry.hash < 0 || (entry.flags & (byte)EntryFlags.Collected) != 0)
            {
                index = -1;
                return false;
            }

            index = node;
            return true;
        }

        private int FindEntryByKey(LuaValue key, bool cleanDead)
        {
            return FindEntryByKey(key, cleanDead, includeCollected: false);
        }

        private int FindEntryByKey(LuaValue key, bool cleanDead, bool includeCollected)
        {
            Entry[] entries = _entries;
            int[] buckets = _buckets;
            if (entries == null || buckets == null)
            {
                return -1;
            }

            int hash = HashKey(key);
            int collectedIndex = -1;
            for (int i = buckets[hash & (buckets.Length - 1)] - 1; i >= 0; i = entries[i].next)
            {
                ref Entry entry = ref entries[i];
                if (entry.hash != hash)
                {
                    continue;
                }

                if (!TryGetEntryKey(ref entry, out LuaValue existingKey))
                {
                    if (cleanDead)
                    {
                        MarkDead(i);
                    }

                    continue;
                }

                if (!existingKey.Equals(key))
                {
                    continue;
                }

                if ((entry.flags & (byte)EntryFlags.Collected) != 0)
                {
                    if ((entry.flags & (byte)EntryFlags.PresentNil) != 0)
                    {
                        return i;
                    }

                    if (includeCollected && collectedIndex < 0)
                    {
                        collectedIndex = i;
                    }

                    continue;
                }

                if (!IsEntryValueAlive(ref entry))
                {
                    if (cleanDead)
                    {
                        if ((entry.flags & (byte)EntryFlags.WeakValue) != 0)
                        {
                            MarkCollected(i);
                            if (includeCollected && collectedIndex < 0)
                            {
                                collectedIndex = i;
                            }
                        }
                        else
                        {
                            MarkDead(i);
                        }
                    }

                    continue;
                }

                return i;
            }

            return collectedIndex;
        }

        private bool IsEntryValueAlive(ref Entry entry)
        {
            if ((entry.flags & (byte)EntryFlags.WeakValue) != 0)
            {
                return entry.weakValue != null && entry.weakValue.TryGetTarget(out _);
            }

            if ((entry.flags & (byte)EntryFlags.Ephemeron) != 0)
            {
                if (
                    _ephemerons == null
                    || entry.weakKey == null
                    || !entry.weakKey.TryGetTarget(out object keyTarget)
                )
                {
                    return false;
                }

                return _ephemerons.TryGetValue(keyTarget, out _);
            }

            return true;
        }

        private static bool TryGetEntryKey(ref Entry entry, out LuaValue key)
        {
            if ((entry.flags & (byte)EntryFlags.WeakKey) != 0)
            {
                if (entry.weakKey != null && entry.weakKey.TryGetTarget(out object target))
                {
                    key = LuaValue.FromReferencePayload(entry.keyType, target);
                    return true;
                }

                key = LuaValue.Nil;
                return false;
            }

            key = entry.strongKey;
            return true;
        }

        private bool TryResolveValue(ref Entry entry, out LuaValue value)
        {
            if ((entry.flags & (byte)EntryFlags.WeakValue) != 0)
            {
                if (entry.weakValue != null && entry.weakValue.TryGetTarget(out object target))
                {
                    value = LuaValue.FromReferencePayload(entry.valueType, target);
                    return true;
                }

                value = LuaValue.Nil;
                return false;
            }

            if ((entry.flags & (byte)EntryFlags.Ephemeron) != 0)
            {
                if (
                    _ephemerons != null
                    && entry.weakKey != null
                    && entry.weakKey.TryGetTarget(out object keyTarget)
                    && _ephemerons.TryGetValue(keyTarget, out EphemeronValue box)
                )
                {
                    value = box.Value;
                    return true;
                }

                value = LuaValue.Nil;
                return false;
            }

            value = entry.strongValue;
            return true;
        }

        private void AssignEntryPayload(ref Entry entry, LuaValue key, LuaValue value)
        {
            byte flags = ComputeFlags(
                key,
                value,
                out object keyPayload,
                out DataType keyType,
                out object valuePayload,
                out DataType valueType
            );

            entry.flags = flags;
            entry.keyType = keyType;
            entry.valueType = valueType;
            if ((flags & (byte)EntryFlags.WeakKey) != 0)
            {
                entry.strongKey = LuaValue.Nil;
                entry.weakKey = new WeakReference<object>(keyPayload);
            }
            else
            {
                entry.strongKey = key;
                entry.weakKey = null;
            }

            if ((flags & (byte)EntryFlags.WeakValue) != 0)
            {
                entry.strongValue = LuaValue.Nil;
                entry.weakValue = new WeakReference<object>(valuePayload);
            }
            else if ((flags & (byte)EntryFlags.Ephemeron) != 0)
            {
                entry.strongValue = LuaValue.Nil;
                entry.weakValue = null;
                if (_ephemerons == null)
                {
                    _ephemerons = new ConditionalWeakTable<object, EphemeronValue>();
                }

                _ephemerons.Remove(keyPayload);
                _ephemerons.Add(keyPayload, new EphemeronValue(value));
            }
            else
            {
                entry.strongValue = value;
                entry.weakValue = null;
            }
        }

        private bool UpdateEntry(int index, LuaValue value, out LuaValue previous)
        {
            ref Entry entry = ref _entries[index];
            if (!TryGetEntryKey(ref entry, out LuaValue storedKey))
            {
                previous = LuaValue.Nil;
                return false;
            }

            bool wasCollected = (entry.flags & (byte)EntryFlags.Collected) != 0;
            bool wasPresentNil = (entry.flags & (byte)EntryFlags.PresentNil) != 0;
            if (!TryResolveValue(ref entry, out previous))
            {
                previous = LuaValue.Nil;
            }

            if (value.IsNil)
            {
                MarkCollected(index, presentNil: true);
                return true;
            }

            RemoveEphemeron(ref entry);
            entry.strongKey = LuaValue.Nil;
            entry.strongValue = LuaValue.Nil;
            entry.weakKey = null;
            entry.weakValue = null;
            AssignEntryPayload(ref entry, storedKey, value);
            if (wasCollected)
            {
                _collectedCount--;
                if (wasPresentNil)
                {
                    _presentNilCount--;
                }

                _count++;
            }

            return true;
        }

        private byte ComputeFlags(
            LuaValue key,
            LuaValue value,
            out object keyPayload,
            out DataType keyType,
            out object valuePayload,
            out DataType valueType
        )
        {
            keyPayload = null;
            keyType = key.Type;
            valuePayload = null;
            valueType = value.Type;

            bool keyCollectible = IsWeakCollectible(
                key,
                out object collectibleKey,
                out DataType keyDataType
            );
            bool valueCollectible = IsWeakCollectible(
                value,
                out object collectibleValue,
                out DataType valueDataType
            );

            byte flags = 0;
            if ((_mode & ModeWeakKeys) != 0 && keyCollectible)
            {
                flags |= (byte)EntryFlags.WeakKey;
                keyPayload = collectibleKey;
                keyType = keyDataType;
            }

            if ((_mode & ModeWeakValues) != 0 && valueCollectible)
            {
                flags |= (byte)EntryFlags.WeakValue;
                valuePayload = collectibleValue;
                valueType = valueDataType;
            }

            if (
                (flags & (byte)EntryFlags.WeakKey) != 0
                && (flags & (byte)EntryFlags.WeakValue) == 0
                && _useEphemerons
            )
            {
                flags |= (byte)EntryFlags.Ephemeron;
            }

            return flags;
        }

        private static bool IsWeakCollectible(LuaValue value, out object payload, out DataType type)
        {
            type = value.Type;
            if (
                type == DataType.Table
                || type == DataType.Function
                || type == DataType.UserData
                || type == DataType.Thread
            )
            {
                payload = value.ReferencePayload;
                return payload != null;
            }

            payload = null;
            return false;
        }

        private void RemoveEphemeron(ref Entry entry)
        {
            if ((entry.flags & (byte)EntryFlags.Ephemeron) == 0 || _ephemerons == null)
            {
                return;
            }

            if (entry.weakKey != null && entry.weakKey.TryGetTarget(out object keyTarget))
            {
                _ephemerons.Remove(keyTarget);
            }
        }

        private void MarkCollected(int index, bool presentNil = false)
        {
            if (_entries == null || (uint)index >= (uint)_entryCount)
            {
                return;
            }

            ref Entry entry = ref _entries[index];
            if (entry.hash < 0)
            {
                return;
            }

            if ((entry.flags & (byte)EntryFlags.Collected) != 0)
            {
                if (presentNil && (entry.flags & (byte)EntryFlags.PresentNil) == 0)
                {
                    entry.flags |= (byte)EntryFlags.PresentNil;
                    _presentNilCount++;
                    unchecked
                    {
                        _version++;
                    }
                }

                return;
            }

            RemoveEphemeron(ref entry);
            bool weakKey = (entry.flags & (byte)EntryFlags.WeakKey) != 0;
            if (
                !weakKey
                && TryGetEntryKey(ref entry, out LuaValue key)
                && IsWeakCollectible(key, out object keyPayload, out DataType keyType)
            )
            {
                entry.strongKey = LuaValue.Nil;
                entry.weakKey = new WeakReference<object>(keyPayload);
                entry.keyType = keyType;
                weakKey = true;
            }

            entry.flags = (byte)(
                (weakKey ? (byte)EntryFlags.WeakKey : (byte)EntryFlags.None)
                | (byte)EntryFlags.Collected
                | (presentNil ? (byte)EntryFlags.PresentNil : (byte)EntryFlags.None)
            );
            entry.strongValue = LuaValue.Nil;
            entry.weakValue = null;
            _count--;
            _collectedCount++;
            if (presentNil)
            {
                _presentNilCount++;
            }
            unchecked
            {
                _version++;
                _structureVersion++;
            }
        }

        private void MarkDead(int index)
        {
            if (_entries == null || (uint)index >= (uint)_entryCount)
            {
                return;
            }

            ref Entry entry = ref _entries[index];
            if (entry.hash < 0)
            {
                return;
            }

            bool wasCollected = (entry.flags & (byte)EntryFlags.Collected) != 0;
            bool wasPresentNil = (entry.flags & (byte)EntryFlags.PresentNil) != 0;
            RemoveEphemeron(ref entry);
            entry.hash = -1;
            entry.flags = 0;
            entry.strongKey = LuaValue.Nil;
            entry.strongValue = LuaValue.Nil;
            entry.weakKey = null;
            entry.weakValue = null;
            if (wasCollected)
            {
                _collectedCount--;
                if (wasPresentNil)
                {
                    _presentNilCount--;
                }
            }
            else
            {
                _count--;
            }

            _deadCount++;
            _logicalArrayCapacityDirty = true;
            unchecked
            {
                _version++;
                _structureVersion++;
            }
        }

        private bool RebuildEntries(
            int minimumCapacity,
            bool dropNilValues,
            bool dropCollectedEntries
        )
        {
            Entry[] oldEntries = _entries;
            if (oldEntries == null)
            {
                return false;
            }

            bool hasRemoved = _deadCount > 0;
            int keptCount = 0;
            for (int i = 0; i < _entryCount; i++)
            {
                ref Entry entry = ref oldEntries[i];
                if (entry.hash < 0)
                {
                    hasRemoved = true;
                    continue;
                }

                if ((entry.flags & (byte)EntryFlags.Collected) != 0)
                {
                    bool presentNil = (entry.flags & (byte)EntryFlags.PresentNil) != 0;
                    if (
                        (dropCollectedEntries && !presentNil)
                        || (dropNilValues && presentNil)
                        || !TryGetEntryKey(ref entry, out _)
                    )
                    {
                        hasRemoved = true;
                        continue;
                    }

                    keptCount++;
                    continue;
                }

                if (!TryGetEntryKey(ref entry, out _))
                {
                    hasRemoved = true;
                    continue;
                }

                if (!TryResolveValue(ref entry, out LuaValue value))
                {
                    hasRemoved = true;
                    if (!dropCollectedEntries && (entry.flags & (byte)EntryFlags.WeakValue) != 0)
                    {
                        MarkCollected(i);
                        keptCount++;
                    }

                    continue;
                }

                if (dropNilValues && value.IsNil)
                {
                    hasRemoved = true;
                    continue;
                }

                keptCount++;
            }

            if (!hasRemoved && minimumCapacity <= oldEntries.Length)
            {
                return false;
            }

            int capacity = NextPowerOfTwo(
                Math.Max(MinCapacity, Math.Max(minimumCapacity, keptCount))
            );
            Entry[] newEntries = new Entry[capacity];
            int[] newBuckets = new int[capacity];
            int newIndex = 0;
            int retainedLiveCount = 0;
            int retainedCollectedCount = 0;
            int retainedPresentNilCount = 0;
            for (int i = 0; i < _entryCount; i++)
            {
                ref Entry entry = ref oldEntries[i];
                if (entry.hash < 0)
                {
                    continue;
                }

                if ((entry.flags & (byte)EntryFlags.Collected) != 0)
                {
                    bool presentNil = (entry.flags & (byte)EntryFlags.PresentNil) != 0;
                    if (
                        (dropCollectedEntries && !presentNil)
                        || (dropNilValues && presentNil)
                        || !TryGetEntryKey(ref entry, out _)
                    )
                    {
                        continue;
                    }
                }
                else
                {
                    if (!TryGetEntryKey(ref entry, out LuaValue key))
                    {
                        continue;
                    }

                    if (!TryResolveValue(ref entry, out LuaValue value))
                    {
                        if (
                            !dropCollectedEntries
                            && (entry.flags & (byte)EntryFlags.WeakValue) != 0
                        )
                        {
                            MarkCollected(i);
                        }
                        else
                        {
                            continue;
                        }
                    }
                    else if (dropNilValues && value.IsNil)
                    {
                        RemoveEphemeron(ref entry);
                        continue;
                    }
                }

                if ((entry.flags & (byte)EntryFlags.Collected) != 0)
                {
                    retainedCollectedCount++;
                    if ((entry.flags & (byte)EntryFlags.PresentNil) != 0)
                    {
                        retainedPresentNilCount++;
                    }
                }
                else
                {
                    retainedLiveCount++;
                }

                ref Entry target = ref newEntries[newIndex];
                target = entry;
                int bucket = target.hash & (newBuckets.Length - 1);
                target.next = newBuckets[bucket] - 1;
                newBuckets[bucket] = newIndex + 1;
                newIndex++;
            }

            _entries = newEntries;
            _buckets = newBuckets;
            _entryCount = newIndex;
            _count = retainedLiveCount;
            _collectedCount = retainedCollectedCount;
            _presentNilCount = retainedPresentNilCount;
            _deadCount = 0;
            _logicalArrayCapacityDirty = true;
            return true;
        }

        private void EnsureCapacity(int needed)
        {
            if (_entries == null)
            {
                int initial = NextPowerOfTwo(Math.Max(MinCapacity, needed));
                _entries = new Entry[initial];
                _buckets = new int[initial];
                return;
            }

            if (needed <= _entries.Length)
            {
                return;
            }

            if (_deadCount > 0 || _collectedCount > 0)
            {
                bool rebuilt = RebuildEntries(
                    minimumCapacity: Math.Min(needed, _count + _presentNilCount + 1),
                    dropNilValues: false,
                    dropCollectedEntries: true
                );
                if (rebuilt)
                {
                    unchecked
                    {
                        _structureVersion++;
                    }
                }

                if (_entryCount < _entries.Length)
                {
                    return;
                }
            }

            int capacity = NextPowerOfTwo(Math.Max(needed, _entries.Length * 2));
            Entry[] newEntries = new Entry[capacity];
            int[] newBuckets = new int[capacity];
            Array.Copy(_entries, newEntries, _entryCount);
            for (int i = 0; i < _entryCount; i++)
            {
                if (newEntries[i].hash < 0)
                {
                    continue;
                }

                int bucket = newEntries[i].hash & (newBuckets.Length - 1);
                newEntries[i].next = newBuckets[bucket] - 1;
                newBuckets[bucket] = i + 1;
            }

            _entries = newEntries;
            _buckets = newBuckets;
            unchecked
            {
                _structureVersion++;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int HashKey(LuaValue key)
        {
            return key.GetHashCode() & 0x7FFFFFFF;
        }

        private static int NextPowerOfTwo(int value)
        {
            int result = MinCapacity;
            while (result < value)
            {
                result <<= 1;
            }

            return result;
        }
    }
}
