namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
    using System.Runtime.CompilerServices;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;

    /// <summary>
    /// Per-processor two-way set-associative cache for repeated non-nil named table-field reads
    /// and writes. Entries retain only the monotonic table identity, instruction index, structure
    /// version, and live node index, so they never reference Lua tables or values and cannot
    /// extend object lifetimes. Values are read from the live table node on every hit, keeping
    /// value updates visible without invalidating the entry. Instruction indices are unique
    /// within a script's append-only instruction store, so the literal tag mixes the cache set
    /// hash without being stored or compared on each hit.
    /// </summary>
    internal sealed class NamedIndexCache
    {
        private const int CacheSetCount = 256;
        private const int Ways = 2;
        private const int CacheEntryCount = CacheSetCount * Ways;
        private const int CacheSetMask = CacheSetCount - 1;

        private struct Entry
        {
            public long tableId;
            public long structureVersion;
            public int instructionIndex;
            public int nodeIndex;
        }

        private Entry[] _entries;
        private int _replacementWay;

        /// <summary>
        /// Tries to read a cached non-nil named-index lookup for the supplied table and
        /// instruction. Values are read live from the cached table node.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool TryGet(int instructionIndex, int valueIndex, Table table, out LuaValue value)
        {
            Entry[] entries = _entries;
            if (entries != null)
            {
                long tableId = table.ReferenceId;
                long structureVersion = table.StructureVersion;
                int first = FirstEntryIndex(instructionIndex, valueIndex, tableId);
                ref Entry firstEntry = ref entries[first];
                if (
                    firstEntry.instructionIndex == instructionIndex
                    && firstEntry.tableId == tableId
                    && firstEntry.structureVersion == structureVersion
                    && table.TryGetCachedNodeNonNilValue(
                        firstEntry.nodeIndex,
                        structureVersion,
                        out value
                    )
                )
                {
                    return true;
                }

                ref Entry secondEntry = ref entries[first + 1];
                if (
                    secondEntry.instructionIndex == instructionIndex
                    && secondEntry.tableId == tableId
                    && secondEntry.structureVersion == structureVersion
                    && table.TryGetCachedNodeNonNilValue(
                        secondEntry.nodeIndex,
                        structureVersion,
                        out value
                    )
                )
                {
                    return true;
                }
            }

            value = default;
            return false;
        }

        /// <summary>
        /// Tries to resolve a cached live node for a named-index write. The caller must validate
        /// the node value through the table before assuming an existing non-nil entry.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool TryGetNode(
            int instructionIndex,
            int valueIndex,
            Table table,
            out int nodeIndex
        )
        {
            Entry[] entries = _entries;
            if (entries != null)
            {
                long tableId = table.ReferenceId;
                long structureVersion = table.StructureVersion;
                int first = FirstEntryIndex(instructionIndex, valueIndex, tableId);
                ref Entry firstEntry = ref entries[first];
                if (
                    firstEntry.instructionIndex == instructionIndex
                    && firstEntry.tableId == tableId
                    && firstEntry.structureVersion == structureVersion
                )
                {
                    nodeIndex = firstEntry.nodeIndex;
                    return true;
                }

                ref Entry secondEntry = ref entries[first + 1];
                if (
                    secondEntry.instructionIndex == instructionIndex
                    && secondEntry.tableId == tableId
                    && secondEntry.structureVersion == structureVersion
                )
                {
                    nodeIndex = secondEntry.nodeIndex;
                    return true;
                }
            }

            nodeIndex = -1;
            return false;
        }

        /// <summary>
        /// Stores a named-index node result in the two-way associative cache. This is the cold
        /// path after a miss: the entry array allocates once per cache, while steady-state cache
        /// hits stay allocation-free.
        /// </summary>
        internal void Store(int instructionIndex, int valueIndex, Table table, int nodeIndex)
        {
            Entry[] entries = _entries;
            if (entries == null)
            {
                entries = new Entry[CacheEntryCount];
                _entries = entries;
            }

            long tableId = table.ReferenceId;
            long structureVersion = table.StructureVersion;
            int first = FirstEntryIndex(instructionIndex, valueIndex, tableId);
            ref Entry firstEntry = ref entries[first];
            if (firstEntry.tableId == tableId && firstEntry.instructionIndex == instructionIndex)
            {
                firstEntry.structureVersion = structureVersion;
                firstEntry.nodeIndex = nodeIndex;
                return;
            }

            ref Entry secondEntry = ref entries[first + 1];
            if (secondEntry.tableId == tableId && secondEntry.instructionIndex == instructionIndex)
            {
                secondEntry.structureVersion = structureVersion;
                secondEntry.nodeIndex = nodeIndex;
                return;
            }

            int way;
            if (firstEntry.tableId == 0L)
            {
                way = 0;
            }
            else if (secondEntry.tableId == 0L)
            {
                way = 1;
            }
            else
            {
                way = _replacementWay;
                _replacementWay ^= 1;
            }

            ref Entry entry = ref entries[first + way];
            entry.tableId = tableId;
            entry.structureVersion = structureVersion;
            entry.instructionIndex = instructionIndex;
            entry.nodeIndex = nodeIndex;
        }

        /// <summary>
        /// Clears all cache entries.
        /// </summary>
        internal void Clear()
        {
            Entry[] entries = _entries;
            if (entries != null)
            {
                Array.Clear(entries, 0, entries.Length);
            }
        }

        /// <summary>
        /// Estimates retained cache bytes.
        /// </summary>
        internal long EstimatedBytes
        {
            get
            {
                Entry[] entries = _entries;
                if (entries == null)
                {
                    return 0L;
                }

                int entryBytes = (2 * sizeof(long)) + (2 * sizeof(int));
                int entryAlignment = IntPtr.Size;
                int alignedEntryBytes = (entryBytes + entryAlignment - 1) & ~(entryAlignment - 1);
                return (long)entries.Length * alignedEntryBytes;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int FirstEntryIndex(int instructionIndex, int valueIndex, long tableId)
        {
            uint hash =
                ((uint)instructionIndex * 397u) ^ ((uint)valueIndex * 17u) ^ ((uint)tableId * 31u);
            return (int)(hash & CacheSetMask) * Ways;
        }
    }
}
