namespace WallstopStudios.NovaSharp.Interpreter.DataTypes
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Options;

    /// <summary>
    /// This class wraps a CLR function
    /// </summary>
    internal sealed class CallbackFunction : RefIdObject, IScriptPrivateResource
    {
        private readonly ScriptFunctionCallbackView _argumentViewCallback;
        private readonly ScriptFunctionCallbackViewNoContext _argumentViewNoContextCallback;
        private readonly FastBuiltinKind _fastBuiltin;
        private SharedState _sharedState;
        private Func<ScriptExecutionContext, CallbackArguments, LuaValue> _clrCallback;
        private ConditionalWeakTable<Script, CallbackFunction> _scriptBindings;

        internal sealed class SharedState
        {
            public object AdditionalData { get; set; }
        }

        /// <summary>
        /// Gets the name of the function
        /// </summary>
        public string Name { get; private set; }

        /// <summary>
        /// Gets the script owning this callback, or <c>null</c> when the callback is intentionally
        /// shared between scripts.
        /// </summary>
        public Script OwnerScript { get; }

        /// <summary>
        /// Gets the CLR callback, creating an adapter on first access for argument-view callbacks.
        /// </summary>
        public Func<ScriptExecutionContext, CallbackArguments, LuaValue> ClrCallback =>
            Volatile.Read(ref _clrCallback) ?? CreateClrCallbackAdapter();

        /// <summary>
        /// Initializes a new instance of the <see cref="CallbackFunction" /> class.
        /// </summary>
        /// <param name="callBack">The callback function to be called.</param>
        /// <param name="name">The callback name, used in stacktraces, debugger, etc..</param>
        public CallbackFunction(
            Func<ScriptExecutionContext, CallbackArguments, LuaValue> callBack,
            string name = null
        )
            : this(null, callBack, name) { }

        internal CallbackFunction(
            Script ownerScript,
            Func<ScriptExecutionContext, CallbackArguments, LuaValue> callBack,
            string name = null,
            SharedState sharedState = null
        )
        {
            if (callBack == null)
            {
                throw new ArgumentNullException(nameof(callBack));
            }

            _clrCallback = callBack;
            Name = name;
            OwnerScript = ownerScript;
            _sharedState = sharedState;
        }

        private CallbackFunction(
            Script ownerScript,
            ScriptFunctionCallbackView callBack,
            string name,
            SharedState sharedState = null
        )
        {
            if (callBack == null)
            {
                throw new ArgumentNullException(nameof(callBack));
            }

            _argumentViewCallback = callBack;
            Name = name;
            OwnerScript = ownerScript;
            _sharedState = sharedState;
        }

        private CallbackFunction(
            Script ownerScript,
            ScriptFunctionCallbackViewNoContext callBack,
            string name,
            SharedState sharedState = null,
            FastBuiltinKind fastBuiltin = FastBuiltinKind.None
        )
        {
            if (callBack == null)
            {
                throw new ArgumentNullException(nameof(callBack));
            }

            _argumentViewNoContextCallback = callBack;
            _fastBuiltin = fastBuiltin;
            Name = name;
            OwnerScript = ownerScript;
            _sharedState = sharedState;
        }

        /// <summary>
        /// Creates a callback function that receives a stack-only argument view.
        /// </summary>
        /// <param name="callBack">The callback function to be called.</param>
        /// <param name="name">The callback name, used in stacktraces, debugger, etc..</param>
        /// <returns>The callback function.</returns>
        public static CallbackFunction FromArgumentView(
            ScriptFunctionCallbackView callBack,
            string name = null
        )
        {
            return new CallbackFunction(null, callBack, name);
        }

        /// <summary>
        /// Creates a callback function that receives a stack-only argument view without requiring
        /// a script execution context.
        /// </summary>
        /// <param name="callBack">The callback function to be called.</param>
        /// <param name="name">The callback name, used in stacktraces, debugger, etc..</param>
        /// <returns>The callback function.</returns>
        public static CallbackFunction FromArgumentView(
            ScriptFunctionCallbackViewNoContext callBack,
            string name = null
        )
        {
            return new CallbackFunction(null, callBack, name);
        }

        /// <summary>
        /// Creates a script-owned callback function that receives a stack-only argument view.
        /// </summary>
        internal static CallbackFunction FromArgumentView(
            Script ownerScript,
            ScriptFunctionCallbackView callBack,
            string name = null
        )
        {
            return new CallbackFunction(ownerScript, callBack, name);
        }

        /// <summary>
        /// Creates a script-owned callback function that receives a stack-only argument view
        /// without requiring a script execution context.
        /// </summary>
        internal static CallbackFunction FromArgumentView(
            Script ownerScript,
            ScriptFunctionCallbackViewNoContext callBack,
            string name = null
        )
        {
            return new CallbackFunction(ownerScript, callBack, name);
        }

        internal static CallbackFunction FromArgumentView(
            Script ownerScript,
            ScriptFunctionCallbackViewNoContext callBack,
            string name,
            FastBuiltinKind fastBuiltin
        )
        {
            return new CallbackFunction(ownerScript, callBack, name, null, fastBuiltin);
        }

        /// <summary>
        /// Returns this callback bound to the specified script without mutating a shared callback.
        /// </summary>
        internal CallbackFunction BindToScript(Script ownerScript)
        {
            if (ownerScript == null)
            {
                throw new ArgumentNullException(nameof(ownerScript));
            }

            if (ReferenceEquals(OwnerScript, ownerScript))
            {
                return this;
            }

            if (OwnerScript != null)
            {
                throw new InvalidOperationException(
                    "Callback function belongs to a different Script instance."
                );
            }

            ConditionalWeakTable<Script, CallbackFunction> bindings = Volatile.Read(
                ref _scriptBindings
            );
            if (bindings == null)
            {
                ConditionalWeakTable<Script, CallbackFunction> created = new();
                bindings = Interlocked.CompareExchange(ref _scriptBindings, created, null);
                bindings ??= created;
            }

            return bindings.GetValue(ownerScript, CreateScriptBinding);
        }

        private CallbackFunction CreateScriptBinding(Script ownerScript)
        {
            // Promote this callback to a shared cell first so future stores on either side of
            // the binding stay visible to the other.
            SharedState sharedState = EnsureSharedState();
            if (_argumentViewCallback != null)
            {
                return new CallbackFunction(ownerScript, _argumentViewCallback, Name, sharedState);
            }

            if (_argumentViewNoContextCallback != null)
            {
                return new CallbackFunction(
                    ownerScript,
                    _argumentViewNoContextCallback,
                    Name,
                    sharedState,
                    _fastBuiltin
                );
            }

            return new CallbackFunction(ownerScript, ClrCallback, Name, sharedState);
        }

        internal bool HasArgumentViewCallback
        {
            get { return _argumentViewCallback != null || _argumentViewNoContextCallback != null; }
        }

        internal bool HasArgumentViewNoContextCallback
        {
            get { return _argumentViewNoContextCallback != null; }
        }

        /// <summary>
        /// Gets the fast built-in operation kind, or <see cref="FastBuiltinKind.None"/> for a
        /// regular callback.
        /// </summary>
        internal FastBuiltinKind FastBuiltin => _fastBuiltin;

        /// <summary>
        /// Gets whether this callback belongs to <paramref name="script"/> or is shared across
        /// scripts.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal bool IsOwnedBy(Script script)
        {
            Script owner = OwnerScript;
            return owner == null || ReferenceEquals(owner, script);
        }

        /// <summary>
        /// Gets the shared context-aware argument-view delegate, or <c>null</c>. Delegates are
        /// created once per module method and reused across every script registration.
        /// </summary>
        internal ScriptFunctionCallbackView ArgumentViewCallback => _argumentViewCallback;

        /// <summary>
        /// Gets the shared contextless argument-view delegate, or <c>null</c>. Delegates are
        /// created once per module method and reused across every script registration.
        /// </summary>
        internal ScriptFunctionCallbackViewNoContext ArgumentViewNoContextCallback =>
            _argumentViewNoContextCallback;

        /// <summary>
        /// Invokes the callback function
        /// </summary>
        /// <param name="executionContext">The execution context.</param>
        /// <param name="args">The arguments.</param>
        /// <param name="isMethodCall">if set to <c>true</c> this is a method call.</param>
        /// <returns></returns>
        public LuaValue Invoke(
            ScriptExecutionContext executionContext,
            IList<LuaValue> args,
            bool isMethodCall = false
        )
        {
            if (!executionContext.HasProcessor)
            {
                throw new ArgumentException(
                    "An execution context bound to a running processor is required.",
                    nameof(executionContext)
                );
            }

            if (args == null)
            {
                throw new ArgumentNullException(nameof(args));
            }

            isMethodCall = NormalizeMethodCall(
                executionContext,
                args.Count,
                args.Count > 0 ? args[0] : LuaValue.Nil,
                isMethodCall
            );

            using (executionContext.EnterDirectCallbackInvocation())
            {
                LuaValue result;
                if (HasArgumentViewCallback)
                {
                    result = InvokeArgumentViewCallback(
                        executionContext,
                        new CallbackArgumentsView(
                            args,
                            isMethodCall,
                            numberGrammarVersion: executionContext.Script.CompatibilityVersion
                        )
                    );
                    executionContext.ActiveProcessor.CopyBorrowedTupleIfNeeded(ref result);
                    return result;
                }

                result = ClrCallback(
                    executionContext,
                    new CallbackArguments(
                        args,
                        isMethodCall,
                        numberGrammarVersion: executionContext.Script.CompatibilityVersion
                    )
                );
                executionContext.ActiveProcessor.CopyBorrowedTupleIfNeeded(ref result);
                return result;
            }
        }

        /// <summary>
        /// Invokes the callback function, creating a dynamic context only when the callback
        /// contract requires one.
        /// </summary>
        internal LuaValue Invoke(Script script, IList<LuaValue> args, bool isMethodCall = false)
        {
            if (_argumentViewNoContextCallback == null)
            {
                return Invoke(script.CreateDynamicExecutionContext(this), args, isMethodCall);
            }

            if (args == null)
            {
                throw new ArgumentNullException(nameof(args));
            }

            isMethodCall = NormalizeMethodCall(
                script,
                args.Count,
                args.Count > 0 ? args[0] : LuaValue.Nil,
                isMethodCall
            );

            return _argumentViewNoContextCallback(
                new CallbackArgumentsView(
                    args,
                    isMethodCall,
                    numberGrammarVersion: script.CompatibilityVersion
                )
            );
        }

        /// <summary>
        /// Invokes an argument-view callback with no arguments.
        /// </summary>
        internal LuaValue InvokeArgumentViewFixed(
            in ScriptExecutionContext executionContext,
            bool isMethodCall = false
        )
        {
            isMethodCall = NormalizeMethodCall(executionContext, 0, LuaValue.Nil, isMethodCall);
            return InvokeArgumentViewCallback(
                executionContext,
                new CallbackArgumentsView(
                    isMethodCall,
                    numberGrammarVersion: executionContext.Script.CompatibilityVersion
                )
            );
        }

        /// <summary>
        /// Invokes an argument-view callback with no arguments.
        /// </summary>
        internal LuaValue InvokeArgumentViewFixed(Script script, bool isMethodCall = false)
        {
            if (_argumentViewNoContextCallback == null)
            {
                return InvokeArgumentViewFixed(
                    script.CreateDynamicExecutionContext(this),
                    isMethodCall
                );
            }

            isMethodCall = NormalizeMethodCall(script, 0, LuaValue.Nil, isMethodCall);
            return _argumentViewNoContextCallback(
                new CallbackArgumentsView(
                    isMethodCall,
                    numberGrammarVersion: script.CompatibilityVersion
                )
            );
        }

        /// <summary>
        /// Invokes an argument-view callback with one fixed argument.
        /// </summary>
        internal LuaValue InvokeArgumentViewFixed(
            in ScriptExecutionContext executionContext,
            LuaValue arg,
            bool isMethodCall = false
        )
        {
            isMethodCall = NormalizeMethodCall(executionContext, 1, arg, isMethodCall);
            CallArguments1 buffer = default;
            CallArguments1.Init(ref buffer, arg);
            CallbackArgumentsView view = new CallbackArgumentsView(
                buffer.AsSpan(),
                isMethodCall,
                numberGrammarVersion: executionContext.Script.CompatibilityVersion
            );
            return InvokeArgumentViewCallback(executionContext, in view);
        }

        /// <summary>
        /// Invokes an argument-view callback with one fixed argument.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal LuaValue InvokeArgumentViewFixed(
            Script script,
            LuaValue arg,
            bool isMethodCall = false
        )
        {
            if (_argumentViewNoContextCallback == null)
            {
                return InvokeArgumentViewFixed(
                    script.CreateDynamicExecutionContext(this),
                    arg,
                    isMethodCall
                );
            }

            isMethodCall = NormalizeMethodCall(script, 1, arg, isMethodCall);
            CallArguments1 buffer = default;
            CallArguments1.Init(ref buffer, arg);
            CallbackArgumentsView view = new CallbackArgumentsView(
                buffer.AsSpan(),
                isMethodCall,
                numberGrammarVersion: script.CompatibilityVersion
            );
            return _argumentViewNoContextCallback(in view);
        }

        /// <summary>
        /// Invokes an argument-view callback with two fixed arguments.
        /// </summary>
        internal LuaValue InvokeArgumentViewFixed(
            in ScriptExecutionContext executionContext,
            LuaValue arg1,
            LuaValue arg2,
            bool isMethodCall = false
        )
        {
            isMethodCall = NormalizeMethodCall(executionContext, 2, arg1, isMethodCall);
            CallArguments2 buffer = default;
            CallArguments2.Init(ref buffer, arg1, arg2);
            CallbackArgumentsView view = new CallbackArgumentsView(
                buffer.AsSpan(),
                isMethodCall,
                numberGrammarVersion: executionContext.Script.CompatibilityVersion
            );
            return InvokeArgumentViewCallback(executionContext, in view);
        }

        /// <summary>
        /// Invokes an argument-view callback with two fixed arguments.
        /// </summary>
        internal LuaValue InvokeArgumentViewFixed(
            Script script,
            LuaValue arg1,
            LuaValue arg2,
            bool isMethodCall = false
        )
        {
            if (_argumentViewNoContextCallback == null)
            {
                return InvokeArgumentViewFixed(
                    script.CreateDynamicExecutionContext(this),
                    arg1,
                    arg2,
                    isMethodCall
                );
            }

            isMethodCall = NormalizeMethodCall(script, 2, arg1, isMethodCall);
            CallArguments2 buffer = default;
            CallArguments2.Init(ref buffer, arg1, arg2);
            CallbackArgumentsView view = new CallbackArgumentsView(
                buffer.AsSpan(),
                isMethodCall,
                numberGrammarVersion: script.CompatibilityVersion
            );
            return _argumentViewNoContextCallback(in view);
        }

        /// <summary>
        /// Invokes an argument-view callback with three fixed arguments.
        /// </summary>
        internal LuaValue InvokeArgumentViewFixed(
            in ScriptExecutionContext executionContext,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            bool isMethodCall = false
        )
        {
            isMethodCall = NormalizeMethodCall(executionContext, 3, arg1, isMethodCall);
            CallArguments3 buffer = default;
            CallArguments3.Init(ref buffer, arg1, arg2, arg3);
            CallbackArgumentsView view = new CallbackArgumentsView(
                buffer.AsSpan(),
                isMethodCall,
                numberGrammarVersion: executionContext.Script.CompatibilityVersion
            );
            return InvokeArgumentViewCallback(executionContext, in view);
        }

        /// <summary>
        /// Invokes an argument-view callback with three fixed arguments.
        /// </summary>
        internal LuaValue InvokeArgumentViewFixed(
            Script script,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            bool isMethodCall = false
        )
        {
            if (_argumentViewNoContextCallback == null)
            {
                return InvokeArgumentViewFixed(
                    script.CreateDynamicExecutionContext(this),
                    arg1,
                    arg2,
                    arg3,
                    isMethodCall
                );
            }

            isMethodCall = NormalizeMethodCall(script, 3, arg1, isMethodCall);
            CallArguments3 buffer = default;
            CallArguments3.Init(ref buffer, arg1, arg2, arg3);
            CallbackArgumentsView view = new CallbackArgumentsView(
                buffer.AsSpan(),
                isMethodCall,
                numberGrammarVersion: script.CompatibilityVersion
            );
            return _argumentViewNoContextCallback(in view);
        }

        /// <summary>
        /// Invokes an argument-view callback with four fixed arguments.
        /// </summary>
        internal LuaValue InvokeArgumentViewFixed(
            in ScriptExecutionContext executionContext,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            bool isMethodCall = false
        )
        {
            isMethodCall = NormalizeMethodCall(executionContext, 4, arg1, isMethodCall);
            CallArguments4 buffer = default;
            CallArguments4.Init(ref buffer, arg1, arg2, arg3, arg4);
            CallbackArgumentsView view = new CallbackArgumentsView(
                buffer.AsSpan(),
                isMethodCall,
                numberGrammarVersion: executionContext.Script.CompatibilityVersion
            );
            return InvokeArgumentViewCallback(executionContext, in view);
        }

        /// <summary>
        /// Invokes an argument-view callback with four fixed arguments.
        /// </summary>
        internal LuaValue InvokeArgumentViewFixed(
            Script script,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            bool isMethodCall = false
        )
        {
            if (_argumentViewNoContextCallback == null)
            {
                return InvokeArgumentViewFixed(
                    script.CreateDynamicExecutionContext(this),
                    arg1,
                    arg2,
                    arg3,
                    arg4,
                    isMethodCall
                );
            }

            isMethodCall = NormalizeMethodCall(script, 4, arg1, isMethodCall);
            CallArguments4 buffer = default;
            CallArguments4.Init(ref buffer, arg1, arg2, arg3, arg4);
            CallbackArgumentsView view = new CallbackArgumentsView(
                buffer.AsSpan(),
                isMethodCall,
                numberGrammarVersion: script.CompatibilityVersion
            );
            return _argumentViewNoContextCallback(in view);
        }

        /// <summary>
        /// Invokes an argument-view callback with five fixed arguments.
        /// </summary>
        internal LuaValue InvokeArgumentViewFixed(
            in ScriptExecutionContext executionContext,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            bool isMethodCall = false
        )
        {
            isMethodCall = NormalizeMethodCall(executionContext, 5, arg1, isMethodCall);
            CallArguments5 buffer = default;
            CallArguments5.Init(ref buffer, arg1, arg2, arg3, arg4, arg5);
            CallbackArgumentsView view = new CallbackArgumentsView(
                buffer.AsSpan(),
                isMethodCall,
                numberGrammarVersion: executionContext.Script.CompatibilityVersion
            );
            return InvokeArgumentViewCallback(executionContext, in view);
        }

        /// <summary>
        /// Invokes an argument-view callback with five fixed arguments.
        /// </summary>
        internal LuaValue InvokeArgumentViewFixed(
            Script script,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            bool isMethodCall = false
        )
        {
            if (_argumentViewNoContextCallback == null)
            {
                return InvokeArgumentViewFixed(
                    script.CreateDynamicExecutionContext(this),
                    arg1,
                    arg2,
                    arg3,
                    arg4,
                    arg5,
                    isMethodCall
                );
            }

            isMethodCall = NormalizeMethodCall(script, 5, arg1, isMethodCall);
            CallArguments5 buffer = default;
            CallArguments5.Init(ref buffer, arg1, arg2, arg3, arg4, arg5);
            CallbackArgumentsView view = new CallbackArgumentsView(
                buffer.AsSpan(),
                isMethodCall,
                numberGrammarVersion: script.CompatibilityVersion
            );
            return _argumentViewNoContextCallback(in view);
        }

        /// <summary>
        /// Invokes an argument-view callback with six fixed arguments.
        /// </summary>
        internal LuaValue InvokeArgumentViewFixed(
            in ScriptExecutionContext executionContext,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6,
            bool isMethodCall = false
        )
        {
            isMethodCall = NormalizeMethodCall(executionContext, 6, arg1, isMethodCall);
            CallArguments6 buffer = default;
            CallArguments6.Init(ref buffer, arg1, arg2, arg3, arg4, arg5, arg6);
            CallbackArgumentsView view = new CallbackArgumentsView(
                buffer.AsSpan(),
                isMethodCall,
                numberGrammarVersion: executionContext.Script.CompatibilityVersion
            );
            return InvokeArgumentViewCallback(executionContext, in view);
        }

        /// <summary>
        /// Invokes an argument-view callback with six fixed arguments.
        /// </summary>
        internal LuaValue InvokeArgumentViewFixed(
            Script script,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6,
            bool isMethodCall = false
        )
        {
            if (_argumentViewNoContextCallback == null)
            {
                return InvokeArgumentViewFixed(
                    script.CreateDynamicExecutionContext(this),
                    arg1,
                    arg2,
                    arg3,
                    arg4,
                    arg5,
                    arg6,
                    isMethodCall
                );
            }

            isMethodCall = NormalizeMethodCall(script, 6, arg1, isMethodCall);
            CallArguments6 buffer = default;
            CallArguments6.Init(ref buffer, arg1, arg2, arg3, arg4, arg5, arg6);
            CallbackArgumentsView view = new CallbackArgumentsView(
                buffer.AsSpan(),
                isMethodCall,
                numberGrammarVersion: script.CompatibilityVersion
            );
            return _argumentViewNoContextCallback(in view);
        }

        /// <summary>
        /// Invokes an argument-view callback with seven fixed arguments.
        /// </summary>
        internal LuaValue InvokeArgumentViewFixed(
            in ScriptExecutionContext executionContext,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6,
            LuaValue arg7,
            bool isMethodCall = false
        )
        {
            isMethodCall = NormalizeMethodCall(executionContext, 7, arg1, isMethodCall);
            CallArguments7 buffer = default;
            CallArguments7.Init(ref buffer, arg1, arg2, arg3, arg4, arg5, arg6, arg7);
            CallbackArgumentsView view = new CallbackArgumentsView(
                buffer.AsSpan(),
                isMethodCall,
                numberGrammarVersion: executionContext.Script.CompatibilityVersion
            );
            return InvokeArgumentViewCallback(executionContext, in view);
        }

        /// <summary>
        /// Invokes an argument-view callback with seven fixed arguments.
        /// </summary>
        internal LuaValue InvokeArgumentViewFixed(
            Script script,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6,
            LuaValue arg7,
            bool isMethodCall = false
        )
        {
            if (_argumentViewNoContextCallback == null)
            {
                return InvokeArgumentViewFixed(
                    script.CreateDynamicExecutionContext(this),
                    arg1,
                    arg2,
                    arg3,
                    arg4,
                    arg5,
                    arg6,
                    arg7,
                    isMethodCall
                );
            }

            isMethodCall = NormalizeMethodCall(script, 7, arg1, isMethodCall);
            CallArguments7 buffer = default;
            CallArguments7.Init(ref buffer, arg1, arg2, arg3, arg4, arg5, arg6, arg7);
            CallbackArgumentsView view = new CallbackArgumentsView(
                buffer.AsSpan(),
                isMethodCall,
                numberGrammarVersion: script.CompatibilityVersion
            );
            return _argumentViewNoContextCallback(in view);
        }

        /// <summary>
        /// Invokes an argument-view callback with a subrange of stack-backed arguments and writes
        /// into a caller-initialized result slot.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void InvokeArgumentViewStack(
            in ScriptExecutionContext executionContext,
            IList<LuaValue> args,
            int offset,
            int count,
            bool isMethodCall,
            ref LuaValue result
        )
        {
            if (!executionContext.HasProcessor)
            {
                throw new ArgumentException(
                    "An execution context bound to a running processor is required.",
                    nameof(executionContext)
                );
            }

            ValidateStackRange(args, offset, count);

            CheckOwnershipForInvocation(executionContext.Script);
            if (isMethodCall)
            {
                isMethodCall = NormalizeMethodCall(
                    executionContext.Script.Options.ColonOperatorClrCallbackBehaviour,
                    count,
                    count > 0 ? args[offset] : LuaValue.Nil,
                    isMethodCall: true
                );
            }

            CallbackArgumentsView view = new CallbackArgumentsView(
                args,
                offset,
                count,
                isMethodCall,
                skipValidation: true,
                numberGrammarVersion: executionContext.Script.CompatibilityVersion
            );
            result = InvokeArgumentViewCallback(executionContext, in view);
        }

        /// <summary>
        /// Invokes an argument-view callback with a subrange of stack-backed arguments and writes
        /// into a caller-initialized result slot.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void InvokeArgumentViewStack(
            Script script,
            IList<LuaValue> args,
            int offset,
            int count,
            bool isMethodCall,
            ref LuaValue result
        )
        {
            ValidateStackRange(args, offset, count);

            if (script == null)
            {
                throw new ArgumentNullException(nameof(script));
            }

            if (_argumentViewNoContextCallback == null)
            {
                InvokeArgumentViewStack(
                    script.CreateDynamicExecutionContext(this),
                    args,
                    offset,
                    count,
                    isMethodCall,
                    ref result
                );
                return;
            }

            CheckOwnershipForInvocation(script);
            if (isMethodCall)
            {
                isMethodCall = NormalizeMethodCall(
                    script.Options.ColonOperatorClrCallbackBehaviour,
                    count,
                    count > 0 ? args[offset] : LuaValue.Nil,
                    isMethodCall: true
                );
            }

            CallbackArgumentsView view = new CallbackArgumentsView(
                args,
                offset,
                count,
                isMethodCall,
                skipValidation: true,
                numberGrammarVersion: script.CompatibilityVersion
            );
            result = _argumentViewNoContextCallback(in view);
        }

        /// <summary>
        /// Invokes a stack-backed argument-view callback without copying the arguments into a
        /// boxed list view. The VM value stack exposes a contiguous span on its hot path.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void InvokeArgumentViewStack(
            in ScriptExecutionContext executionContext,
            FastStack<LuaValue> args,
            int offset,
            int count,
            bool isMethodCall,
            ref LuaValue result
        )
        {
            if (!executionContext.HasProcessor)
            {
                throw new ArgumentException(
                    "An execution context bound to a running processor is required.",
                    nameof(executionContext)
                );
            }

            if (args == null)
            {
                throw new ArgumentNullException(nameof(args));
            }

            if (!args.TryGetSpan(offset, count, out ReadOnlySpan<LuaValue> span))
            {
                InvokeArgumentViewStack(
                    executionContext,
                    (IList<LuaValue>)args,
                    offset,
                    count,
                    isMethodCall,
                    ref result
                );
                return;
            }

            CheckOwnershipForInvocation(executionContext.Script);
            if (isMethodCall)
            {
                isMethodCall = NormalizeStackMethodCall(
                    executionContext.Script,
                    args,
                    offset,
                    count
                );
            }

            CallbackArgumentsView view = new CallbackArgumentsView(
                span,
                isMethodCall,
                numberGrammarVersion: executionContext.Script.CompatibilityVersion
            );
            result = InvokeArgumentViewCallback(executionContext, in view);
        }

        /// <summary>
        /// Invokes a contextless argument-view callback over contiguous stack-backed arguments
        /// without the generic stack validation and argument-view conversion path.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void InvokeArgumentViewNoContextSpan(
            Script script,
            ReadOnlySpan<LuaValue> span,
            bool isMethodCall,
            ref LuaValue result
        )
        {
            CheckOwnershipForInvocation(script);
            if (isMethodCall)
            {
                isMethodCall = NormalizeMethodCall(
                    script.Options.ColonOperatorClrCallbackBehaviour,
                    span.Length,
                    span.Length > 0 ? span[0] : LuaValue.Nil,
                    isMethodCall: true
                );
            }

            result = _argumentViewNoContextCallback(
                new CallbackArgumentsView(
                    span,
                    isMethodCall,
                    numberGrammarVersion: script.CompatibilityVersion
                )
            );
        }

        /// <summary>
        /// Invokes a stack-backed argument-view callback without copying the arguments into a
        /// boxed list view. The VM value stack exposes a contiguous span on its hot path.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void InvokeArgumentViewStack(
            Script script,
            FastStack<LuaValue> args,
            int offset,
            int count,
            bool isMethodCall,
            ref LuaValue result
        )
        {
            if (args == null)
            {
                throw new ArgumentNullException(nameof(args));
            }

            if (!args.TryGetSpan(offset, count, out ReadOnlySpan<LuaValue> span))
            {
                InvokeArgumentViewStack(
                    script,
                    (IList<LuaValue>)args,
                    offset,
                    count,
                    isMethodCall,
                    ref result
                );
                return;
            }

            if (script == null)
            {
                throw new ArgumentNullException(nameof(script));
            }

            if (_argumentViewNoContextCallback == null)
            {
                InvokeArgumentViewStack(
                    script.CreateDynamicExecutionContext(this),
                    args,
                    offset,
                    count,
                    isMethodCall,
                    ref result
                );
                return;
            }

            CheckOwnershipForInvocation(script);
            if (isMethodCall)
            {
                isMethodCall = NormalizeStackMethodCall(script, args, offset, count);
            }

            CallbackArgumentsView view = new CallbackArgumentsView(
                span,
                isMethodCall,
                numberGrammarVersion: script.CompatibilityVersion
            );
            result = _argumentViewNoContextCallback(in view);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool NormalizeStackMethodCall(
            Script script,
            FastStack<LuaValue> args,
            int offset,
            int count
        )
        {
            ColonOperatorBehaviour colon = script.Options.ColonOperatorClrCallbackBehaviour;
            LuaValue firstArgument = count > 0 ? args[offset] : LuaValue.Nil;
            return NormalizeMethodCall(colon, count, firstArgument, isMethodCall: true);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void CheckOwnershipForInvocation(Script script)
        {
            Script owner = OwnerScript;
            if (owner != null && !ReferenceEquals(owner, script) && script != null)
            {
                ThrowForeignScript();
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowForeignScript()
        {
            throw new ScriptRuntimeException(
                "Attempt to access a resource owned by a script, from another script"
            );
        }

        /// <summary>
        /// Invokes an argument-view callback with caller-owned contiguous arguments.
        /// </summary>
        internal LuaValue InvokeArgumentViewSpan(
            in ScriptExecutionContext executionContext,
            ReadOnlySpan<LuaValue> args,
            bool isMethodCall = false
        )
        {
            if (!executionContext.HasProcessor)
            {
                throw new ArgumentException(
                    "An execution context bound to a running processor is required.",
                    nameof(executionContext)
                );
            }

            isMethodCall = NormalizeMethodCall(
                executionContext,
                args.Length,
                args.Length > 0 ? args[0] : LuaValue.Nil,
                isMethodCall
            );
            return InvokeArgumentViewCallback(
                executionContext,
                new CallbackArgumentsView(
                    args,
                    isMethodCall,
                    numberGrammarVersion: executionContext.Script.CompatibilityVersion
                )
            );
        }

        /// <summary>
        /// Invokes an argument-view callback with caller-owned contiguous arguments.
        /// </summary>
        internal LuaValue InvokeArgumentViewSpan(
            Script script,
            ReadOnlySpan<LuaValue> args,
            bool isMethodCall = false
        )
        {
            if (_argumentViewNoContextCallback == null)
            {
                return InvokeArgumentViewSpan(
                    script.CreateDynamicExecutionContext(this),
                    args,
                    isMethodCall
                );
            }

            isMethodCall = NormalizeMethodCall(
                script,
                args.Length,
                args.Length > 0 ? args[0] : LuaValue.Nil,
                isMethodCall
            );
            return _argumentViewNoContextCallback(
                new CallbackArgumentsView(
                    args,
                    isMethodCall,
                    numberGrammarVersion: script.CompatibilityVersion
                )
            );
        }

        /// <summary>
        /// Invokes a legacy callback that receives materialized <see cref="CallbackArguments"/>.
        /// </summary>
        internal LuaValue InvokeLegacy(
            ScriptExecutionContext executionContext,
            IList<LuaValue> args,
            bool isMethodCall = false
        )
        {
            if (!executionContext.HasProcessor)
            {
                throw new ArgumentException(
                    "An execution context bound to a running processor is required.",
                    nameof(executionContext)
                );
            }

            if (args == null)
            {
                throw new ArgumentNullException(nameof(args));
            }

            isMethodCall = NormalizeMethodCall(
                executionContext,
                args.Count,
                args.Count > 0 ? args[0] : LuaValue.Nil,
                isMethodCall
            );
            return ClrCallback(
                executionContext,
                new CallbackArguments(
                    args,
                    isMethodCall,
                    numberGrammarVersion: executionContext.Script.CompatibilityVersion
                )
            );
        }

        /// <summary>
        /// Invokes a legacy callback with no fixed arguments.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal LuaValue InvokeLegacyFixed(
            ScriptExecutionContext executionContext,
            bool isMethodCall = false
        )
        {
            isMethodCall = NormalizeMethodCall(executionContext, 0, LuaValue.Nil, isMethodCall);
            return ClrCallback(
                executionContext,
                new CallbackArguments(
                    isMethodCall,
                    numberGrammarVersion: executionContext.Script.CompatibilityVersion
                )
            );
        }

        /// <summary>
        /// Invokes a legacy callback with one fixed argument.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal LuaValue InvokeLegacyFixed(
            ScriptExecutionContext executionContext,
            LuaValue arg,
            bool isMethodCall = false
        )
        {
            isMethodCall = NormalizeMethodCall(executionContext, 1, arg, isMethodCall);
            return ClrCallback(
                executionContext,
                new CallbackArguments(
                    arg,
                    isMethodCall,
                    numberGrammarVersion: executionContext.Script.CompatibilityVersion
                )
            );
        }

        /// <summary>
        /// Invokes a legacy callback with two fixed arguments.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal LuaValue InvokeLegacyFixed(
            ScriptExecutionContext executionContext,
            LuaValue arg1,
            LuaValue arg2,
            bool isMethodCall = false
        )
        {
            isMethodCall = NormalizeMethodCall(executionContext, 2, arg1, isMethodCall);
            return ClrCallback(
                executionContext,
                new CallbackArguments(
                    arg1,
                    arg2,
                    isMethodCall,
                    numberGrammarVersion: executionContext.Script.CompatibilityVersion
                )
            );
        }

        /// <summary>
        /// Invokes a legacy callback with three fixed arguments.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal LuaValue InvokeLegacyFixed(
            ScriptExecutionContext executionContext,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            bool isMethodCall = false
        )
        {
            isMethodCall = NormalizeMethodCall(executionContext, 3, arg1, isMethodCall);
            return ClrCallback(
                executionContext,
                new CallbackArguments(
                    arg1,
                    arg2,
                    arg3,
                    isMethodCall,
                    numberGrammarVersion: executionContext.Script.CompatibilityVersion
                )
            );
        }

        /// <summary>
        /// Invokes a legacy callback with four fixed arguments.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal LuaValue InvokeLegacyFixed(
            ScriptExecutionContext executionContext,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            bool isMethodCall = false
        )
        {
            isMethodCall = NormalizeMethodCall(executionContext, 4, arg1, isMethodCall);
            return ClrCallback(
                executionContext,
                new CallbackArguments(
                    arg1,
                    arg2,
                    arg3,
                    arg4,
                    isMethodCall,
                    numberGrammarVersion: executionContext.Script.CompatibilityVersion
                )
            );
        }

        /// <summary>
        /// Invokes a legacy callback with five fixed arguments.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal LuaValue InvokeLegacyFixed(
            ScriptExecutionContext executionContext,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            bool isMethodCall = false
        )
        {
            isMethodCall = NormalizeMethodCall(executionContext, 5, arg1, isMethodCall);
            return ClrCallback(
                executionContext,
                new CallbackArguments(
                    arg1,
                    arg2,
                    arg3,
                    arg4,
                    arg5,
                    isMethodCall,
                    numberGrammarVersion: executionContext.Script.CompatibilityVersion
                )
            );
        }

        /// <summary>
        /// Invokes a legacy callback with six fixed arguments.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal LuaValue InvokeLegacyFixed(
            ScriptExecutionContext executionContext,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6,
            bool isMethodCall = false
        )
        {
            isMethodCall = NormalizeMethodCall(executionContext, 6, arg1, isMethodCall);
            return ClrCallback(
                executionContext,
                new CallbackArguments(
                    arg1,
                    arg2,
                    arg3,
                    arg4,
                    arg5,
                    arg6,
                    isMethodCall,
                    numberGrammarVersion: executionContext.Script.CompatibilityVersion
                )
            );
        }

        /// <summary>
        /// Invokes a legacy callback with seven fixed arguments.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal LuaValue InvokeLegacyFixed(
            ScriptExecutionContext executionContext,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6,
            LuaValue arg7,
            bool isMethodCall = false
        )
        {
            isMethodCall = NormalizeMethodCall(executionContext, 7, arg1, isMethodCall);
            return ClrCallback(
                executionContext,
                new CallbackArguments(
                    arg1,
                    arg2,
                    arg3,
                    arg4,
                    arg5,
                    arg6,
                    arg7,
                    isMethodCall,
                    numberGrammarVersion: executionContext.Script.CompatibilityVersion
                )
            );
        }

        /// <summary>
        /// Invokes a legacy callback with caller-owned contiguous arguments, materializing only when
        /// the legacy callback contract requires more than fixed storage can carry.
        /// </summary>
        internal LuaValue InvokeLegacySpan(
            ScriptExecutionContext executionContext,
            ReadOnlySpan<LuaValue> args,
            bool isMethodCall = false
        )
        {
            switch (args.Length)
            {
                case 0:
                    return InvokeLegacyFixed(executionContext, isMethodCall);
                case 1:
                    return InvokeLegacyFixed(executionContext, args[0], isMethodCall);
                case 2:
                    return InvokeLegacyFixed(executionContext, args[0], args[1], isMethodCall);
                case 3:
                    return InvokeLegacyFixed(
                        executionContext,
                        args[0],
                        args[1],
                        args[2],
                        isMethodCall
                    );
                case 4:
                    return InvokeLegacyFixed(
                        executionContext,
                        args[0],
                        args[1],
                        args[2],
                        args[3],
                        isMethodCall
                    );
                case 5:
                    return InvokeLegacyFixed(
                        executionContext,
                        args[0],
                        args[1],
                        args[2],
                        args[3],
                        args[4],
                        isMethodCall
                    );
                case 6:
                    return InvokeLegacyFixed(
                        executionContext,
                        args[0],
                        args[1],
                        args[2],
                        args[3],
                        args[4],
                        args[5],
                        isMethodCall
                    );
                case 7:
                    return InvokeLegacyFixed(
                        executionContext,
                        args[0],
                        args[1],
                        args[2],
                        args[3],
                        args[4],
                        args[5],
                        args[6],
                        isMethodCall
                    );
                default:
#pragma warning disable NS1001 // Legacy callback fallback copies escaped arguments until A5 span callbacks replace this path.
                    LuaValue[] copiedArgs = new LuaValue[args.Length];
#pragma warning restore NS1001
                    for (int i = 0; i < args.Length; i++)
                    {
                        copiedArgs[i] = args[i];
                    }

                    return InvokeLegacy(executionContext, copiedArgs, isMethodCall);
            }
        }

        private Func<ScriptExecutionContext, CallbackArguments, LuaValue> CreateClrCallbackAdapter()
        {
            Func<ScriptExecutionContext, CallbackArguments, LuaValue> adapter =
                InvokeArgumentViewCallback;
            return Interlocked.CompareExchange(ref _clrCallback, adapter, null) ?? adapter;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private LuaValue InvokeArgumentViewCallback(
            ScriptExecutionContext executionContext,
            CallbackArguments args
        )
        {
            return InvokeArgumentViewCallback(executionContext, new CallbackArgumentsView(args));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private LuaValue InvokeArgumentViewCallback(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args
        )
        {
            if (_argumentViewCallback != null)
            {
                return _argumentViewCallback(executionContext, args);
            }

            return _argumentViewNoContextCallback(args);
        }

        private bool NormalizeMethodCall(
            in ScriptExecutionContext executionContext,
            int count,
            LuaValue firstArgument,
            bool isMethodCall
        )
        {
            if (!executionContext.HasProcessor)
            {
                throw new ArgumentException(
                    "An execution context bound to a running processor is required.",
                    nameof(executionContext)
                );
            }

            CheckOwnershipForInvocation(executionContext.Script);

            if (!isMethodCall)
            {
                return false;
            }

            ColonOperatorBehaviour colon = executionContext
                .Script
                .Options
                .ColonOperatorClrCallbackBehaviour;

            return NormalizeMethodCall(colon, count, firstArgument, isMethodCall);
        }

        private bool NormalizeMethodCall(
            Script script,
            int count,
            LuaValue firstArgument,
            bool isMethodCall
        )
        {
            if (script == null)
            {
                throw new ArgumentNullException(nameof(script));
            }

            CheckOwnershipForInvocation(script);

            if (!isMethodCall)
            {
                return false;
            }

            ColonOperatorBehaviour colon = script.Options.ColonOperatorClrCallbackBehaviour;

            return NormalizeMethodCall(colon, count, firstArgument, isMethodCall);
        }

        private static bool NormalizeMethodCall(
            ColonOperatorBehaviour colon,
            int count,
            LuaValue firstArgument,
            bool isMethodCall
        )
        {
            if (!isMethodCall)
            {
                return false;
            }

            if (colon == ColonOperatorBehaviour.TreatAsColon)
            {
                return false;
            }

            if (colon == ColonOperatorBehaviour.TreatAsDotOnUserData)
            {
                return count > 0 && firstArgument.Type == DataType.UserData;
            }

            return isMethodCall;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ValidateStackRange(IList<LuaValue> args, int offset, int count)
        {
            if (args == null)
            {
                throw new ArgumentNullException(nameof(args));
            }

            ValidateStackRange(args.Count, offset, count);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ValidateStackRange(int argumentCount, int offset, int count)
        {
            if (offset < 0 || offset > argumentCount)
            {
                throw new ArgumentOutOfRangeException(nameof(offset));
            }

            if (count < 0 || count > argumentCount - offset)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }
        }

        /// <summary>
        /// Gets or sets an object used as additional data to the callback function (available in the execution context).
        /// </summary>
        public object AdditionalData
        {
            get { return Volatile.Read(ref _sharedState)?.AdditionalData; }
            set { EnsureSharedState().AdditionalData = value; }
        }

        /// <summary>
        /// Returns the shared state cell, creating it on first use.
        /// </summary>
        /// <remarks>
        /// The cell exists so script-bound clones share additional data with the callback they
        /// were derived from. Module callbacks are never rebound, so they skip the allocation
        /// until something actually stores additional data on them.
        /// </remarks>
        private SharedState EnsureSharedState()
        {
            SharedState state = Volatile.Read(ref _sharedState);
            if (state != null)
            {
                return state;
            }

            SharedState created = new();
            return Interlocked.CompareExchange(ref _sharedState, created, null) ?? created;
        }

        /// <summary>
        /// Checks the callback signature of a method is compatible for callbacks
        /// </summary>
        public static bool CheckCallbackSignature(
            System.Reflection.MethodInfo mi,
            bool allowNonPublicVisibility
        )
        {
            return GetCallbackSignature(mi, allowNonPublicVisibility) != CallbackSignatureKind.None;
        }

        /// <summary>
        /// Identifies which CLR callback contract a module method satisfies.
        /// </summary>
        internal enum CallbackSignatureKind
        {
            None = 0,
            Legacy = 1,
            ArgumentView = 2,
            ArgumentViewNoContext = 3,
        }

        /// <summary>
        /// Classifies a method's callback signature with one parameter-metadata lookup.
        /// </summary>
        internal static CallbackSignatureKind GetCallbackSignature(
            System.Reflection.MethodInfo mi,
            bool allowNonPublicVisibility
        )
        {
            if (mi == null)
            {
                throw new ArgumentNullException(nameof(mi));
            }

            if (mi.ReturnType != typeof(LuaValue) || (!allowNonPublicVisibility && !mi.IsPublic))
            {
                return CallbackSignatureKind.None;
            }

            System.Reflection.ParameterInfo[] pi = mi.GetParameters();
            if (pi.Length == 1)
            {
                return IsCallbackArgumentsViewParameter(pi[0])
                    ? CallbackSignatureKind.ArgumentViewNoContext
                    : CallbackSignatureKind.None;
            }

            if (pi.Length != 2)
            {
                return CallbackSignatureKind.None;
            }

            bool contextByValue = pi[0].ParameterType == typeof(ScriptExecutionContext);
            bool contextByReference =
                pi[0].IsIn && pi[0].ParameterType == typeof(ScriptExecutionContext).MakeByRefType();
            if (!contextByValue && !contextByReference)
            {
                return CallbackSignatureKind.None;
            }

            if (IsCallbackArgumentsViewParameter(pi[1]))
            {
                return contextByReference
                    ? CallbackSignatureKind.ArgumentView
                    : CallbackSignatureKind.None;
            }

            return contextByValue && pi[1].ParameterType == typeof(CallbackArguments)
                ? CallbackSignatureKind.Legacy
                : CallbackSignatureKind.None;
        }

        /// <summary>
        /// Checks whether a method has the classic callback signature.
        /// </summary>
        internal static bool CheckLegacyCallbackSignature(
            System.Reflection.MethodInfo mi,
            bool allowNonPublicVisibility
        )
        {
            return GetCallbackSignature(mi, allowNonPublicVisibility)
                == CallbackSignatureKind.Legacy;
        }

        /// <summary>
        /// Checks whether a method has the argument-view callback signature.
        /// </summary>
        internal static bool CheckArgumentViewCallbackSignature(
            System.Reflection.MethodInfo mi,
            bool allowNonPublicVisibility
        )
        {
            return GetCallbackSignature(mi, allowNonPublicVisibility)
                == CallbackSignatureKind.ArgumentView;
        }

        /// <summary>
        /// Checks whether a method has the contextless argument-view callback signature.
        /// </summary>
        internal static bool CheckArgumentViewNoContextCallbackSignature(
            System.Reflection.MethodInfo mi,
            bool allowNonPublicVisibility
        )
        {
            return GetCallbackSignature(mi, allowNonPublicVisibility)
                == CallbackSignatureKind.ArgumentViewNoContext;
        }

        private static bool IsCallbackArgumentsViewParameter(
            System.Reflection.ParameterInfo parameter
        )
        {
            return parameter.IsIn
                && parameter.ParameterType == typeof(CallbackArgumentsView).MakeByRefType();
        }
    }
}
