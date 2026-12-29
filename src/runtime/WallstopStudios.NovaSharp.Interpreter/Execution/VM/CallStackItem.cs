namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
    using global::NovaSharp;
    using Debugging;
    using Execution.Scopes;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;

    /// <summary>
    /// Represents a frame on the NovaSharp execution stack.
    /// </summary>
    internal class CallStackItem
    {
        internal const int IteratorDispatcherSubjectSlot = 1;
        internal const int IteratorDispatcherOriginSlot = 3;

        /// <summary>
        /// Bytecode index where execution should resume for debugger stepping.
        /// </summary>
        public int DebugEntryPoint { get; set; }

        /// <summary>
        /// Locals captured for debugger inspection.
        /// </summary>
        public SymbolRef[] DebugSymbols { get; set; }

        /// <summary>
        /// Source reference that initiated the call.
        /// </summary>
        public SourceRef CallingSourceRef { get; set; }

        /// <summary>
        /// CLR function currently being executed, if any.
        /// </summary>
        public CallbackFunction ClrFunction { get; set; }

        private Closure _functionClosure;

        /// <summary>
        /// Lua function currently being executed, materialized on demand for debug APIs.
        /// </summary>
        public LuaValue Function
        {
            get
            {
                return _functionClosure == null
                    ? LuaValue.Nil
                    : LuaValue.NewClosure(_functionClosure);
            }
            set { _functionClosure = value.IsNil ? null : value.Function; }
        }

        /// <summary>Gets or sets the closure backing <see cref="Function"/> without wrapper materialization.</summary>
        internal Closure FunctionClosure
        {
            get { return _functionClosure; }
            set { _functionClosure = value; }
        }

        internal bool IsIteratorMetamethodDispatcher =>
            Function.Type == DataType.Function
            && Function.Function.OwnerScript.IsIteratorMetamethodDispatcher(DebugEntryPoint);

        internal bool IsHiddenFromDebugger =>
            Function.Type == DataType.Function
            && Function.Function.OwnerScript.IsHiddenMetamethodDispatcher(DebugEntryPoint);

        /// <summary>
        /// Continuation invoked after yielding or tail calls.
        /// </summary>
        public CallbackFunction Continuation { get; set; }

        /// <summary>
        /// Error handler registered for xpcall style invocations.
        /// </summary>
        public CallbackFunction ErrorHandler { get; set; }

        /// <summary>
        /// Error handler executed before unwinding (used for message decoration).
        /// </summary>
        public LuaValue ErrorHandlerBeforeUnwind { get; private set; } = LuaValue.Nil;

        internal bool HasErrorHandlerBeforeUnwind { get; private set; }

        internal bool ErrorHandlerBeforeUnwindInProgress { get; set; }

        internal void SetErrorHandlerBeforeUnwind(LuaValue handler, bool hasHandler)
        {
            // Assigning the LuaValue.Nil property copies a byref and emits a write-barrier helper;
            // default is the same value and the JIT can emit plain zero stores for it.
            ErrorHandlerBeforeUnwind = hasHandler ? handler : default;
            HasErrorHandlerBeforeUnwind = hasHandler;
        }

        /// <summary>
        /// Stack index of the base pointer for the frame.
        /// </summary>
        public int BasePointer { get; set; }

        /// <summary>
        /// Number of arguments supplied to a CLR callback frame. CLR frames keep their call inputs
        /// on the value stack until the callback returns, so error unwinding needs the count to
        /// mirror the normal-return cleanup.
        /// </summary>
        internal int ArgumentCount { get; set; }

        /// <summary>
        /// Gets or sets whether the CLR callback's function and argument inputs have already been
        /// removed from the value stack. A forced-yield validation failure happens after that
        /// cleanup, so unwinding must not remove the slots a second time.
        /// </summary>
        internal bool CallInputsConsumed { get; set; }

        /// <summary>
        /// Instruction pointer used when returning to the caller.
        /// </summary>
        public int ReturnAddress { get; set; }

        /// <summary>
        /// When set, the call result is discarded instead of being pushed. Table setters use this
        /// so a discarded <c>__newindex</c> result cannot displace pending assignment values.
        /// </summary>
        internal bool DiscardResult { get; set; }

        /// <summary>
        /// Inline slots holding this frame's locals. Default entries are inactive until assigned or
        /// captured; captured slots forward through a shared <see cref="UpvalueCell"/>.
        /// </summary>
        public ValueSlot[] LocalScope { get; set; }

        /// <summary>
        /// Number of leading <see cref="LocalScope"/> slots used since the scope was last cleared.
        /// Tail-call frame reuse can run several functions on one scope, so this tracks the high
        /// water mark rather than only the active function's slot count. A negative value marks a
        /// frame that never ran <c>BeginFn</c>; its whole rented scope must be cleared.
        /// </summary>
        internal int LocalScopeClearCount { get; set; } = -1;

        /// <summary>
        /// Closure context captured by the function.
        /// </summary>
        public ClosureContext ClosureScope { get; set; }

        /// <summary>
        /// Tracks metadata about the call (entry point, tail-call, etc.).
        /// </summary>
        public CallStackItemFlags Flags { get; set; }

        /// <summary>
        /// Blocks that have to run __close when the frame unwinds.
        /// </summary>
        public List<List<SymbolRef>> BlocksToClose { get; set; }

        /// <summary>
        /// Indices of locals that must be closed when unwinding.
        /// </summary>
        public HashSet<int> ToBeClosedIndices { get; set; }

        /// <summary>
        /// Resets all fields to their default values for pooling reuse.
        /// </summary>
        internal void Reset()
        {
            DebugEntryPoint = 0;
            DebugSymbols = null;
            CallingSourceRef = default;
            ClrFunction = null;
            _functionClosure = null;
            Continuation = null;
            ErrorHandler = null;
            SetErrorHandlerBeforeUnwind(default, hasHandler: false);
            ErrorHandlerBeforeUnwindInProgress = false;
            BasePointer = 0;
            ArgumentCount = 0;
            CallInputsConsumed = false;
            ReturnAddress = 0;
            DiscardResult = false;
            ValueSlot[] localScope = LocalScope;
            if (localScope != null)
            {
                if (localScope.Length > CallStackItemPool.MaxRetainedLocalScopeSize)
                {
                    ReleaseOversizedLocalScope();
                }
                else
                {
                    int clearCount = LocalScopeClearCount;
                    if ((uint)clearCount > (uint)localScope.Length)
                    {
                        clearCount = localScope.Length;
                    }

                    // Retained scopes are at most CallStackItemPool.MaxRetainedLocalScopeSize
                    // slots; larger ones return to the shared pool above with clearArray: true.
                    // Unroll the common 1-4 local cases to avoid loop overhead on the return path,
                    // where nearly every function uses only a handful of locals.
                    if (clearCount > 0)
                    {
                        localScope[0] = default;
                        if (clearCount > 1)
                        {
                            localScope[1] = default;
                            if (clearCount > 2)
                            {
                                localScope[2] = default;
                                if (clearCount > 3)
                                {
                                    localScope[3] = default;
                                    for (int i = 4; i < clearCount; i++)
                                    {
                                        localScope[i] = default;
                                    }
                                }
                            }
                        }
                    }
                }
            }

            LocalScopeClearCount = -1;
            ClosureScope = null;
            Flags = default;
            if (BlocksToClose != null || ToBeClosedIndices != null)
            {
                ResetCollections();
            }
        }

        /// <summary>
        /// Restores the fields written by the lean CLR callback dispatch paths without scanning
        /// retained local scopes or close collections, which those paths never touch.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void ResetCallbackFrame()
        {
            ClrFunction = null;
            CallingSourceRef = default;
            BasePointer = 0;
            ArgumentCount = 0;
            CallInputsConsumed = false;
            ReturnAddress = 0;
            Flags = default;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ReleaseOversizedLocalScope()
        {
            SystemArrayPool<ValueSlot>.Return(LocalScope, clearArray: true);
            LocalScope = null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ResetCollections()
        {
            if (BlocksToClose != null)
            {
                // Return all inner lists to their pool first
                foreach (List<SymbolRef> innerList in BlocksToClose)
                {
                    ListPool<SymbolRef>.Return(innerList);
                }
                // Return the outer list to its pool
                ListPool<List<SymbolRef>>.Return(BlocksToClose);
                BlocksToClose = null;
            }
            if (ToBeClosedIndices != null)
            {
                HashSetPool<int>.Return(ToBeClosedIndices);
                ToBeClosedIndices = null;
            }
        }
    }
}
