namespace NovaSharp
{
    using System;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;

    /// <summary>
    /// Public Lua table wrapper.
    /// </summary>
    public sealed class LuaTable
    {
        private readonly Script _script;
        private readonly Table _table;

        internal LuaTable(Script script, Table table)
        {
            if (script == null)
            {
                throw new ArgumentNullException(nameof(script));
            }

            if (table == null)
            {
                throw new ArgumentNullException(nameof(table));
            }

            _script = script;
            _table = table;
        }

        /// <summary>
        /// Gets or sets a value by string key.
        /// </summary>
        public LuaValue this[string key]
        {
            get { return Get(key); }
            set { Set(key, value); }
        }

        /// <summary>
        /// Gets or sets a value by one-based integer key.
        /// </summary>
        public LuaValue this[int key]
        {
            get { return Get(key); }
            set { Set(key, value); }
        }

        /// <summary>
        /// Gets the contiguous array length.
        /// </summary>
        public int Length
        {
            get
            {
                _script.ThrowIfDisposed();
                return _table.Length;
            }
        }

        /// <summary>
        /// Advances a Lua <c>next</c> traversal cursor without allocating an iteration snapshot.
        /// </summary>
        /// <param name="key">
        /// The current cursor, or <see cref="LuaValue.Nil"/> to start a traversal.
        /// </param>
        /// <param name="nextKey">
        /// The next non-nil key, or <see cref="LuaValue.Nil"/> once the traversal is exhausted.
        /// </param>
        /// <param name="value">The value associated with <paramref name="nextKey"/>.</param>
        /// <returns>
        /// <c>true</c> while <paramref name="key"/> is nil or a live key of this table;
        /// <c>false</c> when <paramref name="key"/> is not a valid traversal cursor.
        /// </returns>
        /// <remarks>
        /// Table mutation during traversal follows Lua <c>next</c> semantics: existing fields may
        /// be cleared, but assigning to a new field makes the cursor behavior undefined.
        /// </remarks>
        public bool TryGetNext(LuaValue key, out LuaValue nextKey, out LuaValue value)
        {
            _script.ThrowIfDisposed();
            try
            {
                LuaValue cursor = key.ToDynValue(_script);
                if (_table.TryNextKey(cursor, out TablePair pair))
                {
                    nextKey = LuaValue.Wrap(_script, pair.Key);
                    value = LuaValue.Wrap(_script, pair.Value);
                    return true;
                }
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }

            nextKey = LuaValue.Nil;
            value = LuaValue.Nil;
            return false;
        }

        /// <summary>
        /// Gets a value by string key.
        /// </summary>
        public LuaValue Get(string key)
        {
            _script.ThrowIfDisposed();
            try
            {
                return LuaValue.Wrap(_script, _table.Get(key));
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Gets a value by one-based integer key.
        /// </summary>
        public LuaValue Get(int key)
        {
            _script.ThrowIfDisposed();
            try
            {
                return LuaValue.Wrap(_script, _table.Get(key));
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Sets a value by string key.
        /// </summary>
        public void Set(string key, LuaValue value)
        {
            _script.ThrowIfDisposed();
            try
            {
                _table.Set(key, value.ToDynValue(_script));
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Sets a value by one-based integer key.
        /// </summary>
        public void Set(int key, LuaValue value)
        {
            _script.ThrowIfDisposed();
            try
            {
                _table.Set(key, value.ToDynValue(_script));
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Sets or clears this table's metatable.
        /// </summary>
        /// <remarks>
        /// This host-side API bypasses Lua's <c>__metatable</c> protection and is not equivalent
        /// to Lua's <c>setmetatable</c> library function.
        /// </remarks>
        public void SetMetatable(LuaTable metatable)
        {
            _script.ThrowIfDisposed();
            if (metatable != null)
            {
                LuaEngine.EnsureSameOwner(metatable.OwnerScript, _script);
            }

            try
            {
                _table.MetaTable = metatable == null ? null : metatable.Table;
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Removes a string key from the table.
        /// </summary>
        public bool Remove(string key)
        {
            _script.ThrowIfDisposed();
            try
            {
                return _table.Remove(key);
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Removes a one-based integer key from the table.
        /// </summary>
        public bool Remove(int key)
        {
            _script.ThrowIfDisposed();
            try
            {
                return _table.Remove(key);
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Wraps this table as a Lua value for assignment or calls.
        /// </summary>
        public LuaValue ToValue()
        {
            _script.ThrowIfDisposed();
            try
            {
                return LuaValue.Wrap(_script, LuaValue.NewTable(_table));
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Gets the engine that owns this table.
        /// </summary>
        internal Script OwnerScript => _script;

        internal Table Table
        {
            get
            {
                _script.ThrowIfDisposed();
                return _table;
            }
        }
    }
}
