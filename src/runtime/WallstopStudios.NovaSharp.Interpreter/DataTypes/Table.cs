namespace WallstopStudios.NovaSharp.Interpreter.DataTypes
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using System.Runtime.CompilerServices;
    using global::NovaSharp;
    using Compatibility;
    using DataStructs;
    using Errors;
    using Sandboxing;

    /// <summary>
    /// A class representing a Lua table.
    /// </summary>
    internal class Table : RefIdObject, IScriptPrivateResource
    {
        // Estimated fixed cost of an empty Table: object header, field storage, and the empty
        // TableStorage. The array/node/bucket tables are accounted separately as they are allocated.
        private const int BaseTableOverhead = 96;

        private TableStorage _storage;
        private readonly Script _owner;

        private int _initArray;
        private int _constructorArrayLength;
        private int _cachedLength = -1;
        private readonly bool _roundsNumericKeys;

        // Saturating count of present nil entries. A saturated count stays non-zero until the next
        // clear/collect, keeping the pessimistic path safe instead of under-counting. The ushort
        // replaces the previous bool fields without growing the table object layout.
        private ushort _nilEntryCount;
        private long _trackedBytes;

        /// <summary>
        /// Initializes a new instance of the <see cref="Table"/> class.
        /// </summary>
        /// <param name="owner">The owner script.</param>
        public Table(Script owner)
        {
            _owner = owner;
            // Stored keys must keep the same equivalence for the table's lifetime.
            _roundsNumericKeys = LuaNumber.UsesFloatOnlyProfile(ResolveCompatibilityVersion());

            // Track initial allocation if memory tracking is enabled
            AllocationTracker tracker = owner?.AllocationTracker;
            if (tracker != null)
            {
                tracker.RecordAllocation(BaseTableOverhead);
            }

            _trackedBytes = BaseTableOverhead;
        }

        internal Table(Script owner, int sequenceCapacity, int recordCapacity)
            : this(owner)
        {
            _storage.Preallocate(sequenceCapacity, recordCapacity);
            SyncTrackedMemory();
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="Table"/> class.
        /// </summary>
        /// <param name="owner">The owner.</param>
        /// <param name="arrayValues">The values for the "array-like" part of the table.</param>
        public Table(Script owner, params LuaValue[] arrayValues)
            : this(owner)
        {
            if (arrayValues == null)
            {
                throw new ArgumentNullException(nameof(arrayValues));
            }

            for (int i = 0; i < arrayValues.Length; i++)
            {
                SetValue(LuaValue.NewNumber(i + 1), arrayValues[i]);
            }
        }

        /// <summary>
        /// Gets the script owning this resource.
        /// </summary>
        public Script OwnerScript
        {
            get { return _owner; }
        }

        /// <summary>
        /// Gets a monotonically increasing token bumped whenever a stored value changes.
        /// </summary>
        internal long Version
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return _storage.Version; }
        }

        /// <summary>
        /// Gets a token bumped whenever the table's hash-node layout or live-node set changes.
        /// </summary>
        internal long StructureVersion
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return _storage.StructureVersion; }
        }

        /// <summary>
        /// Removes all items from the Table.
        /// </summary>
        public void Clear()
        {
            _storage.Clear();
            _initArray = 0;
            _constructorArrayLength = 0;
            _cachedLength = -1;
            _nilEntryCount = 0;
            if (_storage.IsUsedAsMetatable)
            {
                _storage.PublishedWeakMode = 0;
                WeakTableRegistry.RefreshTablesUsingMetatable(this);
            }

            SyncTrackedMemory();
        }

        /// <summary>
        /// Reports the storage currently retained by this table to the owner's allocation tracker.
        /// </summary>
        /// <remarks>
        /// The tracker reflects the array, node, and bucket tables actually held, so a table that
        /// stays large after its entries are nil'd keeps counting against a sandbox memory limit.
        /// </remarks>
        private void SyncTrackedMemory()
        {
            AllocationTracker tracker = _owner?.AllocationTracker;
            if (tracker == null)
            {
                return;
            }

            long current = BaseTableOverhead + _storage.StructuralBytes;
            long delta = current - _trackedBytes;
            if (delta > 0)
            {
                tracker.RecordAllocation(delta);
            }
            else if (delta < 0)
            {
                tracker.RecordDeallocation(-delta);
            }

            _trackedBytes = current;
        }

        /// <summary>
        /// Gets the integral key from a double.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int GetIntegralKey(double d)
        {
            int v = ((int)d);

            if (d >= 1.0 && d == v)
            {
                return v;
            }

            return -1;
        }

        /// <summary>
        /// Gets or sets the
        /// <see cref="System.Object" /> with the specified key(s).
        /// This will marshall CLR and NovaSharp objects in the best possible way.
        /// Multiple keys can be used to access subtables.
        /// </summary>
        /// <value>
        /// The <see cref="System.Object" />.
        /// </value>
        /// <param name="keys">The keys to access the table and subtables</param>
        [SuppressMessage(
            "Design",
            "CA1043:Use Integral Or String Argument For Indexers",
            Justification = "Lua tables support arbitrary key sequences and the indexer mirrors that flexibility."
        )]
        public object this[params object[] keys]
        {
            get { return Get(keys).ToObject(); }
            set { Set(keys, LuaValue.FromObject(OwnerScript, value)); }
        }

        /// <summary>
        /// Gets or sets the
        /// <see cref="System.Object" /> with the specified nested keys.
        /// This will marshall CLR and NovaSharp objects in the best possible way.
        /// Multiple keys can be used to access subtables.
        /// </summary>
        /// <value>
        /// The <see cref="System.Object" />.
        /// </value>
        /// <param name="key1">The key used to locate the nested table.</param>
        /// <param name="key2">The key to access in the nested table.</param>
        [SuppressMessage(
            "Design",
            "CA1043:Use Integral Or String Argument For Indexers",
            Justification = "Lua tables support arbitrary key sequences and the indexer mirrors that flexibility."
        )]
        public object this[object key1, object key2]
        {
            get { return Get(key1, key2).ToObject(); }
            set { Set(key1, key2, LuaValue.FromObject(OwnerScript, value)); }
        }

        /// <summary>
        /// Gets or sets the
        /// <see cref="System.Object" /> with the specified nested keys.
        /// This will marshall CLR and NovaSharp objects in the best possible way.
        /// Multiple keys can be used to access subtables.
        /// </summary>
        /// <value>
        /// The <see cref="System.Object" />.
        /// </value>
        /// <param name="key1">The first key used to locate the nested table.</param>
        /// <param name="key2">The second key used to locate the nested table.</param>
        /// <param name="key3">The key to access in the nested table.</param>
        [SuppressMessage(
            "Design",
            "CA1043:Use Integral Or String Argument For Indexers",
            Justification = "Lua tables support arbitrary key sequences and the indexer mirrors that flexibility."
        )]
        public object this[object key1, object key2, object key3]
        {
            get { return Get(key1, key2, key3).ToObject(); }
            set { Set(key1, key2, key3, LuaValue.FromObject(OwnerScript, value)); }
        }

        /// <summary>
        /// Gets or sets the <see cref="System.Object"/> with the specified key(s).
        /// This will marshall CLR and NovaSharp objects in the best possible way.
        /// </summary>
        /// <value>
        /// The <see cref="System.Object"/>.
        /// </value>
        /// <param name="key">The key.</param>
        /// <returns></returns>
        public object this[object key]
        {
            get { return Get(key).ToObject(); }
            set { Set(key, LuaValue.FromObject(OwnerScript, value)); }
        }

        private static Table ResolveNextTable(Table table, object key)
        {
            if (!table.TryRawGet(key, out LuaValue value))
            {
                throw new ScriptRuntimeException("Key '{0}' did not point to anything", key);
            }

            if (value.Type != DataType.Table)
            {
                throw new ScriptRuntimeException("Key '{0}' did not point to a table", key);
            }

            return value.Table;
        }

        private Table ResolveNestedKeys(object key1, object key2, out object key)
        {
            key = key2;
            return ResolveNextTable(this, key1);
        }

        private Table ResolveNestedKeys(object key1, object key2, object key3, out object key)
        {
            Table table = ResolveNextTable(this, key1);
            key = key3;
            return ResolveNextTable(table, key2);
        }

        private Table ResolveMultipleKeys(object[] keys, out object key)
        {
            //Contract.Ensures(Contract.Result<Table>() != null);
            //Contract.Requires(keys != null);

            return ResolveMultipleKeys(keys.AsSpan(), out key);
        }

        private Table ResolveMultipleKeys(ReadOnlySpan<object> keys, out object key)
        {
            Table t = this;
            key = (keys.Length > 0) ? keys[0] : null;

            for (int i = 1; i < keys.Length; ++i)
            {
                t = ResolveNextTable(t, key);
                key = keys[i];
            }

            return t;
        }

        /// <summary>
        /// Append the value to the table using the next available integer index.
        /// </summary>
        /// <param name="value">The value.</param>
        public void Append(LuaValue value)
        {
            this.CheckScriptOwnership(value);
            int appendKey = Length + 1;
            bool hadPrevious = _storage.SetInt(appendKey, value, out LuaValue previous);
            OnEntryWritten(hadPrevious, previous, value, true, appendKey, appendKey);
        }

        /// <summary>
        /// Updates the derived border/nil bookkeeping after an entry has been written to storage.
        /// </summary>
        /// <param name="hadPrevious">Whether the key was present before the write.</param>
        /// <param name="previous">The value the key held before the write.</param>
        /// <param name="value">The value just written.</param>
        /// <param name="isNumber">Whether the key travelled the integer route.</param>
        /// <param name="numericKey">The integer key when <paramref name="isNumber"/> is set; otherwise zero.</param>
        /// <param name="appendKey">The key being appended for the array fast path, or -1.</param>
        /// <param name="isConstructorField">Whether the write came from a table constructor.</param>
        private void OnEntryWritten(
            bool hadPrevious,
            LuaValue previous,
            LuaValue value,
            bool isNumber,
            int numericKey,
            int appendKey,
            bool isConstructorField = false
        )
        {
            bool wasNilEntry = hadPrevious && previous.IsNil;
            if (value.IsNil)
            {
                if (!wasNilEntry && _nilEntryCount < ushort.MaxValue)
                {
                    _nilEntryCount++;
                }
            }
            else if (wasNilEntry && _nilEntryCount != 0 && _nilEntryCount != ushort.MaxValue)
            {
                _nilEntryCount--;
            }

            if (
                !isConstructorField
                && _constructorArrayLength == 0
                && _nilEntryCount == 0
                && !value.IsNil
            )
            {
                if (_owner?.AllocationTracker != null)
                {
                    SyncTrackedMemory();
                }

                if (isNumber && (!hadPrevious || previous.IsNilOrNan()))
                {
                    int effectiveAppendKey = appendKey;
                    if (
                        effectiveAppendKey < 0
                        && numericKey > 0
                        && _cachedLength >= 0
                        && numericKey == _cachedLength + 1
                    )
                    {
                        effectiveAppendKey = numericKey;
                    }

                    if (effectiveAppendKey >= 0)
                    {
                        bool hasNext = _storage.TryGetInt(
                            effectiveAppendKey + 1,
                            out LuaValue next
                        );
                        if (_cachedLength >= 0 && (!hasNext || next.IsNil))
                        {
                            _cachedLength += 1;
                        }
                        else
                        {
                            _cachedLength = -1;
                        }
                    }
                    else
                    {
                        _cachedLength = -1;
                    }
                }

                return;
            }

            bool writesNilToMissingKey = value.IsNil && (!hadPrevious || previous.IsNil);
            bool targetsConstructorArrayField =
                !isConstructorField
                && _constructorArrayLength > 0
                && isNumber
                && numericKey > 0
                && numericKey <= _constructorArrayLength
                && hadPrevious;
            bool preservesLua54AbsentNilWrite =
                !isConstructorField
                && _constructorArrayLength > 0
                && writesNilToMissingKey
                && ResolveCompatibilityVersion() == LuaCompatibilityVersion.Lua54;
            bool clearsAbsentNumericNilWrite =
                !isConstructorField
                && _constructorArrayLength > 0
                && isNumber
                && value.IsNil
                && !hadPrevious
                && ResolveCompatibilityVersion() != LuaCompatibilityVersion.Lua54;
            bool preservesConstructorArrayLength =
                !clearsAbsentNumericNilWrite
                && (
                    isConstructorField
                    || targetsConstructorArrayField
                    || preservesLua54AbsentNilWrite
                );

            if (
                !isConstructorField
                && !preservesConstructorArrayLength
                && _constructorArrayLength > 0
            )
            {
                _constructorArrayLength = 0;
                _cachedLength = -1;
            }

            SyncTrackedMemory();

            // If this is an insert, we can invalidate all iterators and collect dead keys
            if (
                !isConstructorField
                && !preservesConstructorArrayLength
                && _nilEntryCount != 0
                && value.IsNotNil()
                && (!hadPrevious || previous.IsNil)
            )
            {
                CollectDeadKeys();
            }
            // If this value is nil (and we didn't collect), set that there are nil entries, and invalidate array len cache
            else if (value.IsNil)
            {
                if (isNumber && !preservesLua54AbsentNilWrite)
                {
                    if (_constructorArrayLength == 0 && _cachedLength >= 0 && numericKey > 0)
                    {
                        if (numericKey == _cachedLength)
                        {
                            // The new border is valid only when the preceding slot is
                            // non-nil; otherwise a stored hole would make it invalid.
                            if (
                                numericKey == 1
                                || (
                                    _storage.TryGetInt(
                                        numericKey - 1,
                                        out LuaValue previousBorderValue
                                    ) && previousBorderValue.IsNotNil()
                                )
                            )
                            {
                                _cachedLength = numericKey - 1;
                            }
                            else
                            {
                                _cachedLength = -1;
                            }
                        }
                        else if (numericKey < _cachedLength)
                        {
                            _cachedLength = -1;
                        }
                    }
                    else
                    {
                        _cachedLength = -1;
                    }
                }
            }
            else if (isNumber)
            {
                // If this is an array insert, we might have to invalidate the array length
                if (!hadPrevious || previous.IsNilOrNan())
                {
                    int effectiveAppendKey = appendKey;
                    if (
                        _constructorArrayLength == 0
                        && effectiveAppendKey < 0
                        && numericKey > 0
                        && _cachedLength >= 0
                        && numericKey == _cachedLength + 1
                    )
                    {
                        effectiveAppendKey = numericKey;
                    }

                    // If this is an array append, let's check the next element before blindly invalidating
                    if (effectiveAppendKey >= 0)
                    {
                        bool hasNext = _storage.TryGetInt(
                            effectiveAppendKey + 1,
                            out LuaValue next
                        );
                        if (_cachedLength >= 0 && (!hasNext || next.IsNil))
                        {
                            _cachedLength += 1;
                        }
                        else
                        {
                            _cachedLength = -1;
                        }
                    }
                    else
                    {
                        _cachedLength = -1;
                    }
                }
            }
        }

        /// <summary>
        /// Sets the value associated to the specified key.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <param name="value">The value.</param>
        public void Set(string key, LuaValue value)
        {
            if (key == null)
            {
                throw ScriptRuntimeException.TableIndexIsNil();
            }

            this.CheckScriptOwnership(value);
            bool hadPrevious = _storage.SetString(key, value, out LuaValue previous);
            OnEntryWritten(hadPrevious, previous, value, false, 0, -1);
            NotifyModeFieldChanged(key);
        }

        /// <summary>
        /// Sets the value associated to the specified key.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <param name="value">The value.</param>
        public void Set(int key, LuaValue value)
        {
            if (key <= 0)
            {
                this.CheckScriptOwnership(value);
                // Non-positive integers are not part of the array key space; route them exactly like
                // the equivalent Lua key so host and script writes address the same entry.
                LuaValue nonPositiveKey = LuaValue.FromNumber(key);
                bool replaced = _storage.SetValue(nonPositiveKey, value, out LuaValue previous);
                OnEntryWritten(replaced, previous, value, false, 0, -1);
                return;
            }

            SetIntegerValue(key, in value);
        }

        /// <summary>
        /// Writes a positive-integer-keyed value directly into table storage. This is the VM's
        /// raw-write path for tables without a metatable, so it performs ownership validation and
        /// maintains derived length and sandbox bookkeeping without a <c>__newindex</c> probe.
        /// </summary>
        /// <param name="key">The positive integer key.</param>
        /// <param name="value">The value to store.</param>
        internal void SetIntegerValue(int key, in LuaValue value)
        {
            this.CheckScriptOwnership(value);
            bool hadPrevious = _storage.SetInt(key, value, out LuaValue previousInt);
            OnEntryWritten(hadPrevious, previousInt, value, true, key, -1);
        }

        /// <summary>
        /// Sets the value associated to the specified key.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <param name="value">The value.</param>
        internal void SetValue(LuaValue key, LuaValue value)
        {
            if (key.IsNilOrNan())
            {
                if (key.IsNil)
                {
                    throw ScriptRuntimeException.TableIndexIsNil();
                }
                else
                {
                    throw ScriptRuntimeException.TableIndexIsNaN();
                }
            }

            if (key.Type == DataType.String)
            {
                Set(key.String, value);
                return;
            }

            if (key.Type == DataType.Number)
            {
                int idx = GetIntegralKey(key.Number);

                if (idx > 0)
                {
                    Set(idx, value);
                    return;
                }

                key = NormalizeNumericHashKey(key);
            }

            this.CheckScriptOwnership(key);
            this.CheckScriptOwnership(value);

            bool hadPrevious = _storage.SetValue(key, value, out LuaValue previous);
            OnEntryWritten(hadPrevious, previous, value, false, 0, -1);
        }

        /// <summary>
        /// Updates the value associated with an existing non-nil table entry without inserting a new
        /// entry. This is the VM's raw-write fast path: a <c>false</c> result means the key is absent
        /// (or holds nil), so the caller must run Lua's <c>__newindex</c> resolution before writing.
        /// </summary>
        /// <param name="key">The key to update.</param>
        /// <param name="value">The value to store.</param>
        /// <returns><c>true</c> when an existing non-nil entry was updated.</returns>
        internal bool TrySetExistingValue(LuaValue key, LuaValue value)
        {
            return TrySetExistingValue(key, value, stringKeyHash: -1);
        }

        /// <summary>
        /// Updates an existing non-nil integer-keyed table entry on the VM's raw-write fast path.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool TrySetExistingIntegerValue(int key, in LuaValue value)
        {
            if (NeedsOwnershipCheck(value))
            {
                return TrySetExistingIntegerValueChecked(key, value);
            }

            if (_constructorArrayLength == 0 && _nilEntryCount == 0 && !value.IsNil)
            {
                if (!_storage.TrySetIntExistingNonNil(key, in value, out bool previousWasNaN))
                {
                    return false;
                }

                if (_owner?.AllocationTracker != null)
                {
                    SyncTrackedMemory();
                }

                if (previousWasNaN)
                {
                    _cachedLength = -1;
                }

                return true;
            }

            return TrySetExistingIntegerValueCore(key, value);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool TrySetExistingIntegerValueChecked(int key, LuaValue value)
        {
            if (!HasExistingIntEntry(key))
            {
                return false;
            }

            this.CheckScriptOwnership(value);
            return TrySetExistingIntegerValueCore(key, value);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool TrySetExistingIntegerValueCore(int key, LuaValue value)
        {
            if (_storage.TrySetIntExisting(key, value, out LuaValue previous))
            {
                if (_constructorArrayLength == 0 && _nilEntryCount == 0 && !value.IsNil)
                {
                    if (_owner?.AllocationTracker != null)
                    {
                        SyncTrackedMemory();
                    }

                    if (previous.IsNilOrNan())
                    {
                        _cachedLength = -1;
                    }

                    return true;
                }

                CompleteExistingIntegerWrite(key, previous, value);
                return true;
            }

            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void CompleteExistingIntegerWrite(int key, LuaValue previous, LuaValue value)
        {
            OnEntryWritten(true, previous, value, true, key, -1);
        }

        /// <summary>
        /// Updates an existing non-nil table entry, reusing the hash of a compiled string-key
        /// instruction when one is available.
        /// </summary>
        internal bool TrySetExistingValue(LuaValue key, LuaValue value, int stringKeyHash)
        {
            if (key.IsNilOrNan())
            {
                return false;
            }

            bool valueNeedsOwnershipCheck = NeedsOwnershipCheck(value);

            if (key.Type == DataType.String)
            {
                if (valueNeedsOwnershipCheck && !HasExistingStringEntry(key.String, stringKeyHash))
                {
                    return false;
                }

                if (valueNeedsOwnershipCheck)
                {
                    this.CheckScriptOwnership(value);
                }

                bool updated =
                    stringKeyHash >= 0
                        ? _storage.TrySetStringExistingHashed(
                            key.String,
                            stringKeyHash,
                            value,
                            out LuaValue previousHashed
                        )
                        : _storage.TrySetStringExisting(key.String, value, out previousHashed);
                if (!updated && stringKeyHash >= 0)
                {
                    // The hash is an internal optimization; a stale or mismatched hash must not
                    // turn an existing entry into a __newindex call.
                    updated = _storage.TrySetStringExisting(key.String, value, out previousHashed);
                }

                if (updated)
                {
                    OnEntryWritten(true, previousHashed, value, false, 0, -1);
                    NotifyModeFieldChanged(key.String);
                    return true;
                }

                return false;
            }

            if (key.Type == DataType.Number)
            {
                int idx = GetIntegralKey(key.Number);

                if (idx > 0)
                {
                    if (valueNeedsOwnershipCheck && !HasExistingIntEntry(idx))
                    {
                        return false;
                    }

                    if (valueNeedsOwnershipCheck)
                    {
                        this.CheckScriptOwnership(value);
                    }

                    if (_storage.TrySetIntExisting(idx, value, out LuaValue previousInt))
                    {
                        OnEntryWritten(true, previousInt, value, true, idx, -1);
                        return true;
                    }

                    return false;
                }

                key = NormalizeNumericHashKey(key);
            }

            // Reference keys can cross script boundaries, so probe first: a missing key must
            // reach __newindex without an ownership validation that the old path deferred to
            // the eventual raw write.
            if (!HasExistingValueEntry(key))
            {
                return false;
            }

            this.CheckScriptOwnership(key);
            if (valueNeedsOwnershipCheck)
            {
                this.CheckScriptOwnership(value);
            }

            if (_storage.TrySetValueExisting(key, value, out LuaValue previousValue))
            {
                OnEntryWritten(true, previousValue, value, false, 0, -1);
                return true;
            }

            return false;
        }

        /// <summary>
        /// Completes a string-key update of an existing non-nil entry. Plain field overwrites
        /// with no constructor-array or nil-entry bookkeeping and no allocation tracker are a
        /// no-op beyond the storage version bump already performed by the store.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void CompleteExistingStringWrite(in LuaValue previous, in LuaValue value)
        {
            if (
                value.IsNil
                || _constructorArrayLength != 0
                || _nilEntryCount != 0
                || (_owner != null && _owner.AllocationTracker != null)
            )
            {
                OnEntryWritten(true, previous, value, false, 0, -1);
            }

            NotifyMetatableChanged();
        }

        private static bool NeedsOwnershipCheck(LuaValue value)
        {
            DataType type = value.Type;
            if (type <= DataType.String)
            {
                return false;
            }

            if (type == DataType.Tuple)
            {
                return true;
            }

            return value.ScriptPrivateResource != null;
        }

        private bool HasExistingStringEntry(string key, int stringKeyHash)
        {
            bool found =
                stringKeyHash >= 0
                    ? _storage.TryGetStringHashed(key, stringKeyHash, out LuaValue existing)
                    : _storage.TryGetString(key, out existing);
            if (!found && stringKeyHash >= 0)
            {
                found = _storage.TryGetString(key, out existing);
            }

            return found && !existing.IsNil;
        }

        private bool HasExistingIntEntry(int key)
        {
            return _storage.TryGetInt(key, out LuaValue existing) && !existing.IsNil;
        }

        private bool HasExistingValueEntry(LuaValue key)
        {
            return _storage.TryGetValue(key, out LuaValue existing) && !existing.IsNil;
        }

        /// <summary>
        /// Sets the value associated with the specified key.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <param name="value">The value.</param>
        public void Set(object key, LuaValue value)
        {
            if (key == null)
            {
                throw ScriptRuntimeException.TableIndexIsNil();
            }

            SetValue(LuaValue.FromObject(OwnerScript, key), value);
        }

        /// <summary>
        /// Sets the value associated with the specified keys.
        /// Multiple keys can be used to access subtables.
        /// </summary>
        /// <param name="keys">The keys.</param>
        /// <param name="value">The value.</param>
        public void Set(object[] keys, LuaValue value)
        {
            if (keys == null || keys.Length == 0)
            {
                throw ScriptRuntimeException.TableIndexIsNil();
            }

            ResolveMultipleKeys(keys, out object key).Set(key, value);
        }

        /// <summary>
        /// Sets the value associated with the specified caller-owned nested keys.
        /// Multiple keys can be used to access subtables.
        /// </summary>
        /// <param name="keys">The keys to access the table and subtables.</param>
        /// <param name="value">The value.</param>
        public void Set(ReadOnlySpan<object> keys, LuaValue value)
        {
            if (keys.Length == 0)
            {
                throw ScriptRuntimeException.TableIndexIsNil();
            }

            ResolveMultipleKeys(keys, out object key).Set(key, value);
        }

        /// <summary>
        /// Sets the value associated with the specified nested keys.
        /// Multiple keys can be used to access subtables.
        /// </summary>
        /// <param name="key1">The key used to locate the nested table.</param>
        /// <param name="key2">The key to set in the nested table.</param>
        /// <param name="value">The value.</param>
        public void Set(object key1, object key2, LuaValue value)
        {
            ResolveNestedKeys(key1, key2, out object key).Set(key, value);
        }

        /// <summary>
        /// Sets the value associated with the specified nested keys.
        /// Multiple keys can be used to access subtables.
        /// </summary>
        /// <param name="key1">The first key used to locate the nested table.</param>
        /// <param name="key2">The second key used to locate the nested table.</param>
        /// <param name="key3">The key to set in the nested table.</param>
        /// <param name="value">The value.</param>
        public void Set(object key1, object key2, object key3, LuaValue value)
        {
            ResolveNestedKeys(key1, key2, key3, out object key).Set(key, value);
        }

        /// <summary>
        /// Gets the value associated with the specified key.
        /// </summary>
        /// <param name="key">The key.</param>
        public LuaValue Get(string key)
        {
            //Contract.Ensures(Contract.Result<LuaValue>() != null);
            return TryRawGet(key, out LuaValue value) ? value : LuaValue.Nil;
        }

        /// <summary>
        /// Gets the value associated with the specified key.
        /// </summary>
        /// <param name="key">The key.</param>
        public LuaValue Get(int key)
        {
            //Contract.Ensures(Contract.Result<LuaValue>() != null);
            return TryRawGet(key, out LuaValue value) ? value : LuaValue.Nil;
        }

        /// <summary>
        /// Gets the value associated with the specified key.
        /// </summary>
        /// <param name="key">The key.</param>
        internal LuaValue GetValue(LuaValue key)
        {
            //Contract.Ensures(Contract.Result<LuaValue>() != null);
            return TryRawGetValue(key, out LuaValue value) ? value : LuaValue.Nil;
        }

        /// <summary>
        /// Gets the value associated with the specified key.
        /// (expressed as a <see cref="System.Object"/>).
        /// </summary>
        /// <param name="key">The key.</param>
        public LuaValue Get(object key)
        {
            //Contract.Ensures(Contract.Result<LuaValue>() != null);
            return TryRawGet(key, out LuaValue value) ? value : LuaValue.Nil;
        }

        /// <summary>
        /// Tries to get the value associated with a string key without conflating an absent entry
        /// with a present entry whose value is nil.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <param name="value">The stored value, or nil when the key is absent.</param>
        public bool TryRawGet(string key, out LuaValue value)
        {
            if (key == null)
            {
                value = LuaValue.Nil;
                return false;
            }

            return _storage.TryGetString(key, out value);
        }

        /// <summary>
        /// Tries to get the value associated with a compiled string literal key using its
        /// precomputed table hash.
        /// </summary>
        internal bool TryRawGetStringHashed(string key, int hash, out LuaValue value)
        {
            if (key == null)
            {
                value = LuaValue.Nil;
                return false;
            }

            return _storage.TryGetStringHashed(key, hash, out value);
        }

        /// <summary>
        /// Writes a stored non-nil string-keyed value directly into <paramref name="value"/> and
        /// returns the node index so a named-field cache can reuse the lookup. The destination is
        /// left untouched on a miss or present-nil entry.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool TryRawGetNonNilStringHashedNode(
            string key,
            int hash,
            ref LuaValue value,
            out int node
        )
        {
            if (key != null)
            {
                return _storage.TryGetNonNilStringHashedNode(key, hash, ref value, out node);
            }

            node = -1;
            return false;
        }

        /// <summary>
        /// Finds the live hash-node index for a string key.
        /// </summary>
        internal bool TryFindStringNode(string key, out int node)
        {
            if (key == null)
            {
                node = -1;
                return false;
            }

            return _storage.TryFindStringNode(key, out node);
        }

        /// <summary>
        /// Reads the current non-nil value at a cached node index after the caller validated the
        /// table's <see cref="StructureVersion"/>.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool TryGetCachedNodeNonNilValue(
            int node,
            long structureVersion,
            out LuaValue value
        )
        {
            return _storage.TryGetValidatedNodeNonNilValue(node, structureVersion, out value);
        }

        /// <summary>
        /// Updates the value at a cached string node index while preserving ownership, length,
        /// mutation-version, and nil-entry bookkeeping.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool TrySetExistingStringNode(int node, string key, in LuaValue value)
        {
            if (_storage.HasWeakStorage)
            {
                if (!HasExistingStringEntry(key, -1))
                {
                    return false;
                }

                if (NeedsOwnershipCheck(value))
                {
                    this.CheckScriptOwnership(value);
                }

                if (!_storage.TrySetStringExisting(key, value, out LuaValue previousWeak))
                {
                    return false;
                }

                CompleteExistingStringWrite(in previousWeak, in value);
                return true;
            }

            // A plain non-nil scalar write keeps structure, length, and nil bookkeeping
            // unchanged; allocation tracking observes structural bytes only, so its sync is a
            // no-op for this existing-node value update.
            if (
                !value.IsNil
                && !NeedsOwnershipCheck(value)
                && _constructorArrayLength == 0
                && _nilEntryCount == 0
            )
            {
                bool updated = _storage.TrySetValidatedExistingNodeNonNil(node, in value);
                if (updated)
                {
                    NotifyMetatableChanged();
                }

                return updated;
            }

            return TrySetExistingStringNodeSlow(node, in value);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool TrySetExistingStringNodeSlow(int node, in LuaValue value)
        {
            if (!_storage.TryGetNodeNonNilValue(node, out LuaValue previous))
            {
                return false;
            }

            if (NeedsOwnershipCheck(value))
            {
                this.CheckScriptOwnership(value);
            }

            _storage.SetNodeValue(node, in value);
            CompleteExistingStringWrite(in previous, in value);
            return true;
        }

        /// <summary>
        /// Updates an existing string entry using its precomputed hash and returns the node index
        /// for subsequent cached writes.
        /// </summary>
        internal bool TrySetExistingStringHashedNode(
            string key,
            int hash,
            in LuaValue value,
            out int node
        )
        {
            bool valueNeedsOwnershipCheck = NeedsOwnershipCheck(value);
            if (valueNeedsOwnershipCheck)
            {
                if (!HasExistingStringEntry(key, hash))
                {
                    node = -1;
                    return false;
                }

                this.CheckScriptOwnership(value);
            }

            long structureVersionBefore = _storage.StructureVersion;
            if (
                !_storage.TrySetStringNodeExistingHashed(
                    key,
                    hash,
                    in value,
                    out node,
                    out LuaValue previous
                )
            )
            {
                return false;
            }

            CompleteExistingStringWrite(in previous, in value);
            if (_storage.StructureVersion != structureVersionBefore)
            {
                node = -1;
            }

            return true;
        }

        /// <summary>
        /// Tries to get the value associated with an integer key without conflating an absent entry
        /// with a present entry whose value is nil.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <param name="value">The stored value, or nil when the key is absent.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryRawGet(int key, out LuaValue value)
        {
            return key > 0
                ? _storage.TryGetInt(key, out value)
                : _storage.TryGetValue(LuaValue.FromNumber(key), out value);
        }

        /// <summary>
        /// Tries to copy a non-nil value stored under a positive integer key directly into the
        /// destination, skipping the occupancy-bitmap check on the dense array fast path. The
        /// destination is written only on a non-nil hit.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool TryRawCopyNonNilPositiveIntTo(int key, ref LuaValue destination)
        {
            return _storage.TryCopyNonNilIntTo(key, ref destination);
        }

        /// <summary>
        /// Tries to get the value associated with a Lua key without conflating an absent entry with
        /// a present entry whose value is nil.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <param name="value">The stored value, or nil when the key is absent.</param>
        internal bool TryRawGetValue(LuaValue key, out LuaValue value)
        {
            switch (key.Type)
            {
                case DataType.String:
                    return TryRawGet(key.String, out value);
                case DataType.Number:
                {
                    if (key.IsInteger)
                    {
                        long integerKey = key.IntegerPayload;
                        if (integerKey >= 1 && integerKey <= int.MaxValue)
                        {
                            return _storage.TryGetInt((int)integerKey, out value);
                        }
                    }

                    int index = GetIntegralKey(key.Number);
                    if (index > 0)
                    {
                        return _storage.TryGetInt(index, out value);
                    }

                    key = NormalizeNumericHashKey(key);
                    break;
                }
            }

            return _storage.TryGetValue(key, out value);
        }

        /// <summary>
        /// Tries to get the value associated with a CLR key without conflating an absent entry with
        /// a present entry whose value is nil.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <param name="value">The stored value, or nil when the key is absent.</param>
        public bool TryRawGet(object key, out LuaValue value)
        {
            if (key == null)
            {
                value = LuaValue.Nil;
                return false;
            }

            return TryRawGetValue(LuaValue.FromObject(OwnerScript, key), out value);
        }

        /// <summary>
        /// Gets the value associated with the specified keys (expressed as an
        /// array of <see cref="System.Object"/>).
        /// This will marshall CLR and NovaSharp objects in the best possible way.
        /// Multiple keys can be used to access subtables.
        /// </summary>
        /// <param name="keys">The keys to access the table and subtables</param>
        public LuaValue Get(params object[] keys)
        {
            //Contract.Ensures(Contract.Result<LuaValue>() != null);
            return RawGet(keys);
        }

        /// <summary>
        /// Gets the value associated with the specified caller-owned nested keys.
        /// This will marshall CLR and NovaSharp objects in the best possible way.
        /// Multiple keys can be used to access subtables.
        /// </summary>
        /// <param name="keys">The keys to access the table and subtables.</param>
        public LuaValue Get(ReadOnlySpan<object> keys)
        {
            //Contract.Ensures(Contract.Result<LuaValue>() != null);
            return RawGet(keys);
        }

        /// <summary>
        /// Gets the value associated with the specified nested keys.
        /// This will marshall CLR and NovaSharp objects in the best possible way.
        /// Multiple keys can be used to access subtables.
        /// </summary>
        /// <param name="key1">The key used to locate the nested table.</param>
        /// <param name="key2">The key to access in the nested table.</param>
        public LuaValue Get(object key1, object key2)
        {
            //Contract.Ensures(Contract.Result<LuaValue>() != null);
            return RawGet(key1, key2);
        }

        /// <summary>
        /// Gets the value associated with the specified nested keys.
        /// This will marshall CLR and NovaSharp objects in the best possible way.
        /// Multiple keys can be used to access subtables.
        /// </summary>
        /// <param name="key1">The first key used to locate the nested table.</param>
        /// <param name="key2">The second key used to locate the nested table.</param>
        /// <param name="key3">The key to access in the nested table.</param>
        public LuaValue Get(object key1, object key2, object key3)
        {
            //Contract.Ensures(Contract.Result<LuaValue>() != null);
            return RawGet(key1, key2, key3);
        }

        /// <summary>
        /// Gets the value associated with the specified key,
        /// without bringing to Nil the non-existent values.
        /// </summary>
        /// <param name="key">The key.</param>
        public LuaValue RawGet(string key)
        {
            return TryRawGet(key, out LuaValue value) ? value : LuaValue.Nil;
        }

        /// <summary>
        /// Gets the value associated with the specified key,
        /// without bringing to Nil the non-existent values.
        /// </summary>
        /// <param name="key">The key.</param>
        public LuaValue RawGet(int key)
        {
            return TryRawGet(key, out LuaValue value) ? value : LuaValue.Nil;
        }

        /// <summary>
        /// Gets the value associated with the specified key,
        /// without bringing to Nil the non-existent values.
        /// </summary>
        /// <param name="key">The key.</param>
        internal LuaValue RawGetValue(LuaValue key)
        {
            return TryRawGetValue(key, out LuaValue value) ? value : LuaValue.Nil;
        }

        /// <summary>
        /// Gets the value associated with the specified key,
        /// without bringing to Nil the non-existent values.
        /// </summary>
        /// <param name="key">The key.</param>
        public LuaValue RawGet(object key)
        {
            return TryRawGet(key, out LuaValue value) ? value : LuaValue.Nil;
        }

        /// <summary>
        /// Gets the value associated with the specified keys (expressed as an
        /// array of <see cref="System.Object"/>).
        /// This will marshall CLR and NovaSharp objects in the best possible way.
        /// Multiple keys can be used to access subtables.
        /// </summary>
        /// <param name="keys">The keys to access the table and subtables</param>
        public LuaValue RawGet(params object[] keys)
        {
            if (keys == null || keys.Length == 0)
            {
                return LuaValue.Nil;
            }

            return ResolveMultipleKeys(keys, out object key).RawGet(key);
        }

        /// <summary>
        /// Gets the value associated with the specified caller-owned nested keys,
        /// without bringing to Nil the non-existent values.
        /// </summary>
        /// <param name="keys">The keys to access the table and subtables.</param>
        public LuaValue RawGet(ReadOnlySpan<object> keys)
        {
            if (keys.Length == 0)
            {
                return LuaValue.Nil;
            }

            return ResolveMultipleKeys(keys, out object key).RawGet(key);
        }

        /// <summary>
        /// Gets the value associated with the specified nested keys,
        /// without bringing to Nil the non-existent values.
        /// </summary>
        /// <param name="key1">The key used to locate the nested table.</param>
        /// <param name="key2">The key to access in the nested table.</param>
        public LuaValue RawGet(object key1, object key2)
        {
            return ResolveNestedKeys(key1, key2, out object key).RawGet(key);
        }

        /// <summary>
        /// Gets the value associated with the specified nested keys,
        /// without bringing to Nil the non-existent values.
        /// </summary>
        /// <param name="key1">The first key used to locate the nested table.</param>
        /// <param name="key2">The second key used to locate the nested table.</param>
        /// <param name="key3">The key to access in the nested table.</param>
        public LuaValue RawGet(object key1, object key2, object key3)
        {
            return ResolveNestedKeys(key1, key2, key3, out object key).RawGet(key);
        }

        private bool OnEntryRemoved(bool removed, bool isNumber)
        {
            if (!removed)
            {
                return false;
            }

            if (_constructorArrayLength > 0)
            {
                _constructorArrayLength = 0;
                _cachedLength = -1;
            }
            else if (isNumber)
            {
                _cachedLength = -1;
            }

            if (_storage.Count == 0)
            {
                // An emptied table should not keep holding its tables against a memory limit.
                _storage.Clear();
                _nilEntryCount = 0;
            }

            SyncTrackedMemory();
            return true;
        }

        /// <summary>
        /// Remove the value associated with the specified key from the table.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns><c>true</c> if values was successfully removed; otherwise, <c>false</c>.</returns>
        public bool Remove(string key)
        {
            if (key == null)
            {
                return false;
            }

            bool removed = OnEntryRemoved(_storage.RemoveString(key), false);
            if (removed)
            {
                NotifyModeFieldChanged(key);
            }

            return removed;
        }

        /// <summary>
        /// Remove the value associated with the specified key from the table.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns><c>true</c> if values was successfully removed; otherwise, <c>false</c>.</returns>
        public bool Remove(int key)
        {
            // Non-positive keys are not part of the array key space, so they route -- and report --
            // exactly as Set(int) and RemoveValue(LuaValue) do for the same key.
            bool isArrayKey = key > 0;
            bool removed = isArrayKey
                ? _storage.RemoveInt(key)
                : _storage.RemoveValue(LuaValue.FromNumber(key));
            return OnEntryRemoved(removed, isArrayKey);
        }

        /// <summary>
        /// Remove the value associated with the specified key from the table.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns><c>true</c> if values was successfully removed; otherwise, <c>false</c>.</returns>
        internal bool RemoveValue(LuaValue key)
        {
            switch (key.Type)
            {
                case DataType.String:
                    return Remove(key.String);
                case DataType.Number:
                {
                    int idx = GetIntegralKey(key.Number);
                    if (idx > 0)
                    {
                        return Remove(idx);
                    }

                    key = NormalizeNumericHashKey(key);
                    break;
                }
            }

            return OnEntryRemoved(_storage.RemoveValue(key), false);
        }

        /// <summary>
        /// Remove the value associated with the specified key from the table.
        /// </summary>
        /// <param name="key">The key.</param>
        /// <returns><c>true</c> if values was successfully removed; otherwise, <c>false</c>.</returns>
        public bool Remove(object key)
        {
            return key != null && RemoveValue(LuaValue.FromObject(OwnerScript, key));
        }

        /// <summary>
        /// Remove the value associated with the specified keys from the table.
        /// Multiple keys can be used to access subtables.
        /// </summary>
        /// <param name="keys">The key.</param>
        /// <returns><c>true</c> if values was successfully removed; otherwise, <c>false</c>.</returns>
        public bool Remove(params object[] keys)
        {
            return keys is { Length: > 0 } && ResolveMultipleKeys(keys, out object key).Remove(key);
        }

        /// <summary>
        /// Remove the value associated with the specified caller-owned nested keys from the table.
        /// Multiple keys can be used to access subtables.
        /// </summary>
        /// <param name="keys">The key.</param>
        /// <returns><c>true</c> if values was successfully removed; otherwise, <c>false</c>.</returns>
        public bool Remove(ReadOnlySpan<object> keys)
        {
            return keys.Length > 0 && ResolveMultipleKeys(keys, out object key).Remove(key);
        }

        /// <summary>
        /// Remove the value associated with the specified nested keys from the table.
        /// Multiple keys can be used to access subtables.
        /// </summary>
        /// <param name="key1">The key used to locate the nested table.</param>
        /// <param name="key2">The key to remove from the nested table.</param>
        /// <returns><c>true</c> if values was successfully removed; otherwise, <c>false</c>.</returns>
        public bool Remove(object key1, object key2)
        {
            return ResolveNestedKeys(key1, key2, out object key).Remove(key);
        }

        /// <summary>
        /// Remove the value associated with the specified nested keys from the table.
        /// Multiple keys can be used to access subtables.
        /// </summary>
        /// <param name="key1">The first key used to locate the nested table.</param>
        /// <param name="key2">The second key used to locate the nested table.</param>
        /// <param name="key3">The key to remove from the nested table.</param>
        /// <returns><c>true</c> if values was successfully removed; otherwise, <c>false</c>.</returns>
        public bool Remove(object key1, object key2, object key3)
        {
            return ResolveNestedKeys(key1, key2, key3, out object key).Remove(key);
        }

        /// <summary>
        /// Collects the dead keys. This frees up memory but invalidates pending iterators.
        /// It's called automatically internally when the semantics of Lua tables allow, but can be forced
        /// externally if it's known that no iterators are pending.
        /// </summary>
        public void CollectDeadKeys()
        {
            _storage.CollectDeadKeys();

            if (_storage.Count == 0)
            {
                _storage.Clear();
            }

            _nilEntryCount = 0;
            _constructorArrayLength = 0;
            _cachedLength = -1;
            SyncTrackedMemory();
        }

        /// <summary>
        /// Advances a traversal cursor and reports whether the cursor was valid.
        /// </summary>
        /// <param name="v">
        /// The current cursor, or <see cref="LuaValue.Nil"/> to start a traversal.
        /// </param>
        /// <param name="pair">
        /// The next non-nil pair, or <see cref="TablePair.Nil"/> once the traversal is exhausted.
        /// Undefined when the method returns <c>false</c>.
        /// </param>
        /// <returns>
        /// <c>true</c> while <paramref name="v"/> is nil or a live key of this table;
        /// <c>false</c> when <paramref name="v"/> is not a valid cursor.
        /// </returns>
        internal bool TryNextKey(LuaValue v, out TablePair pair)
        {
            int arrayIndex;
            int nodeIndex;
            if (v.IsNil)
            {
                arrayIndex = 0;
                nodeIndex = 0;
            }
            else if (!TryLocateKey(v, out arrayIndex, out nodeIndex))
            {
                pair = TablePair.Nil;
                return false;
            }

            if (_storage.TryAdvance(ref arrayIndex, ref nodeIndex, skipNilValues: true, out pair))
            {
                return true;
            }

            pair = TablePair.Nil;
            return true;
        }

        /// <summary>
        /// Resolves the traversal cursor that sits immediately after <paramref name="key"/>.
        /// </summary>
        private bool TryLocateKey(LuaValue key, out int arrayIndex, out int nodeIndex)
        {
            switch (key.Type)
            {
                case DataType.String:
                    return _storage.TryLocateString(key.String, out arrayIndex, out nodeIndex);
                case DataType.Number:
                {
                    LuaCompatibilityVersion version = ResolveCompatibilityVersion();
                    bool integralFloat =
                        key.LuaNumber.IsFloat
                        && (
                            key.LuaNumber.ToDouble == 0.0
                            || LuaNumber.TryConvertToInteger(key.LuaNumber.ToDouble, out _)
                        );

                    // Lua 5.4+ stores exact integral floats as integer keys and rejects
                    // the float spelling as a traversal cursor, even though normal lookup
                    // treats the two spellings as the same key.
                    if (integralFloat && version >= LuaCompatibilityVersion.Lua54)
                    {
                        arrayIndex = 0;
                        nodeIndex = 0;
                        return false;
                    }

                    int idx = GetIntegralKey(key.Number);
                    if (idx > 0)
                    {
                        bool located = _storage.TryLocateInt(idx, out arrayIndex, out nodeIndex);
                        if (
                            located
                            && integralFloat
                            && version == LuaCompatibilityVersion.Lua53
                            && _storage.IsArrayPartCursor(idx, nodeIndex)
                            && !HasSingleKeyedConstructorIntegerKey()
                        )
                        {
                            arrayIndex = 0;
                            nodeIndex = 0;
                            return false;
                        }

                        return located;
                    }

                    key = NormalizeNumericHashKey(key);
                    break;
                }
            }

            return _storage.TryLocateValue(key, out arrayIndex, out nodeIndex);
        }

        /// <summary>
        /// Advances a traversal cursor, used by the allocation-free table enumerators.
        /// </summary>
        internal bool TryAdvanceEntry(
            ref int arrayIndex,
            ref int nodeIndex,
            bool skipNilValues,
            out TablePair pair
        )
        {
            return _storage.TryAdvance(ref arrayIndex, ref nodeIndex, skipNilValues, out pair);
        }

        /// <summary>
        /// Gets the length of the "array part".
        /// </summary>
        public int Length
        {
            get
            {
                if (_storage.HasWeakStorage)
                {
                    _cachedLength = -1;
                }

                if (_cachedLength >= 0)
                {
                    return _cachedLength;
                }

                LuaCompatibilityVersion version = ResolveCompatibilityVersion();

                if (_constructorArrayLength > 0 && version != LuaCompatibilityVersion.Lua55)
                {
                    _cachedLength =
                        version == LuaCompatibilityVersion.Lua54
                            ? CalculateLua54ConstructorLength()
                            : CalculatePreLua54ConstructorLength();
                    return _cachedLength;
                }

                _cachedLength = CalculatePrefixLength();
                return _cachedLength;
            }
        }

        private bool HasSingleKeyedConstructorIntegerKey()
        {
            // A lone keyed constructor field remains in PUC Lua 5.3's hash part; a list
            // field, a second field, or a later integer write triggers an array rehash.
            return _initArray == 0 && _constructorArrayLength == 1 && _storage.Count == 1;
        }

        private LuaValue NormalizeNumericHashKey(LuaValue key)
        {
            LuaNumber number = key.LuaNumber;
            if (_roundsNumericKeys)
            {
                return number.IsInteger && !LuaNumber.InExactDoubleRange(number.AsInteger)
                    ? LuaValue.NewFloat(number.ToDouble)
                    : key;
            }

            // Lua 5.3+ stores a float key with an exact integer value as an integer key.
            // Negative zero is an exact integer key even though arithmetic keeps its sign.
            if (number.IsFloat && number.ToDouble == 0.0)
            {
                return LuaValue.NewInteger(0);
            }

            return
                number.IsFloat && LuaNumber.TryConvertToInteger(number.ToDouble, out long integral)
                ? LuaValue.NewInteger(integral)
                : key;
        }

        private LuaCompatibilityVersion ResolveCompatibilityVersion()
        {
            return _owner == null
                ? LuaVersionDefaults.CurrentDefault
                : LuaVersionDefaults.Resolve(_owner.Options.CompatibilityVersion);
        }

        private int CalculatePrefixLength()
        {
            int length = 0;
            while (IsArrayValueNotNil(length + 1))
            {
                length++;
            }

            return length;
        }

        private int CalculatePreLua54ConstructorLength()
        {
            if (IsArrayValueNotNil(_constructorArrayLength))
            {
                return _constructorArrayLength;
            }

            int low = 0;
            int high = _constructorArrayLength;

            while (high - low > 1)
            {
                int middle = (low + high) / 2;
                if (IsArrayValueNotNil(middle))
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }

            return low;
        }

        private int CalculateLua54ConstructorLength()
        {
            for (int i = _constructorArrayLength; i > 0; i--)
            {
                if (IsArrayValueNotNil(i))
                {
                    return i;
                }
            }

            return 0;
        }

        private bool IsArrayValueNotNil(int index)
        {
            if (index < 1)
            {
                return false;
            }

            return _storage.TryGetInt(index, out LuaValue value) && value.IsNotNil();
        }

        /// <summary>
        /// Initializes a keyed field while a table constructor is still being evaluated.
        /// </summary>
        internal void InitNextKey(LuaValue key, LuaValue value)
        {
            if (key.IsNilOrNan())
            {
                if (key.IsNil)
                {
                    throw ScriptRuntimeException.TableIndexIsNil();
                }

                throw ScriptRuntimeException.TableIndexIsNaN();
            }

            value = value.ToScalar();

            if (key.Type == DataType.String)
            {
                this.CheckScriptOwnership(value);
                bool hadPrevious = _storage.SetString(
                    key.String,
                    value,
                    out LuaValue previousString
                );
                OnEntryWritten(
                    hadPrevious,
                    previousString,
                    value,
                    false,
                    0,
                    -1,
                    isConstructorField: true
                );
                NotifyModeFieldChanged(key.String);
                return;
            }

            if (key.Type == DataType.Number)
            {
                int idx = GetIntegralKey(key.Number);

                if (idx > 0)
                {
                    this.CheckScriptOwnership(value);
                    bool hadPrevious = _storage.SetInt(idx, value, out LuaValue previousInt);
                    OnEntryWritten(
                        hadPrevious,
                        previousInt,
                        value,
                        true,
                        idx,
                        -1,
                        isConstructorField: true
                    );
                    ExtendConstructorArrayLengthThroughContiguousFields();
                    return;
                }

                key = NormalizeNumericHashKey(key);
            }

            this.CheckScriptOwnership(key);
            this.CheckScriptOwnership(value);

            bool replaced = _storage.SetValue(key, value, out LuaValue previous);
            OnEntryWritten(replaced, previous, value, false, 0, -1, isConstructorField: true);
        }

        /// <summary>
        /// Initializes the hidden array iteration keys used by `next`/`ipairs` while inserting complex values (tables/functions).
        /// </summary>
        internal void InitNextArrayKeys(LuaValue val, bool lastPosition)
        {
            if (val.Type == DataType.Tuple && lastPosition)
            {
                foreach (LuaValue v in val.Tuple)
                {
                    InitNextArrayKeys(v, true);
                }
            }
            else
            {
                LuaValue value = val.ToScalar();
                this.CheckScriptOwnership(value);
                _initArray++;
                bool hadPrevious = _storage.SetInt(_initArray, value, out LuaValue previous);
                OnEntryWritten(
                    hadPrevious,
                    previous,
                    value,
                    true,
                    _initArray,
                    -1,
                    isConstructorField: true
                );
                _constructorArrayLength = _initArray;
                ExtendConstructorArrayLengthThroughContiguousFields();
            }
        }

        private void ExtendConstructorArrayLengthThroughContiguousFields()
        {
            if (_constructorArrayLength > 0 && !IsArrayValueNotNil(_constructorArrayLength))
            {
                return;
            }

            while (IsArrayValueNotNil(_constructorArrayLength + 1))
            {
                _constructorArrayLength++;
            }
        }

        /// <summary>
        /// Gets the meta-table associated with this instance.
        /// </summary>
        public Table MetaTable
        {
            get { return _metaTable; }
            set
            {
                this.CheckScriptOwnership(value);
                _metaTable = value;
                if (value != null)
                {
                    value._storage.MarkUsedAsMetatable();
                    value._storage.PublishedWeakMode = value.ReadOwnWeakMode();
                    WeakTableRegistry.Register(this);
                }

                RefreshWeakMode();
            }
        }
        private Table _metaTable;

        private void NotifyModeFieldChanged(string key)
        {
            if (
                _storage.IsUsedAsMetatable
                && string.Equals(key, Metamethods.Mode, StringComparison.Ordinal)
            )
            {
                _storage.PublishedWeakMode = ReadOwnWeakMode();
                WeakTableRegistry.RefreshTablesUsingMetatable(this);
            }
        }

        private void NotifyMetatableChanged()
        {
            if (_storage.IsUsedAsMetatable)
            {
                _storage.PublishedWeakMode = ReadOwnWeakMode();
                WeakTableRegistry.RefreshTablesUsingMetatable(this);
            }
        }

        private byte ReadOwnWeakMode()
        {
            byte mode = 0;
            if (
                TryRawGet(Metamethods.Mode, out LuaValue modeValue)
                && modeValue.Type == DataType.String
            )
            {
                string text = modeValue.String;
                if (text != null)
                {
                    for (int i = 0; i < text.Length; i++)
                    {
                        char c = text[i];
                        if (c == '\0')
                        {
                            break;
                        }

                        if (c == 'k')
                        {
                            mode |= WeakTableStorage.ModeWeakKeys;
                        }
                        else if (c == 'v')
                        {
                            mode |= WeakTableStorage.ModeWeakValues;
                        }
                    }
                }
            }

            return mode;
        }

        /// Gets whether this table currently uses weak-table backing storage.
        internal bool HasWeakStorage => _storage.HasWeakStorage;

        /// Gets or sets whether this table is in the per-script weak-table registry.
        internal bool WeakRegistryRegistered
        {
            get { return _storage.WeakRegistryRegistered; }
            set { _storage.WeakRegistryRegistered = value; }
        }

        /// Reads the metatable __mode field and migrates storage to match.
        internal void RefreshWeakMode()
        {
            byte mode = _metaTable?._storage.PublishedWeakMode ?? 0;
            if (_storage.SetWeakMode(mode, ResolveCompatibilityVersion()))
            {
                _cachedLength = -1;
                SyncTrackedMemory();
            }
        }

        /// Removes weak entries collected by the host collector.
        internal void SweepWeakEntries(bool updateOwnerState)
        {
            bool changed = _storage.SweepWeakEntries();
            if (updateOwnerState)
            {
                if (changed)
                {
                    _cachedLength = -1;
                }

                SyncTrackedMemory();
            }
        }

        /// <summary>
        /// Enumerates the key/value pairs.
        /// </summary>
        /// <returns></returns>
        public IEnumerable<TablePair> Pairs => EnumeratePairs();

        /// <summary>
        /// Enumerates the keys.
        /// </summary>
        /// <returns></returns>
        public IEnumerable<LuaValue> Keys => EnumerateKeys();

        /// <summary>
        /// Enumerates the values
        /// </summary>
        /// <returns></returns>
        public IEnumerable<LuaValue> Values => EnumerateValues();

        private IEnumerable<TablePair> EnumeratePairs()
        {
            int arrayIndex = 0;
            int nodeIndex = 0;
            while (_storage.TryAdvance(ref arrayIndex, ref nodeIndex, false, out TablePair pair))
            {
                yield return pair;
            }
        }

        private IEnumerable<LuaValue> EnumerateKeys()
        {
            int arrayIndex = 0;
            int nodeIndex = 0;
            while (_storage.TryAdvance(ref arrayIndex, ref nodeIndex, false, out TablePair pair))
            {
                yield return pair.Key;
            }
        }

        private IEnumerable<LuaValue> EnumerateValues()
        {
            int arrayIndex = 0;
            int nodeIndex = 0;
            while (_storage.TryAdvance(ref arrayIndex, ref nodeIndex, false, out TablePair pair))
            {
                yield return pair.Value;
            }
        }

        /// <summary>
        /// Gets a struct-based enumerator for iterating over key/value pairs without heap allocation.
        /// </summary>
        /// <returns>A <see cref="TablePairsEnumerator"/> that can be used in foreach loops.</returns>
        /// <remarks>
        /// Use this method in hot paths where avoiding allocations is important.
        /// For general use, the <see cref="Pairs"/> property is more convenient.
        /// </remarks>
        [SuppressMessage(
            "Design",
            "CA1024:Use properties where appropriate",
            Justification = "Method returns a new struct enumerator instance each call for foreach pattern."
        )]
        public TablePairsEnumerator GetPairsEnumerator()
        {
            return new TablePairsEnumerator(this);
        }

        /// <summary>
        /// Gets a struct-based enumerator for iterating over keys without heap allocation.
        /// </summary>
        /// <returns>A <see cref="TableKeysEnumerator"/> that can be used in foreach loops.</returns>
        [SuppressMessage(
            "Design",
            "CA1024:Use properties where appropriate",
            Justification = "Method returns a new struct enumerator instance each call for foreach pattern."
        )]
        public TableKeysEnumerator GetKeysEnumerator()
        {
            return new TableKeysEnumerator(this);
        }

        /// <summary>
        /// Gets a struct-based enumerator for iterating over values without heap allocation.
        /// </summary>
        /// <returns>A <see cref="TableValuesEnumerator"/> that can be used in foreach loops.</returns>
        [SuppressMessage(
            "Design",
            "CA1024:Use properties where appropriate",
            Justification = "Method returns a new struct enumerator instance each call for foreach pattern."
        )]
        public TableValuesEnumerator GetValuesEnumerator()
        {
            return new TableValuesEnumerator(this);
        }

        /// <summary>
        /// Gets a struct-based enumerator for iterating over non-nil key/value pairs without heap allocation.
        /// </summary>
        /// <returns>A <see cref="TableNonNilPairsEnumerator"/> that can be used in foreach loops.</returns>
        [SuppressMessage(
            "Design",
            "CA1024:Use properties where appropriate",
            Justification = "Method returns a new struct enumerator instance each call for foreach pattern."
        )]
        public TableNonNilPairsEnumerator GetNonNilPairsEnumerator()
        {
            return new TableNonNilPairsEnumerator(this);
        }

        /// <summary>
        /// Fills the destination span with key/value pairs from the table.
        /// </summary>
        /// <param name="destination">The span to fill.</param>
        /// <returns>The number of pairs written to the span.</returns>
        /// <remarks>
        /// This method does not allocate and is suitable for hot paths.
        /// If the destination is smaller than the table, only the first entries are copied.
        /// </remarks>
        public int FillPairs(Span<TablePair> destination)
        {
            int index = 0;
            int arrayIndex = 0;
            int nodeIndex = 0;
            while (
                index < destination.Length
                && _storage.TryAdvance(ref arrayIndex, ref nodeIndex, false, out TablePair pair)
            )
            {
                destination[index++] = pair;
            }
            return index;
        }

        /// <summary>
        /// Fills the destination span with keys from the table.
        /// </summary>
        /// <param name="destination">The span to fill.</param>
        /// <returns>The number of keys written to the span.</returns>
        public int FillKeys(Span<LuaValue> destination)
        {
            int index = 0;
            int arrayIndex = 0;
            int nodeIndex = 0;
            while (
                index < destination.Length
                && _storage.TryAdvance(ref arrayIndex, ref nodeIndex, false, out TablePair pair)
            )
            {
                destination[index++] = pair.Key;
            }
            return index;
        }

        /// <summary>
        /// Fills the destination span with values from the table.
        /// </summary>
        /// <param name="destination">The span to fill.</param>
        /// <returns>The number of values written to the span.</returns>
        public int FillValues(Span<LuaValue> destination)
        {
            int index = 0;
            int arrayIndex = 0;
            int nodeIndex = 0;
            while (
                index < destination.Length
                && _storage.TryAdvance(ref arrayIndex, ref nodeIndex, false, out TablePair pair)
            )
            {
                destination[index++] = pair.Value;
            }
            return index;
        }

        /// <summary>
        /// Fills the destination collection with key/value pairs, clearing it first.
        /// </summary>
        /// <typeparam name="TCollection">The type of the collection.</typeparam>
        /// <param name="destination">The collection to fill.</param>
        /// <returns>The collection for fluent chaining.</returns>
        public TCollection FillPairs<TCollection>(TCollection destination)
            where TCollection : ICollection<TablePair>
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            destination.Clear();
            int arrayIndex = 0;
            int nodeIndex = 0;
            while (_storage.TryAdvance(ref arrayIndex, ref nodeIndex, false, out TablePair pair))
            {
                destination.Add(pair);
            }
            return destination;
        }

        /// <summary>
        /// Fills the destination collection with keys, clearing it first.
        /// </summary>
        /// <typeparam name="TCollection">The type of the collection.</typeparam>
        /// <param name="destination">The collection to fill.</param>
        /// <returns>The collection for fluent chaining.</returns>
        public TCollection FillKeys<TCollection>(TCollection destination)
            where TCollection : ICollection<LuaValue>
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            destination.Clear();
            int arrayIndex = 0;
            int nodeIndex = 0;
            while (_storage.TryAdvance(ref arrayIndex, ref nodeIndex, false, out TablePair pair))
            {
                destination.Add(pair.Key);
            }
            return destination;
        }

        /// <summary>
        /// Fills the destination collection with values, clearing it first.
        /// </summary>
        /// <typeparam name="TCollection">The type of the collection.</typeparam>
        /// <param name="destination">The collection to fill.</param>
        /// <returns>The collection for fluent chaining.</returns>
        public TCollection FillValues<TCollection>(TCollection destination)
            where TCollection : ICollection<LuaValue>
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            destination.Clear();
            int arrayIndex = 0;
            int nodeIndex = 0;
            while (_storage.TryAdvance(ref arrayIndex, ref nodeIndex, false, out TablePair pair))
            {
                destination.Add(pair.Value);
            }
            return destination;
        }

        /// <summary>
        /// Gets the total number of entries in the table, including nil entries.
        /// </summary>
        /// <remarks>
        /// This count includes entries where the value has been set to nil.
        /// For the "array length" (consecutive non-nil integer keys starting at 1), use <see cref="Length"/>.
        /// </remarks>
        public int Count => _storage.Count;
    }
}
