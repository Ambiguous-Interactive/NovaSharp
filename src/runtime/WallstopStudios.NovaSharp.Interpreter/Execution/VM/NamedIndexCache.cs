namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
    using System.Runtime.CompilerServices;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;

    /// <summary>
    /// Per-processor direct-mapped cache for repeated non-nil named table-field reads.
    /// Table identity and reference payloads are held weakly so cached entries never extend
    /// Lua object lifetimes; scalar values are stored inline. Destroyed entries are
    /// invalidated by the table's mutation version.
    /// </summary>
    internal sealed class NamedIndexCache
    {
        private const int CacheSize = 64;
        private const int CacheMask = CacheSize - 1;
        private const int WeakReferenceOverheadBytes = 32;

        private struct Entry
        {
            public LuaValue inlineValue;
            public WeakReference valueReference;
            public WeakReference tableReference;
            public long tableVersion;
            public int instructionIndex;
            public int valueIndex;
            public DataType valueType;
        }

        private Entry[] _entries;

        /// <summary>
        /// Tries to read a cached non-nil named-index lookup for the supplied table and
        /// instruction. Entries are invalidated by the table's mutation version.
        /// </summary>
        internal bool TryGet(int instructionIndex, int valueIndex, Table table, out LuaValue value)
        {
            Entry[] entries = _entries;
            if (entries != null)
            {
                ref Entry entry = ref entries[instructionIndex & CacheMask];
                if (
                    entry.instructionIndex == instructionIndex
                    && entry.valueIndex == valueIndex
                    && entry.tableVersion == table.Version
                )
                {
                    WeakReference tableReference = entry.tableReference;
                    if (tableReference != null && ReferenceEquals(tableReference.Target, table))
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

                        WeakReference valueReference = entry.valueReference;
                        if (valueReference != null)
                        {
                            object payload = valueReference.Target;
                            if (payload != null)
                            {
                                value = LuaValue.FromReferencePayload(valueType, payload);
                                return true;
                            }
                        }
                    }
                }
            }

            value = default;
            return false;
        }

        /// <summary>
        /// Stores a named-index lookup result in the direct-mapped cache. This is the cold
        /// slow path after a miss: the entry array and lazy weak-reference holders allocate once
        /// per touched slot, while steady-state cache hits are allocation-free.
        /// </summary>
        internal void Store(int instructionIndex, int valueIndex, Table table, in LuaValue value)
        {
            Entry[] entries = _entries;
            if (entries == null)
            {
                entries = new Entry[CacheSize];
                _entries = entries;
            }

            ref Entry entry = ref entries[instructionIndex & CacheMask];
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
        /// Estimates retained cache bytes, including lazily allocated weak-reference holders.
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

                int entryBytes =
                    InstructionStore.ValueSizeBytes
                    + (2 * IntPtr.Size)
                    + sizeof(long)
                    + (3 * sizeof(int));
                int entryAlignment = IntPtr.Size;
                int alignedEntryBytes = (entryBytes + entryAlignment - 1) & ~(entryAlignment - 1);
                long bytes = (long)entries.Length * alignedEntryBytes;
                for (int i = 0; i < entries.Length; i++)
                {
                    if (entries[i].tableReference != null)
                    {
                        bytes += WeakReferenceOverheadBytes;
                    }

                    if (entries[i].valueReference != null)
                    {
                        bytes += WeakReferenceOverheadBytes;
                    }
                }

                return bytes;
            }
        }
    }
}
