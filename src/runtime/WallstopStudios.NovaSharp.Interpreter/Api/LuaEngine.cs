namespace NovaSharp
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using System.Threading.Tasks;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib.IO;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Interop;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Interpreter.Sandboxing;

    /// <summary>
    /// Small public facade over the current NovaSharp VM.
    /// </summary>
    public sealed class LuaEngine : IDisposable
    {
        private readonly Script _script;
        private readonly LuaTable _globals;
        private static int ObjectTypeCount;

        private Dictionary<(object Type, int Id), LuaValue> _objectTypeTables;
        private LuaValue[][] _objectTypeMethods;

        private LuaEngine(LuaEngineOptions options)
        {
            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            if (options.EnableScriptCaching && options.ScriptCacheMaxEntries < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(options),
                    options.ScriptCacheMaxEntries,
                    "LuaEngineOptions.ScriptCacheMaxEntries cannot be negative when script caching is enabled."
                );
            }

            if (options.StandardInput != null && !options.StandardInput.CanRead)
            {
                throw new ArgumentException(
                    "LuaEngineOptions.StandardInput must be readable.",
                    nameof(options)
                );
            }

            if (options.StandardOutput != null && !options.StandardOutput.CanWrite)
            {
                throw new ArgumentException(
                    "LuaEngineOptions.StandardOutput must be writable.",
                    nameof(options)
                );
            }

            if (options.StandardError != null && !options.StandardError.CanWrite)
            {
                throw new ArgumentException(
                    "LuaEngineOptions.StandardError must be writable.",
                    nameof(options)
                );
            }

            ScriptOptions scriptOptions = CreateScriptOptions(options, this);
            _script = new Script(ToCoreModules(options.Modules), scriptOptions);
            _script.FacadeEngine = this;
            _globals = new LuaTable(_script, _script.Globals);

            _script.UseStandardStreamDebugInput();

            if (options.Print == null && options.StandardOutput != null)
            {
                // Reference Lua's print writes to stdout. Share io.stdout's handle so print and
                // io.write stay ordered; without the io module, a dedicated unbuffered handle.
                // Lua 5.2+ lua_writeline flushes stdout after each line; 5.1's print does not.
                StreamFileUserDataBase stdout = IoModule.GetStandardOutputFile(_script)
                    ?? StandardIoFileUserDataBase.CreateOutputStream(options.StandardOutput);
                Script script = _script;
                _script.Options.DebugPrint = line =>
                    stdout.WritePrintLine(
                        line,
                        LuaVersionDefaults.Resolve(script.CompatibilityVersion)
                            != LuaCompatibilityVersion.Lua51
                    );
            }
        }

        /// <summary>
        /// Creates an engine with default options.
        /// </summary>
        public static LuaEngine Create()
        {
            return Create(LuaEngineOptions.Default);
        }

        /// <summary>
        /// Creates an engine with the provided options.
        /// </summary>
        public static LuaEngine Create(LuaEngineOptions options)
        {
            return new LuaEngine(options);
        }

        /// <summary>
        /// Gets the global table.
        /// </summary>
        public LuaTable Globals
        {
            get
            {
                ThrowIfDisposed();
                return _globals;
            }
        }

        /// <summary>
        /// Runs a Lua chunk and returns its first result.
        /// </summary>
        public LuaValue Run(string code, string chunkName = null)
        {
            ThrowIfDisposed();
            try
            {
                return WrapResult(_script.DoString(code, null, chunkName));
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Asynchronous placeholder for the future coroutine/host-await bridge.
        /// </summary>
        public ValueTask<LuaValue> RunAsync(
            string code,
            string chunkName = null,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            return new ValueTask<LuaValue>(Run(code, chunkName));
        }

        /// <summary>
        /// Compiles a Lua chunk for repeated execution.
        /// </summary>
        public LuaChunk Compile(string code, string chunkName = null)
        {
            ThrowIfDisposed();
            try
            {
                return new LuaChunk(_script, _script.CompileString(code, null, chunkName));
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Loads a precompiled chunk previously produced by <see cref="LuaChunk.Dump(Stream)"/>.
        /// </summary>
        /// <param name="chunk">Serialized NovaSharp chunk bytes.</param>
        /// <param name="chunkName">Optional debugger-facing chunk name.</param>
        /// <exception cref="LuaSyntaxException">
        /// Thrown when the bytes are not a valid chunk for this engine's Lua version.
        /// </exception>
        /// <exception cref="LuaSandboxException">
        /// Thrown when sandbox options deny loading binary chunks.
        /// </exception>
        public LuaChunk Load(ReadOnlySpan<byte> chunk, string chunkName = null)
        {
            ThrowIfDisposed();
            try
            {
                _script.CheckBinaryChunkAccess();
                using MemoryStream stream = new(chunk.ToArray(), writable: false);
                return new LuaChunk(_script, _script.CompileBinaryStream(stream, chunkName));
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Calls a Lua function with no arguments.
        /// </summary>
        public LuaValue Call(LuaFunction function)
        {
            ThrowIfDisposed();
            if (function == null)
            {
                throw new ArgumentNullException(nameof(function));
            }

            try
            {
                return WrapResult(_script.CallValuesValidated(function.ToDynValue(_script)));
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Calls a Lua function with one argument.
        /// </summary>
        public LuaValue Call(LuaFunction function, LuaValue arg0)
        {
            ThrowIfDisposed();
            if (function == null)
            {
                throw new ArgumentNullException(nameof(function));
            }

            try
            {
                LuaValue functionValue = function.ToDynValue(_script);
                arg0.ValidateAfterOwnerChecked(_script);
                return WrapResult(_script.CallValuesValidated(in functionValue, in arg0));
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Calls a Lua function with two arguments.
        /// </summary>
        public LuaValue Call(LuaFunction function, LuaValue arg0, LuaValue arg1)
        {
            ThrowIfDisposed();
            if (function == null)
            {
                throw new ArgumentNullException(nameof(function));
            }

            try
            {
                LuaValue functionValue = function.ToDynValue(_script);
                arg0.ValidateAfterOwnerChecked(_script);
                arg1.ValidateAfterOwnerChecked(_script);
                return WrapResult(_script.CallValuesValidated(in functionValue, in arg0, in arg1));
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Calls a Lua function with three arguments.
        /// </summary>
        public LuaValue Call(LuaFunction function, LuaValue arg0, LuaValue arg1, LuaValue arg2)
        {
            ThrowIfDisposed();
            if (function == null)
            {
                throw new ArgumentNullException(nameof(function));
            }

            try
            {
                LuaValue functionValue = function.ToDynValue(_script);
                arg0.ValidateAfterOwnerChecked(_script);
                arg1.ValidateAfterOwnerChecked(_script);
                arg2.ValidateAfterOwnerChecked(_script);
                return WrapResult(
                    _script.CallValuesValidated(in functionValue, in arg0, in arg1, in arg2)
                );
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Calls a Lua function with caller-owned contiguous arguments.
        /// </summary>
        public LuaValue Call(LuaFunction function, ReadOnlySpan<LuaValue> args)
        {
            ThrowIfDisposed();
            if (function == null)
            {
                throw new ArgumentNullException(nameof(function));
            }

            try
            {
                LuaValue functionValue = function.ToDynValue(_script);
                switch (args.Length)
                {
                    case 0:
                        return WrapResult(_script.CallValuesValidated(functionValue));
                    case 1:
                        return WrapResult(
                            _script.CallValuesValidated(
                                functionValue,
                                args[0].ToDynValueAfterOwnerChecked(_script)
                            )
                        );
                    case 2:
                        return WrapResult(
                            _script.CallValuesValidated(
                                functionValue,
                                args[0].ToDynValueAfterOwnerChecked(_script),
                                args[1].ToDynValueAfterOwnerChecked(_script)
                            )
                        );
                    case 3:
                        return WrapResult(
                            _script.CallValuesValidated(
                                functionValue,
                                args[0].ToDynValueAfterOwnerChecked(_script),
                                args[1].ToDynValueAfterOwnerChecked(_script),
                                args[2].ToDynValueAfterOwnerChecked(_script)
                            )
                        );
                }

                for (int i = 0; i < args.Length; i++)
                {
                    args[i].ToDynValueAfterOwnerChecked(_script);
                }

                return WrapResult(_script.CallValuesValidated(functionValue, args));
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Creates an empty Lua table with storage reserved for the expected entries.
        /// </summary>
        /// <param name="arrayCapacity">Expected sequence entries (keys 1 to n).</param>
        /// <param name="hashCapacity">Expected other entries.</param>
        /// <remarks>
        /// Filling the table within these capacities does not resize it. Each reservation is
        /// capped at 65,536 entries; the table grows past it as needed.
        /// </remarks>
        public LuaTable CreateTable(int arrayCapacity = 0, int hashCapacity = 0)
        {
            ThrowIfDisposed();
            if (arrayCapacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(arrayCapacity));
            }

            if (hashCapacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(hashCapacity));
            }

            return new LuaTable(_script, new Table(_script, arrayCapacity, hashCapacity));
        }

        /// <summary>
        /// Creates a Lua-callable function from a host callback.
        /// </summary>
        public LuaValue CreateCallback(LuaCallback callback, string name = null)
        {
            ThrowIfDisposed();
            if (callback == null)
            {
                throw new ArgumentNullException(nameof(callback));
            }

            CallbackFunction function = CallbackFunction.FromArgumentView(
                _script,
                (in CallbackArgumentsView args) => InvokeCallback(callback, args),
                name
            );
            return Wrap(LuaValue.FromCallback(function));
        }

        /// <summary>
        /// Creates the Lua value for a bound CLR object, such as a <c>[LuaObject]</c> type.
        /// </summary>
        /// <remarks>
        /// Store the result where Lua can reach it: a global, a table field, a callback result, or
        /// a <see cref="Call(LuaFunction, LuaValue)"/> argument. The value is Lua userdata whose
        /// members and metamethods come from the type's <see cref="LuaObjectType{T}"/>. Values for
        /// the same reference-type instance are equal in Lua. Value types are bound as a copy, so
        /// each call creates a distinct value.
        /// </remarks>
        /// <typeparam name="T">The bound type; value types are not boxed.</typeparam>
        /// <param name="instance">The object to expose.</param>
        /// <returns>A value owned by this engine.</returns>
        public LuaValue CreateObject<T>(T instance)
            where T : ILuaObject
        {
            ThrowIfDisposed();
            if (instance == null)
            {
                throw new ArgumentNullException(nameof(instance));
            }

            return Wrap(instance.CreateLuaValue(this));
        }

        /// <summary>
        /// Creates a coroutine from a Lua function.
        /// </summary>
        public LuaCoroutine CreateCoroutine(LuaFunction function)
        {
            ThrowIfDisposed();
            if (function == null)
            {
                throw new ArgumentNullException(nameof(function));
            }

            try
            {
                LuaValue value = _script.CreateCoroutineValue(function.ToDynValue(_script));
                return new LuaCoroutine(_script, value);
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Explicitly trims process-wide NovaSharp-owned shared pools, this engine's reclaimable
        /// cache metadata, and processor-local spare call-frame caches.
        /// </summary>
        public void TrimMemory(LuaMemoryTrimLevel level)
        {
            ThrowIfDisposed();
            _script.TrimMemory(ToPoolTrimLevel(level));
        }

        /// <summary>
        /// Gets approximate retained-memory statistics for this engine plus process-wide NovaSharp shared pools.
        /// </summary>
        /// <remarks>
        /// Statistics include this engine's script-lifetime metadata and VM stacks together with
        /// static shared pools used by all engines in the current process. Arrays delegated to
        /// <see cref="System.Buffers.ArrayPool{T}.Shared"/> are intentionally opaque and are not
        /// counted as retained NovaSharp-owned pool entries.
        /// </remarks>
        public LuaMemoryStatistics GetMemoryStatistics()
        {
            ThrowIfDisposed();
            return _script.GetMemoryStatistics();
        }

        /// <summary>
        /// Closes files a script opened, flushes Lua's standard output, standard error, and
        /// default output files, then invalidates handles created by the engine. Host streams
        /// are not disposed.
        /// </summary>
        /// <remarks>
        /// Closing script-opened files flushes their buffered output and releases their handles,
        /// as reference Lua closes open files when it closes its state. A host stream that fails
        /// or was already disposed does not stop the other handles, and its failure is ignored,
        /// as the C runtime ignores close and flush failures when reference Lua exits. A script
        /// that must observe them calls <c>file:close()</c>, <c>io.flush()</c>, or
        /// <c>file:flush()</c> first. A second call does nothing.
        /// </remarks>
        public void Dispose()
        {
            if (_script.InvalidateFacadeLifetime())
            {
                _script.CloseOpenFiles();
                IoModule.FlushOutputFiles(_script);
            }
        }

        /// <summary>
        /// Wraps a VM value as an engine-owned facade value.
        /// </summary>
        internal LuaValue Wrap(in LuaValue value)
        {
            ThrowIfDisposed();
            return LuaValue.Wrap(_script, in value);
        }

        /// <summary>
        /// Wraps the first scalar VM result as an engine-owned facade value.
        /// </summary>
        internal LuaValue WrapResult(in LuaValue value)
        {
            ThrowIfDisposed();
            return LuaValue.WrapResult(_script, in value);
        }

        /// <summary>
        /// Creates a userdata value owned by this engine.
        /// </summary>
        internal LuaValue CreateUserData(object storage, IUserDataDescriptor descriptor)
        {
            ThrowIfDisposed();
            return UserData.Create(_script, storage, descriptor);
        }

        /// <summary>
        /// Gets a table that a <see cref="LuaObjectType{T}"/> created on this engine.
        /// </summary>
        internal bool TryGetObjectTypeTable(object type, int id, out LuaValue table)
        {
            if (_objectTypeTables != null && _objectTypeTables.TryGetValue((type, id), out table))
            {
                return true;
            }

            table = LuaValue.Nil;
            return false;
        }

        /// <summary>
        /// Records a table that a <see cref="LuaObjectType{T}"/> created on this engine.
        /// </summary>
        internal void AddObjectTypeTable(object type, int id, LuaValue table)
        {
            _objectTypeTables ??= new Dictionary<(object Type, int Id), LuaValue>();
            _objectTypeTables[(type, id)] = table;
        }

        /// <summary>
        /// Reserves the index that keys a <see cref="LuaObjectType{T}"/>'s methods in every engine.
        /// </summary>
        internal static int NextObjectTypeIndex()
        {
            return Interlocked.Increment(ref ObjectTypeCount) - 1;
        }

        /// <summary>
        /// Gets a method value that a <see cref="LuaObjectType{T}"/> created on this engine.
        /// </summary>
        internal bool TryGetObjectTypeMethod(int typeIndex, int id, out LuaValue method)
        {
            LuaValue[][] types = _objectTypeMethods;
            if (types != null && (uint)typeIndex < (uint)types.Length)
            {
                LuaValue[] methods = types[typeIndex];
                if (methods != null && (uint)id < (uint)methods.Length)
                {
                    method = methods[id];
                    return !method.IsNil;
                }
            }

            method = LuaValue.Nil;
            return false;
        }

        /// <summary>
        /// Creates an engine-owned function value for a <see cref="LuaObjectType{T}"/> member.
        /// </summary>
        internal LuaValue CreateObjectTypeMethod(ScriptFunctionCallbackView callback, string name)
        {
            ThrowIfDisposed();
            return Wrap(
                LuaValue.FromCallback(CallbackFunction.FromArgumentView(_script, callback, name))
            );
        }

        /// <summary>
        /// Records a method value that a <see cref="LuaObjectType{T}"/> created on this engine.
        /// </summary>
        internal void AddObjectTypeMethod(int typeIndex, int id, LuaValue method)
        {
            if (_objectTypeMethods == null || typeIndex >= _objectTypeMethods.Length)
            {
                Array.Resize(ref _objectTypeMethods, Math.Max(typeIndex + 1, 8));
            }

            LuaValue[] methods = _objectTypeMethods[typeIndex];
            if (methods == null || id >= methods.Length)
            {
                Array.Resize(ref methods, Math.Max(id + 1, 4));
                _objectTypeMethods[typeIndex] = methods;
            }

            methods[id] = method;
        }

        /// <summary>
        /// Gets whether a host callback's exception becomes a Lua error through
        /// <see cref="TranslateCallbackException"/>; any other exception propagates unchanged.
        /// </summary>
        internal static bool IsTranslatedCallbackException(Exception exception)
        {
            return exception is LuaException
                || exception is ArgumentException
                || exception is InvalidOperationException
                || exception is ArithmeticException
                || exception is FormatException
                || exception is NotSupportedException;
        }

        /// <summary>
        /// Converts an exception that escaped a host callback into the Lua error it raises.
        /// </summary>
        internal ScriptRuntimeException TranslateCallbackException(Exception exception)
        {
            return exception is LuaException luaException
                ? CreateCallbackError(luaException)
                : new ScriptRuntimeException(exception);
        }

        private LuaValue InvokeCallback(LuaCallback callback, in CallbackArgumentsView args)
        {
            try
            {
                if (args.TryGetSpan(out ReadOnlySpan<LuaValue> span))
                {
                    return ValidateCallbackResult(callback(new LuaContext(this), span));
                }

                return InvokeCallbackNonSpan(callback, in args);
            }
            catch (Exception exception) when (IsTranslatedCallbackException(exception))
            {
                throw TranslateCallbackException(exception);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private LuaValue ValidateCallbackResult(LuaValue result)
        {
            // Scalars cannot carry an owning script; validate disposal without the interface
            // ownership probe and ownership scan used for tables, functions, tuples, and userdata.
            if (result.Type <= DataType.String)
            {
                _script.ThrowIfDisposed();
                return result;
            }

            return result.ToDynValue(_script);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue InvokeCallbackNonSpan(LuaCallback callback, in CallbackArgumentsView args)
        {
            int count = args.Count;
            if (count == 0)
            {
                return ValidateCallbackResult(
                    callback(new LuaContext(this), ReadOnlySpan<LuaValue>.Empty)
                );
            }

            using PooledResource<LuaValue[]> pooled = SystemArrayPool<LuaValue>.Get(
                count,
                out LuaValue[] values
            );
            for (int i = 0; i < count; i++)
            {
                values[i] = args[i];
            }

            return ValidateCallbackResult(
                callback(new LuaContext(this), new ReadOnlySpan<LuaValue>(values, 0, count))
            );
        }

        /// <summary>
        /// Converts a facade exception that escaped a host callback into the Lua error it raises.
        /// </summary>
        /// <remarks>
        /// When a nested call on this engine failed, the new error carries that call's Lua error
        /// value, so it keeps unwinding unchanged, as it would through a Lua function. A nested
        /// sandbox violation that this engine translated stays a sandbox violation with the same
        /// details, so it behaves as if it had happened in this call; a violation translated by
        /// another engine crosses only as a message, even if it started here. Error values follow
        /// the facade's ownership rule for every value: one this engine owns, or one nothing owns
        /// (strings, numbers, booleans, nil), propagates unchanged, while another engine's tables,
        /// functions, userdata, and coroutines cross only as the message. Errors the host created
        /// itself carry the host's message. Messages never include the host-facing compatibility
        /// suffix.
        /// </remarks>
        private ScriptRuntimeException CreateCallbackError(LuaException exception)
        {
            InterpreterException inner = exception.TranslatedFrom;
            string message = exception.Message;
            if (inner != null)
            {
                message = string.IsNullOrEmpty(inner.LuaDecoratedMessage)
                    ? inner.Message
                    : inner.LuaDecoratedMessage;
            }

            if (
                inner is SandboxViolationException violation
                && ReferenceEquals(exception.TranslatedBy, _script)
            )
            {
                return new SandboxViolationException(message, violation.Details, exception)
                {
                    DoNotDecorateMessage = true,
                };
            }

            if (inner is ScriptRuntimeException nested)
            {
                LuaValue errorValue = nested.HasErrorValue
                    ? nested.ErrorValue
                    : LuaValue.NewString(message);
                Script owner = errorValue.GetOwnerScript();
                if (owner == null || ReferenceEquals(owner, _script))
                {
                    ScriptRuntimeException propagated = new ScriptRuntimeException(
                        message,
                        exception
                    )
                    {
                        DoNotDecorateMessage = true,
                    };
                    propagated.SetErrorValue(errorValue);
                    return propagated;
                }
            }

            return new ScriptRuntimeException(message, exception);
        }

        /// <summary>
        /// Throws when this engine has been disposed.
        /// </summary>
        internal void ThrowIfDisposed()
        {
            _script.ThrowIfDisposed();
        }

        /// <summary>
        /// Gets the VM script backing this facade.
        /// </summary>
        internal Script Script => _script;

        /// <summary>
        /// Ensures an engine-owned handle is being used with the engine that created it.
        /// </summary>
        internal static void EnsureSameOwner(Script ownerScript, Script expectedOwnerScript)
        {
            if (!ReferenceEquals(ownerScript, expectedOwnerScript))
            {
                throw new InvalidOperationException(
                    "Lua handle belongs to a different LuaEngine instance."
                );
            }
        }

        private static ScriptOptions CreateScriptOptions(LuaEngineOptions options, LuaEngine owner)
        {
            ScriptOptions scriptOptions = new ScriptOptions(Script.DefaultOptions)
            {
                CompatibilityVersion = ToCompatibilityVersion(options.Version),
                Sandbox =
                    options.Sandbox == null
                        ? SandboxOptions.Unrestricted
                        : options.Sandbox.ToSandboxOptions(),
                EnableScriptCaching = options.EnableScriptCaching,
                ScriptCacheMaxEntries = options.ScriptCacheMaxEntries,
            };

            if (options.Loader != null)
            {
                scriptOptions.ScriptLoader = new LuaScriptLoaderAdapter(owner, options.Loader);
            }

            if (options.Time != null)
            {
                scriptOptions.TimeProvider = new LuaTimeProviderAdapter(options.Time);
            }

            if (options.Random != null)
            {
                scriptOptions.RandomProvider = new LuaRandomProviderAdapter(options.Random);
            }

            if (options.Print != null)
            {
                scriptOptions.DebugPrint = options.Print;
            }

            scriptOptions.Stdin = options.StandardInput;
            scriptOptions.Stdout = options.StandardOutput;
            scriptOptions.Stderr = options.StandardError;

            return scriptOptions;
        }

        private static LuaCompatibilityVersion ToCompatibilityVersion(LuaVersion version)
        {
            switch (version)
            {
                case LuaVersion.Latest:
                    return LuaCompatibilityVersion.Latest;
                case LuaVersion.Lua55:
                    return LuaCompatibilityVersion.Lua55;
                case LuaVersion.Lua54:
                    return LuaCompatibilityVersion.Lua54;
                case LuaVersion.Lua53:
                    return LuaCompatibilityVersion.Lua53;
                case LuaVersion.Lua52:
                    return LuaCompatibilityVersion.Lua52;
                case LuaVersion.Lua51:
                    return LuaCompatibilityVersion.Lua51;
                default:
                    throw new ArgumentOutOfRangeException(nameof(version));
            }
        }

        private static PoolTrimLevel ToPoolTrimLevel(LuaMemoryTrimLevel level)
        {
            switch (level)
            {
                case LuaMemoryTrimLevel.Idle:
                    return PoolTrimLevel.Idle;
                case LuaMemoryTrimLevel.MemoryPressure:
                    return PoolTrimLevel.MemoryPressure;
                case LuaMemoryTrimLevel.Critical:
                    return PoolTrimLevel.Critical;
                default:
                    throw new ArgumentOutOfRangeException(nameof(level));
            }
        }

        private static CoreModules ToCoreModules(LuaCoreModules modules)
        {
            return (CoreModules)modules;
        }
    }
}
