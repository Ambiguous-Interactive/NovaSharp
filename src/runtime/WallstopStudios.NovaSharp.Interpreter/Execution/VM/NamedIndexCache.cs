namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
    using System.Runtime.CompilerServices;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;

    /// <summary>
    /// Per-processor direct-mapped cache for repeated non-nil named table-field reads and writes.
    /// Entries retain only the monotonic table identity, instruction literal tag, structure
    /// version, and live node index, so they never reference Lua tables or values and cannot
    /// extend object lifetimes. Values are read from the table node on every hit, keeping value
    /// updates visible without invalidating the entry.
    /// </summary>
    internal sealed class NamedIndexCache
    {
        private const int CacheSize = 512;
        private const int CacheMask = CacheSize - 1;

        private struct Entry
        {
            public long tableId;
            public long structureVersion;
            public int instructionIndex;
            public int valueIndex;
            public int nodeIndex;
        }

        private Entry[] _entries;

        /// <summary>
        /// Tries to read a cached non-nil named-index lookup for the supplied table and
        /// instruction. Values are read live from the cached table node.
        /// </summary>
        internal bool TryGet(int instructionIndex, int valueIndex, Table table, out LuaValue value)
        {
            Entry[] entries = _entries;
            if (entries != null)
            {
                ref Entry entry = ref entries[Slot(instructionIndex, valueIndex, table)];
                if (
                    entry.instructionIndex == instructionIndex
                    && entry.valueIndex == valueIndex
                    && entry.tableId == table.ReferenceId
                    && entry.structureVersion == table.StructureVersion
                    && table.TryGetCachedNodeNonNilValue(entry.nodeIndex, out value)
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
                ref Entry entry = ref entries[Slot(instructionIndex, valueIndex, table)];
                if (
                    entry.instructionIndex == instructionIndex
                    && entry.valueIndex == valueIndex
                    && entry.tableId == table.ReferenceId
                    && entry.structureVersion == table.StructureVersion
                )
                {
                    nodeIndex = entry.nodeIndex;
                    return true;
                }
            }

            nodeIndex = -1;
            return false;
        }

        /// <summary>
        /// Stores a named-index node result in the direct-mapped cache. This is the cold path
        /// after a miss: the entry array allocates once per cache, while steady-state cache hits
        /// stay allocation-free.
        /// </summary>
        internal void Store(int instructionIndex, int valueIndex, Table table, int nodeIndex)
        {
            Entry[] entries = _entries;
            if (entries == null)
            {
                entries = new Entry[CacheSize];
                _entries = entries;
            }

            ref Entry entry = ref entries[Slot(instructionIndex, valueIndex, table)];
            entry.tableId = table.ReferenceId;
            entry.structureVersion = table.StructureVersion;
            entry.instructionIndex = instructionIndex;
            entry.valueIndex = valueIndex;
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

                int entryBytes = (2 * sizeof(long)) + (3 * sizeof(int));
                int entryAlignment = IntPtr.Size;
                int alignedEntryBytes = (entryBytes + entryAlignment - 1) & ~(entryAlignment - 1);
                return (long)entries.Length * alignedEntryBytes;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Slot(int instructionIndex, int valueIndex, Table table)
        {
            uint hash =
                ((uint)instructionIndex * 397u)
                ^ ((uint)valueIndex * 17u)
                ^ ((uint)table.ReferenceId * 31u);
            return (int)(hash & CacheMask);
        }
    }
}
