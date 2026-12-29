namespace WallstopStudios.NovaSharp.Interpreter.Execution.Scopes
{
    using System.Runtime.CompilerServices;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;

    /// <summary>
    /// Inline storage for a Lua local variable, promoted to a heap cell only when captured.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A default slot is inactive and reads as <see cref="LuaValue.Nil"/>. Assignment activates the
    /// slot without allocating. Capturing promotes it to an <see cref="UpvalueCell"/> shared by the
    /// frame and every closure over that local.
    /// </para>
    /// <para>
    /// The explicit active state preserves the distinction between an out-of-scope local and an
    /// in-scope local whose value is nil. Clearing a pooled local-scope array restores the inactive
    /// default and drops the frame's reference to any escaped cell without mutating that cell.
    /// </para>
    /// </remarks>
    internal struct ValueSlot
    {
        private LuaValue _inlineValue;
        private UpvalueCell _capturedCell;
        private bool _isActive;

        /// <summary>
        /// Initializes an active slot holding the specified value.
        /// </summary>
        /// <param name="value">The initial value.</param>
        internal ValueSlot(in LuaValue value)
        {
            _inlineValue = value;
            _capturedCell = null;
            _isActive = true;
        }

        /// <summary>
        /// Gets whether this local is currently in scope.
        /// </summary>
        internal bool IsActive
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return _isActive; }
        }

        /// <summary>
        /// Gets the value currently held by this slot. Inactive slots read as nil.
        /// </summary>
        internal LuaValue Value
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return _capturedCell?.Value ?? _inlineValue; }
        }

        /// <summary>
        /// Gets a readonly reference to a slot's current value without copying the LuaValue.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static ref readonly LuaValue GetValueReference(ref ValueSlot slot)
        {
            if (slot._capturedCell == null)
            {
                return ref slot._inlineValue;
            }

            return ref slot._capturedCell.ValueReference;
        }

        /// <summary>
        /// Activates the local and assigns its value.
        /// </summary>
        /// <remarks>
        /// Passes the value by readonly reference: this method inlines into the dispatch loop,
        /// and a by-value parameter copy of a table or closure could stay live in the inlined
        /// frame across a later host callback that forces GC.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void Assign(in LuaValue value)
        {
            _isActive = true;
            if (_capturedCell == null)
            {
                value.CopyTo(ref _inlineValue);
            }
            else
            {
                _capturedCell.SetValue(in value);
            }
        }

        /// <summary>
        /// Replaces the slot with a fresh inline value and drops any captured-cell link, matching
        /// per-iteration loop variable semantics without a struct copy write barrier.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void AssignFresh(in LuaValue value)
        {
            _capturedCell = null;
            _isActive = true;
            value.CopyTo(ref _inlineValue);
        }

        /// <summary>
        /// Replaces the slot with a fresh integer value and drops any captured-cell link.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void AssignFreshInteger(long value)
        {
            _capturedCell = null;
            _isActive = true;
            LuaValue.CopyIntegerTo(ref _inlineValue, value);
        }

        /// <summary>
        /// Replaces the slot with a fresh floating-point value and drops any captured-cell link.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void AssignFreshNumber(double value)
        {
            _capturedCell = null;
            _isActive = true;
            LuaValue.CopyFloatTo(ref _inlineValue, value);
        }

        /// <summary>
        /// Copies the current slot value into an existing destination without an intermediate
        /// struct return.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void CopyValueTo(ref LuaValue destination)
        {
            if (_capturedCell == null)
            {
                _inlineValue.CopyTo(ref destination);
            }
            else
            {
                _capturedCell.CopyValueTo(ref destination);
            }
        }

        /// <summary>
        /// Activates this local and returns its stable captured cell.
        /// </summary>
        internal UpvalueCell Capture()
        {
            _isActive = true;
            return _capturedCell ??= new UpvalueCell(_inlineValue);
        }

        /// <summary>
        /// Marks the frame-local slot out of scope without mutating an escaped captured cell.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void Deactivate()
        {
            this = default;
        }
    }

    /// <summary>
    /// Heap identity shared by closures which capture the same Lua local.
    /// </summary>
    internal sealed class UpvalueCell
    {
        private LuaValue _value;

        internal UpvalueCell(in LuaValue value)
        {
            _value = value;
        }

        /// <summary>
        /// Gets or sets the value shared by every closure over this cell.
        /// </summary>
        internal LuaValue Value
        {
            get { return _value; }
            set { _value = value; }
        }

        /// <summary>Gets a readonly reference to this cell's value.</summary>
        internal ref readonly LuaValue ValueReference
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get { return ref _value; }
        }

        /// <summary>
        /// Writes the cell without a by-value parameter copy on hot store paths.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void SetValue(in LuaValue value)
        {
            value.CopyTo(ref _value);
        }

        /// <summary>
        /// Copies the cell value directly into an existing destination slot.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void CopyValueTo(ref LuaValue destination)
        {
            _value.CopyTo(ref destination);
        }
    }
}
