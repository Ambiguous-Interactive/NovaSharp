namespace WallstopStudios.NovaSharp.Interpreter.DataTypes
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.Execution;

    /// <summary>
    /// Stack-only view of arguments received by an opt-in <see cref="CallbackFunction"/>.
    /// </summary>
    internal readonly ref struct CallbackArgumentsView
    {
        private const byte SourceSpan = 0;
        private const byte SourceList = 1;
        private const byte SourceCallbackArguments = 2;

        private readonly ReadOnlySpan<LuaValue> _span;
        private readonly object _backing;
        private readonly int _offset;
        private readonly int _storedCount;
        private readonly int _count;
        private readonly byte _source;
        private readonly bool _lastIsTuple;
        private readonly bool _isMethodCall;
        private readonly byte _numberGrammarVersion;

        /// <summary>
        /// Gets the Lua numeral grammar version used to coerce string arguments to numbers.
        /// </summary>
        internal LuaCompatibilityVersion NumberGrammarVersion =>
            _numberGrammarVersion == 0
                ? LuaVersionDefaults.CurrentDefault
                : (LuaCompatibilityVersion)_numberGrammarVersion;

        internal CallbackArgumentsView(
            bool isMethodCall,
            LuaCompatibilityVersion numberGrammarVersion = LuaVersionDefaults.CurrentDefault
        )
        {
            _span = default;
            _backing = null;
            _offset = 0;
            _storedCount = 0;
            _count = 0;
            _source = SourceSpan;
            _lastIsTuple = false;
            _isMethodCall = isMethodCall;
            _numberGrammarVersion = (byte)LuaVersionDefaults.Resolve(numberGrammarVersion);
        }

        /// <summary>
        /// Initializes a new argument view from contiguous backing storage.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public CallbackArgumentsView(
            ReadOnlySpan<LuaValue> args,
            bool isMethodCall,
            LuaCompatibilityVersion numberGrammarVersion = LuaVersionDefaults.CurrentDefault
        )
        {
            _span = args;
            _backing = null;
            _offset = 0;
            _storedCount = args.Length;
            _source = SourceSpan;
            _isMethodCall = isMethodCall;
            _numberGrammarVersion = (byte)LuaVersionDefaults.Resolve(numberGrammarVersion);

            if (args.Length <= 0)
            {
                _count = 0;
                _lastIsTuple = false;
            }
            else
            {
                ref readonly LuaValue last = ref args[args.Length - 1];
                if (last.Type is not (DataType.Tuple or DataType.Void))
                {
                    _count = args.Length;
                    _lastIsTuple = false;
                }
                else
                {
                    _count = ComputeExpandedCount(in last, args.Length, out _lastIsTuple);
                }
            }
        }

        /// <summary>
        /// Initializes a new argument view from list backing storage.
        /// </summary>
        public CallbackArgumentsView(
            IList<LuaValue> args,
            bool isMethodCall,
            LuaCompatibilityVersion numberGrammarVersion = LuaVersionDefaults.CurrentDefault
        )
            : this(
                args,
                0,
                GetCountOrThrow(args),
                isMethodCall,
                skipValidation: false,
                numberGrammarVersion: numberGrammarVersion
            ) { }

        /// <summary>
        /// Initializes a new argument view from a subrange of list backing storage.
        /// </summary>
        internal CallbackArgumentsView(
            IList<LuaValue> args,
            int offset,
            int count,
            bool isMethodCall,
            LuaCompatibilityVersion numberGrammarVersion = LuaVersionDefaults.CurrentDefault
        )
            : this(
                args,
                offset,
                count,
                isMethodCall,
                skipValidation: false,
                numberGrammarVersion: numberGrammarVersion
            ) { }

        /// <summary>
        /// Initializes a new argument view from list backing storage, optionally skipping the
        /// caller's own range validation.
        /// </summary>
        internal CallbackArgumentsView(
            IList<LuaValue> args,
            int offset,
            int count,
            bool isMethodCall,
            bool skipValidation,
            LuaCompatibilityVersion numberGrammarVersion = LuaVersionDefaults.CurrentDefault
        )
        {
            _numberGrammarVersion = (byte)LuaVersionDefaults.Resolve(numberGrammarVersion);
            if (!skipValidation)
            {
                if (args == null)
                {
                    throw new ArgumentNullException(nameof(args));
                }

                int argumentCount = args.Count;
                if (offset < 0 || offset > argumentCount)
                {
                    throw new ArgumentOutOfRangeException(nameof(offset));
                }

                if (count < 0 || count > argumentCount - offset)
                {
                    throw new ArgumentOutOfRangeException(nameof(count));
                }
            }

            ReadOnlySpan<LuaValue> span = default;
            bool hasSpan = false;
            if (args is LuaValue[] array)
            {
                span = new ReadOnlySpan<LuaValue>(array, offset, count);
                hasSpan = true;
            }
            else if (args is FastStack<LuaValue> stack && stack.TryGetSpan(offset, count, out span))
            {
                hasSpan = true;
            }
            else if (args is Slice<LuaValue> slice && slice.TryGetSpan(offset, count, out span))
            {
                hasSpan = true;
            }

            _span = span;
            _backing = hasSpan ? null : args;
            _offset = hasSpan ? 0 : offset;
            _storedCount = hasSpan ? count : offset + count;
            _source = hasSpan ? SourceSpan : SourceList;
            _isMethodCall = isMethodCall;

            int visibleStoredCount = _storedCount - _offset;
            if (visibleStoredCount <= 0)
            {
                _count = 0;
                _lastIsTuple = false;
            }
            else
            {
                LuaValue last = hasSpan
                    ? _span[count - 1]
                    : ((IList<LuaValue>)_backing)[offset + count - 1];
                _count = ComputeExpandedCount(in last, visibleStoredCount, out _lastIsTuple);
            }
        }

        private static int GetCountOrThrow(IList<LuaValue> args)
        {
            if (args == null)
            {
                throw new ArgumentNullException(nameof(args));
            }

            return args.Count;
        }

        /// <summary>
        /// Initializes a new argument view from a legacy callback argument container.
        /// </summary>
        public CallbackArgumentsView(CallbackArguments args)
        {
            if (args == null)
            {
                throw new ArgumentNullException(nameof(args));
            }

            _span = default;
            _backing = args;
            _offset = 0;
            _storedCount = args.Count;
            _count = args.Count;
            _source = SourceCallbackArguments;
            _lastIsTuple = false;
            _isMethodCall = args.IsMethodCall;
            _numberGrammarVersion = (byte)LuaVersionDefaults.Resolve(args.NumberGrammarVersion);
        }

        private CallbackArgumentsView(
            ReadOnlySpan<LuaValue> span,
            IList<LuaValue> list,
            byte source,
            int offset,
            int storedCount,
            bool isMethodCall,
            LuaCompatibilityVersion numberGrammarVersion
        )
        {
            _span = span;
            _backing = source == SourceSpan ? null : list;
            _offset = offset;
            _storedCount = storedCount;
            _source = source;
            _isMethodCall = isMethodCall;
            _numberGrammarVersion = (byte)LuaVersionDefaults.Resolve(numberGrammarVersion);

            int visibleStoredCount = storedCount - offset;
            if (visibleStoredCount <= 0)
            {
                _count = 0;
                _lastIsTuple = false;
            }
            else
            {
                LuaValue last =
                    source == SourceSpan
                        ? _span[storedCount - 1]
                        : ((IList<LuaValue>)_backing)[storedCount - 1];
                _count = ComputeExpandedCount(in last, visibleStoredCount, out _lastIsTuple);
            }
        }

        /// <summary>
        /// Computes the expanded argument count for the last stored value, applying Lua
        /// multi-return adjustment rules.
        /// </summary>
        /// <remarks>
        /// A trailing tuple expands to its elements, except that a trailing void inside it is
        /// the zero-returns sentinel appended by multi-return expansion and contributes no
        /// argument. This matches the legacy dispatch contract, which flattens a trailing tuple
        /// before the same void discount is applied at top level.
        /// </remarks>
        private static int ComputeExpandedCount(
            in LuaValue last,
            int visibleStoredCount,
            out bool lastIsTuple
        )
        {
            lastIsTuple = false;

            if (last.Type == DataType.Tuple)
            {
                int tupleLength = last.Tuple.Length;
                if (tupleLength > 0 && last.Tuple[tupleLength - 1].Type == DataType.Void)
                {
                    tupleLength--;
                    if (tupleLength == 0)
                    {
                        return visibleStoredCount - 1;
                    }
                }

                lastIsTuple = true;
                return tupleLength - 1 + visibleStoredCount;
            }

            if (last.Type == DataType.Void)
            {
                return visibleStoredCount - 1;
            }

            return visibleStoredCount;
        }

        /// <summary>
        /// Gets the count of arguments visible to the callback.
        /// </summary>
        public int Count
        {
            get { return _count; }
        }

        /// <summary>
        /// Gets a value indicating whether this callback was invoked as a method call.
        /// </summary>
        public bool IsMethodCall
        {
            get { return _isMethodCall; }
        }

        /// <summary>
        /// Gets the <see cref="LuaValue"/> at the specified index, or <see cref="LuaValue.Void"/> if not found.
        /// </summary>
        public LuaValue this[int index]
        {
            get
            {
                return TryRawGet(index, translateVoids: true, out LuaValue value)
                    ? value
                    : LuaValue.Void;
            }
        }

        /// <summary>
        /// Gets the <see cref="LuaValue"/> at the specified index, or <c>null</c>.
        /// </summary>
        /// <remarks>
        /// Retained for compatibility. Use <see cref="TryRawGet(int, bool, out LuaValue)"/> when
        /// argument presence must be distinguished from an explicit nil or void value.
        /// </remarks>
        public LuaValue? RawGet(int index, bool translateVoids)
        {
            return TryRawGet(index, translateVoids, out LuaValue value) ? value : (LuaValue?)null;
        }

        /// <summary>
        /// Tries to get the <see cref="LuaValue"/> at the specified index.
        /// </summary>
        /// <param name="index">The index.</param>
        /// <param name="translateVoids">if set to <c>true</c> all voids are translated to nils.</param>
        /// <param name="value">
        /// When successful, receives the argument; otherwise, receives <see cref="LuaValue.Void"/>.
        /// </param>
        /// <returns><c>true</c> when the argument is present; otherwise, <c>false</c>.</returns>
        public bool TryRawGet(int index, bool translateVoids, out LuaValue value)
        {
            if (index < 0 || index >= _count)
            {
                value = LuaValue.Void;
                return false;
            }

            if (_source == SourceCallbackArguments)
            {
                return ((CallbackArguments)_backing).TryRawGet(index, translateVoids, out value);
            }

            int visibleStoredCount = _storedCount - _offset;
            if (!_lastIsTuple || index < visibleStoredCount - 1)
            {
                value = GetStoredArgument(_offset + index);
            }
            else
            {
                value = GetStoredArgument(_storedCount - 1).Tuple[index - (visibleStoredCount - 1)];
            }

            if (value.Type == DataType.Tuple)
            {
                value = value.Tuple.Length > 0 ? value.Tuple[0] : LuaValue.Nil;
            }

            if (translateVoids && value.Type == DataType.Void)
            {
                value = LuaValue.Nil;
            }

            return true;
        }

        /// <summary>
        /// Gets the specified argument as the requested Lua type, raising a Lua argument error when
        /// conversion is not possible.
        /// </summary>
        /// <param name="argNum">The zero-based argument index.</param>
        /// <param name="funcName">The Lua function name used in errors.</param>
        /// <param name="type">The requested Lua type.</param>
        /// <param name="allowNil">Whether nil and missing values are accepted.</param>
        /// <returns>The validated or converted argument.</returns>
        public LuaValue AsType(int argNum, string funcName, DataType type, bool allowNil = false)
        {
            return this[argNum]
                .CheckType(
                    funcName,
                    type,
                    argNum,
                    allowNil
                        ? TypeValidationOptions.AllowNil | TypeValidationOptions.AutoConvert
                        : TypeValidationOptions.AutoConvert,
                    NumberGrammarVersion
                );
        }

        /// <summary>
        /// Gets a numeric argument without copying the value when the argument view is backed by a
        /// contiguous scalar span and already holds a number. Falls back to normal type validation
        /// and numeric coercion for strings, missing values, and other backing stores.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal double GetNumber(int argNum, string funcName)
        {
            if (_source == SourceSpan && !_lastIsTuple && (uint)argNum < (uint)_count)
            {
                int spanIndex = _offset + argNum;
                if ((uint)spanIndex < (uint)_span.Length)
                {
                    ref readonly LuaValue value = ref _span[spanIndex];
                    if (value.Type == DataType.Number)
                    {
                        return value.Number;
                    }
                }
            }

            return AsType(argNum, funcName, DataType.Number, false).Number;
        }

        /// <summary>
        /// Gets an optional numeric argument with a default for nil or missing values, preserving
        /// exact validation and coercion semantics on the slow path.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal double GetOptionalNumber(int argNum, string funcName, double defaultValue)
        {
            if (_source == SourceSpan && !_lastIsTuple && (uint)argNum < (uint)_count)
            {
                int spanIndex = _offset + argNum;
                if ((uint)spanIndex < (uint)_span.Length)
                {
                    ref readonly LuaValue value = ref _span[spanIndex];
                    if (value.Type == DataType.Number)
                    {
                        return value.Number;
                    }

                    if (value.IsNil)
                    {
                        return defaultValue;
                    }
                }
            }

            LuaValue resolved = AsType(argNum, funcName, DataType.Number, true);
            return resolved.IsNil ? defaultValue : resolved.Number;
        }

        /// <summary>
        /// Gets the specified argument as the requested type, coercing numbers to strings with
        /// the running script's number format. Reference Lua's <c>luaL_checklstring</c> coercion
        /// is version-sensitive: Lua 5.1/5.2 render <c>42</c> where 5.3+ render <c>42.0</c>, so
        /// string-typed argument validation must pass the execution context.
        /// </summary>
        public LuaValue AsType(
            in ScriptExecutionContext executionContext,
            int argNum,
            string funcName,
            DataType type,
            bool allowNil = false
        )
        {
            return CallbackArguments.CheckTypeWithOwner(
                this[argNum],
                funcName,
                type,
                argNum,
                allowNil
                    ? TypeValidationOptions.AllowNil | TypeValidationOptions.AutoConvert
                    : TypeValidationOptions.AutoConvert,
                executionContext.HasProcessor ? executionContext.Script : null,
                NumberGrammarVersion
            );
        }

        /// <summary>
        /// Converts the arguments to an array.
        /// </summary>
        public LuaValue[] GetArray(int skip = 0)
        {
            if (skip >= _count)
            {
                return Array.Empty<LuaValue>();
            }

            LuaValue[] values = new LuaValue[_count - skip];
            for (int i = skip; i < _count; i++)
            {
                values[i - skip] = this[i];
            }

            return values;
        }

        /// <summary>
        /// Converts the specified argument to a string, calling the __tostring metamethod if needed,
        /// in a NON yield-compatible way.
        /// </summary>
        /// <param name="executionContext">The execution context.</param>
        /// <param name="argNum">The argument number.</param>
        /// <param name="funcName">Name of the function.</param>
        /// <returns></returns>
        /// <exception cref="ScriptRuntimeException">Lua 5.3+ raises <c>'__tostring' must return a string</c>;
        /// Lua 5.1 raises <c>'tostring' must return a string to '{0}'</c>.</exception>
        public string AsStringUsingMeta(
            in ScriptExecutionContext executionContext,
            int argNum,
            string funcName
        )
        {
            if (!executionContext.HasProcessor)
            {
                throw new ArgumentException(
                    "An execution context bound to a running processor is required.",
                    nameof(executionContext)
                );
            }

            return CallbackArguments.AsStringUsingMeta(executionContext, this[argNum], funcName);
        }

        /// <summary>
        /// Returns a view where the first argument is skipped if this was a method call.
        /// </summary>
        public CallbackArgumentsView SkipMethodCall()
        {
            if (!_isMethodCall)
            {
                return this;
            }

            if (_source == SourceCallbackArguments)
            {
                return new CallbackArgumentsView(((CallbackArguments)_backing).SkipMethodCall());
            }

            return new CallbackArgumentsView(
                _span,
                (IList<LuaValue>)_backing,
                _source,
                Math.Min(_offset + 1, _storedCount),
                _storedCount,
                isMethodCall: false,
                numberGrammarVersion: NumberGrammarVersion
            );
        }

        /// <summary>
        /// Tries to get a read-only span of the arguments when the backing storage is contiguous.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetSpan(out ReadOnlySpan<LuaValue> span)
        {
            if (_source == SourceCallbackArguments)
            {
                return ((CallbackArguments)_backing).TryGetSpan(out span);
            }

            if (_lastIsTuple || _source != SourceSpan)
            {
                span = default;
                return false;
            }

            if (_count == 0)
            {
                span = ReadOnlySpan<LuaValue>.Empty;
                return true;
            }

            if (_storedCount == 1 && _count == 1)
            {
                span = _span.Slice(_offset, 1);
                return true;
            }

            span = _span.Slice(_offset, _count);
            if (ContainsArgumentNeedingNormalization(span))
            {
                span = default;
                return false;
            }

            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool ContainsArgumentNeedingNormalization(ReadOnlySpan<LuaValue> span)
        {
            for (int i = 0; i < span.Length; i++)
            {
                LuaValue value = span[i];
                if (value.Type == DataType.Tuple || value.Type == DataType.Void)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Copies arguments to a destination span.
        /// </summary>
        public int CopyTo(Span<LuaValue> destination)
        {
            int toCopy = Math.Min(_count, destination.Length);
            for (int i = 0; i < toCopy; i++)
            {
                destination[i] = this[i];
            }

            return toCopy;
        }

        /// <summary>
        /// Copies arguments to a destination span, starting from the specified index.
        /// </summary>
        public int CopyTo(Span<LuaValue> destination, int skip)
        {
            if (skip >= _count)
            {
                return 0;
            }

            int toCopy = Math.Min(_count - skip, destination.Length);
            for (int i = 0; i < toCopy; i++)
            {
                destination[i] = this[i + skip];
            }

            return toCopy;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private LuaValue GetStoredArgument(int index)
        {
            if (_source == SourceSpan)
            {
                return _span[index];
            }

            if (_source == SourceList)
            {
                return ((IList<LuaValue>)_backing)[index];
            }

            throw new InvalidOperationException("Unsupported callback argument source.");
        }
    }
}
