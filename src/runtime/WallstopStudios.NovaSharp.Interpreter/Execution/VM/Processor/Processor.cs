namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using global::NovaSharp;
    using Debugging;
    using Execution.Scopes;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;

    /// <summary>
    /// Executes bytecode for a script, coordinating stacks, coroutines, and debugger integrations.
    /// </summary>
    internal sealed partial class Processor
    {
        private readonly ByteCode _rootChunk;

        // The instruction storage is assigned once from the root chunk and only appended to, so
        // the VM loop and hot helpers can read it without re-walking the ByteCode property on
        // every instruction dispatch.
        private readonly InstructionStore _code;

        // Populated lazily on the first named-index cache miss; owned by this processor so
        // sibling coroutine processors never share cache storage.
        private NamedIndexCache _namedIndexCache;

        private readonly FastStack<LuaValue> _valueStack;
        private readonly FastStack<CallStackItem> _executionStack;

        // Synchronous CLR-to-Lua entries share one thread-wide stack budget so nested calls
        // across Script instances cannot bypass the ceiling and overflow the host stack.
        [ThreadStatic]
        private static int SynchronousEntryDepth;

        [ThreadStatic]
        private static bool ErrorHandlerSlotInUse;

        // Reference Lua caps nested C calls at LUAI_MAXCCALLS (200). Managed frames and
        // exception dispatch per synchronous CLR-to-Lua entry are larger (about 4-5.5 KiB per
        // recursion level across string.format, table.sort, and gsub re-entry), so 32 is the
        // measured ceiling (33 while an error message handler reserves one callback slot) that
        // leaves headroom on a 1 MiB thread stack (Unity's main thread) and macOS default worker
        // stacks. Shared with LoadModule so its require-chain limit matches the global boundary
        // instead of being shadowed by it.
        internal const int MaxSynchronousEntryDepth = 32;
        private const int ErrorHandlerCallbackReserve = 1;
        private const int MaxRetainedCallFrames = 32;
        private const int CallFrameCacheExecuting = 1;
        private const int CallFrameCacheTrimming = 2;
        private const int ExecutionCacheStateShift = 32;
        private const long ExecutionCacheStateMask = unchecked((long)0xFFFFFFFF00000000UL);
        private const long ExecutionOwnerMask = 0xFFFFFFFFL;
        private const long ExecutionStateIdle = 0L;
        private const long ExecutionStateExecuting =
            (long)CallFrameCacheExecuting << ExecutionCacheStateShift;
        private const long ExecutionStateTrimming =
            (long)CallFrameCacheTrimming << ExecutionCacheStateShift;
        private const int ContextIdentityBlockBits = 12;
        private const long ContextIdentityBlockSize = 1L << ContextIdentityBlockBits;
        private const long ContextIdentityBlockMask = ContextIdentityBlockSize - 1;
        private static long NextContextIdentityBlock;

        // Execution contexts are created on the processor's owning thread. Reserving a block of
        // identities lazily per processor keeps the hot counter local instead of doing a
        // process-wide Interlocked for every callback, while aligned 12-bit block allocation
        // keeps retained contexts distinct across scripts and threads across a 63-bit space.
        // Contexts reserve the sign bit for dynamic execution, which stays zero here. The mask
        // starts as the sentinel that triggers the first lazy reservation.
        private long _nextContextIdentity = ContextIdentityBlockMask;

        // Spare frames are touched only by the holder of the execution state's cache claim: the
        // thread executing this processor (claimed once per outermost entry) or a trimmer that
        // claimed an idle processor. Rent and return are therefore plain array operations.
        // Thread ownership and cache state share one atomic word so an outermost entry claims
        // both with a single compare-exchange and releases both with one exchange: the high
        // bits hold the cache state and the low bits hold the owner token (0 means unowned).
        private CallStackItem[] _retainedCallFrames;
        private int _retainedCallFrameCount;
        private long _executionState;
        private int _callFrameCacheTrimRequested;
        private List<Processor> _coroutinesStack;

        private Table _globalTable;
        private readonly Script _script;
        private readonly Processor _parent;
        private CoroutineState _state;

        // Kept off the value stack until the first resume so never-started coroutines own no
        // value-storage array.
        private Closure _initialClosure;
        private bool _canYield = true;
        private bool _resumeYieldWithSingleResult;
        private bool _discardResumeResult;
        private int _savedInstructionPtr = -1;
        private readonly DebugContext _debug;
        private LuaValue _lastCloseError = LuaValue.Nil;
        private bool _lastCloseFailed;
        private bool _isClosingCoroutine;
        private bool _abortingToResume;
        private bool _abortResetDuringUnwind;
        private CoroutineSelfCloseException _pendingResumeAbort;
        private int _closeUnwindBoundaryDepth = -1;
        private CallStackItem _closeBlockFrame;
        private int _closeBlockFrameDepth = -1;
        private bool _selfCloseResetRequested;
        private bool _selfCloseStarted;
        private bool _selfCloseFailed;
        private ScriptRuntimeException _selfCloseError;
        private bool _selfCloseErrorSet;
        private int _closeHandlerDepth;
        private int _protectedClrCallDepth;
        private bool _libraryEntryPending;
        private bool _vmCloseEntryPending;
        private int _errorHandlerBeforeUnwindScanBoundaryDepth = -1;

        /// <summary>
        /// Gets a value indicating whether the currently executing CLR callback can yield back into Lua.
        /// </summary>
        internal bool CanYield
        {
            get { return _canYield; }
        }

        /// <summary>
        /// Initializes the processor for the specified script and installs the global bytecode/root coroutine.
        /// </summary>
        /// <param name="script">Owning script.</param>
        /// <param name="globalContext">Global table visible to the VM.</param>
        /// <param name="byteCode">Root chunk to execute.</param>
        public Processor(Script script, Table globalContext, ByteCode byteCode)
        {
            _valueStack = new FastStack<LuaValue>(
                VmStackDefaults.ValueStackInitialCapacity,
                script.Options.MaxVmValueStackSize
            );
            _executionStack = new FastStack<CallStackItem>(
                VmStackDefaults.ExecutionStackInitialCapacity,
                script.Options.MaxVmCallStackSize
            );
            _retainedCallFrames = new CallStackItem[MaxRetainedCallFrames];
            _coroutinesStack = new List<Processor>();

            _debug = new DebugContext();
            _rootChunk = byteCode;
            _code = byteCode.Code;
            _globalTable = globalContext;
            _script = script;
            _state = CoroutineState.Main;
            LuaValue.NewCoroutine(new Coroutine(this)); // creates an associated coroutine for the main processor
        }

        /// <summary>
        /// Creates a child processor that shares the parent's runtime state.
        /// </summary>
        private Processor(Processor parentProcessor)
        {
            // Inherit the ceilings baked into the parent's stacks (ultimately the main processor's, captured
            // at script creation) so every coroutine under a script shares one limit even if ScriptOptions is
            // mutated after the main processor was built.
            _valueStack = new FastStack<LuaValue>(
                VmStackDefaults.ValueStackInitialCapacity,
                parentProcessor._valueStack.MaxCapacity
            );
            _executionStack = new FastStack<CallStackItem>(
                VmStackDefaults.ExecutionStackInitialCapacity,
                parentProcessor._executionStack.MaxCapacity
            );
            _retainedCallFrames = new CallStackItem[MaxRetainedCallFrames];
            _debug = parentProcessor._debug;
            _rootChunk = parentProcessor._rootChunk;
            _code = parentProcessor._code;
            _globalTable = parentProcessor._globalTable;
            _script = parentProcessor._script;
            _parent = parentProcessor;
            _state = CoroutineState.NotStarted;
        }

        /// <summary>
        /// Constructs a child processor that reuses the stacks from a recycled processor instance.
        /// </summary>
        /// <param name="parentProcessor">Parent processor to inherit from.</param>
        /// <param name="recycleProcessor">Processor providing the stacks.</param>
        internal Processor(Processor parentProcessor, Processor recycleProcessor)
        {
            _valueStack = recycleProcessor._valueStack;
            _executionStack = recycleProcessor._executionStack;
            recycleProcessor.DetachCallFrameCache(
                out _retainedCallFrames,
                out _retainedCallFrameCount
            );
            _retainedCallFrames ??= new CallStackItem[MaxRetainedCallFrames];

            _debug = parentProcessor._debug;
            _rootChunk = parentProcessor._rootChunk;
            _code = parentProcessor._code;
            _globalTable = parentProcessor._globalTable;
            _script = parentProcessor._script;
            _parent = parentProcessor;
            _state = CoroutineState.NotStarted;
        }

        /// <summary>
        /// Invokes the specified function, running the VM until the call completes or throws.
        /// </summary>
        /// <param name="function">Function to invoke.</param>
        /// <param name="args">Arguments to pass.</param>
        /// <returns>The return tuple.</returns>
        public LuaValue Call(in LuaValue function, LuaValue[] args)
        {
            return CallCore(
                function,
                args == null ? ReadOnlySpan<LuaValue>.Empty : new ReadOnlySpan<LuaValue>(args)
            );
        }

        /// <summary>
        /// Invokes a compiled chunk entry point with a fresh closure context.
        /// </summary>
        /// <param name="entryPointAddress">Instruction pointer for the chunk entry point.</param>
        /// <param name="closureScope">Closure context containing the chunk's environment upvalue.</param>
        /// <returns>The return tuple.</returns>
        internal LuaValue CallChunk(int entryPointAddress, ClosureContext closureScope)
        {
            return CallChunkCore(entryPointAddress, closureScope, hasFunction: false, LuaValue.Nil);
        }

        /// <summary>
        /// Invokes a Lua function with no arguments, running the VM until the call completes or throws.
        /// </summary>
        /// <param name="function">Function to invoke.</param>
        /// <returns>The return tuple.</returns>
        internal LuaValue CallFunctionWithoutArguments(LuaValue function)
        {
            if (function.Type != DataType.Function)
            {
                throw new ArgumentException("Value must be a Lua function.", nameof(function));
            }

            Closure closure = function.Function;
            return CallChunkCore(
                closure.EntryPointByteCodeLocation,
                closure.ClosureContext,
                hasFunction: true,
                function
            );
        }

        internal int AvailableValueStackSlots
        {
            get
            {
                int capacity = _valueStack.MaxCapacity;
                return (capacity > 0 ? capacity : VmStackDefaults.ValueStackMaxCapacity)
                    - _valueStack.Count;
            }
        }

        /// <summary>
        /// Allocates the next process-unique execution-context identity for this processor.
        /// </summary>
        /// <remarks>
        /// Context construction runs on the processor's owning thread, so the block sequence
        /// requires no per-context atomic. The first context lazily reserves a 12-bit block from
        /// a shared 63-bit space; exhausting a block reserves a new block, and exhausting the
        /// space throws instead of setting the sign bit.
        /// </remarks>
        /// <returns>A positive identity whose sign bit is reserved for dynamic execution.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal long NextContextIdentity()
        {
            long identity = _nextContextIdentity + 1;
            if ((identity & ContextIdentityBlockMask) == 0)
            {
                _nextContextIdentity = ReserveContextIdentityBlock();
                identity = _nextContextIdentity + 1;
            }

            _nextContextIdentity = identity;
            return identity;
        }

        private static long ReserveContextIdentityBlock()
        {
            while (true)
            {
                long current = Volatile.Read(ref NextContextIdentityBlock);
                if (current < 0 || current > long.MaxValue - ContextIdentityBlockSize)
                {
                    throw new InvalidOperationException(
                        "Execution context identity space is exhausted."
                    );
                }

                long next = current + ContextIdentityBlockSize;
                if (
                    Interlocked.CompareExchange(ref NextContextIdentityBlock, next, current)
                    == current
                )
                {
                    return current;
                }
            }
        }

        internal Processor ActiveProcessor
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                List<Processor> stack =
                    _parent != null ? _parent._coroutinesStack : _coroutinesStack;
                return stack.Count == 0 ? this : stack[^1];
            }
        }

        private LuaValue CallChunkCore(
            int entryPointAddress,
            ClosureContext closureScope,
            bool hasFunction,
            LuaValue function
        )
        {
            if (closureScope == null)
            {
                throw new ArgumentNullException(nameof(closureScope));
            }

            Processor active = ActiveProcessor;
            if (active != this)
            {
                return active.CallChunkCore(entryPointAddress, closureScope, hasFunction, function);
            }

            bool isOutermostEntry = EnterSynchronousEntry();
            bool entered = false;
            try
            {
                try
                {
                    EnterProcessor(ref entered);
                    ThrowPendingResumeAbort();

                    IDisposable stopwatch = _script.PerformanceStats.Enabled
                        ? _script.PerformanceStats.StartStopwatch(
                            Diagnostics.PerformanceCounter.Execution
                        )
                        : null;

                    bool previousCanYield = _canYield;
                    _canYield = false;

                    try
                    {
                        PushChunkEntryPointStackFrame(
                            entryPointAddress,
                            closureScope,
                            hasFunction,
                            function
                        );
                        LuaValue result = ProcessingLoop(entryPointAddress);
                        CopyBorrowedTupleIfNeeded(ref result);
                        return result;
                    }
                    finally
                    {
                        _canYield = previousCanYield;

                        if (stopwatch != null)
                        {
                            stopwatch.Dispose();
                        }
                    }
                }
                catch (CoroutineSelfCloseException selfCloseException)
                    when (selfCloseException.AbortResume)
                {
                    _pendingResumeAbort = selfCloseException;
                    throw;
                }
                finally
                {
                    if (entered)
                    {
                        LeaveProcessor(leaveSynchronousEntry: true);
                    }
                    else
                    {
                        LeaveSynchronousEntry();
                    }
                }
            }
            catch (InterpreterException ex) when (isOutermostEntry)
            {
                ex.AppendCompatibilityContext(_script);
                throw;
            }
        }

        /// <summary>
        /// Invokes the specified function with caller-owned contiguous arguments.
        /// </summary>
        /// <param name="function">Function to invoke.</param>
        /// <param name="args">Arguments to pass.</param>
        /// <returns>The return tuple.</returns>
        public LuaValue Call(in LuaValue function, ReadOnlySpan<LuaValue> args)
        {
            return CallCore(function, args);
        }

        /// <summary>
        /// Invokes the specified function with one argument.
        /// </summary>
        public LuaValue Call(in LuaValue function, in LuaValue arg)
        {
            CallArguments1 args = default;
            CallArguments1.Init(ref args, arg);
            return CallCore(function, args.AsSpan());
        }

        /// <summary>
        /// Invokes the specified function with two arguments.
        /// </summary>
        public LuaValue Call(in LuaValue function, in LuaValue arg1, in LuaValue arg2)
        {
            CallArguments2 args = default;
            CallArguments2.Init(ref args, arg1, arg2);
            return CallCore(function, args.AsSpan());
        }

        /// <summary>
        /// Invokes the specified function with three arguments.
        /// </summary>
        public LuaValue Call(
            in LuaValue function,
            in LuaValue arg1,
            in LuaValue arg2,
            in LuaValue arg3
        )
        {
            CallArguments3 args = default;
            CallArguments3.Init(ref args, arg1, arg2, arg3);
            return CallCore(function, args.AsSpan());
        }

        /// <summary>
        /// Invokes the specified function with four arguments.
        /// </summary>
        public LuaValue Call(
            in LuaValue function,
            in LuaValue arg1,
            in LuaValue arg2,
            in LuaValue arg3,
            in LuaValue arg4
        )
        {
            CallArguments4 args = default;
            CallArguments4.Init(ref args, arg1, arg2, arg3, arg4);
            return CallCore(function, args.AsSpan());
        }

        /// <summary>
        /// Invokes the specified function with five arguments.
        /// </summary>
        public LuaValue Call(
            in LuaValue function,
            in LuaValue arg1,
            in LuaValue arg2,
            in LuaValue arg3,
            in LuaValue arg4,
            in LuaValue arg5
        )
        {
            CallArguments5 args = default;
            CallArguments5.Init(ref args, arg1, arg2, arg3, arg4, arg5);
            return CallCore(function, args.AsSpan());
        }

        /// <summary>
        /// Invokes the specified function with six arguments.
        /// </summary>
        public LuaValue Call(
            in LuaValue function,
            in LuaValue arg1,
            in LuaValue arg2,
            in LuaValue arg3,
            in LuaValue arg4,
            in LuaValue arg5,
            in LuaValue arg6
        )
        {
            CallArguments6 args = default;
            CallArguments6.Init(ref args, arg1, arg2, arg3, arg4, arg5, arg6);
            return CallCore(function, args.AsSpan());
        }

        /// <summary>
        /// Invokes the specified function with seven arguments.
        /// </summary>
        public LuaValue Call(
            in LuaValue function,
            in LuaValue arg1,
            in LuaValue arg2,
            in LuaValue arg3,
            in LuaValue arg4,
            in LuaValue arg5,
            in LuaValue arg6,
            in LuaValue arg7
        )
        {
            CallArguments7 args = default;
            CallArguments7.Init(ref args, arg1, arg2, arg3, arg4, arg5, arg6, arg7);
            return CallCore(function, args.AsSpan());
        }

        /// <summary>
        /// Invokes a Lua function with one argument from a standard library callback.
        /// </summary>
        internal LuaValue CallLibraryFunction(
            in LuaValue function,
            in LuaValue first,
            bool reuseInstructionBudget = true
        )
        {
            CallArguments1 args = default;
            CallArguments1.Init(ref args, first);
            ReadOnlySpan<LuaValue> span = args.AsSpan();
            return CallCore(
                function,
                span,
                flags: reuseInstructionBudget
                    ? CallCoreFlags.LibraryCall
                    : CallCoreFlags.LibraryBoundary
            );
        }

        /// <summary>
        /// Invokes a Lua function with caller-owned arguments from a standard library callback.
        /// </summary>
        internal LuaValue CallLibraryFunction(
            in LuaValue function,
            ReadOnlySpan<LuaValue> args,
            bool reuseInstructionBudget = true
        )
        {
            return CallCore(
                function,
                args,
                flags: reuseInstructionBudget
                    ? CallCoreFlags.LibraryCall
                    : CallCoreFlags.LibraryBoundary
            );
        }

        /// <summary>
        /// Invokes a Lua function with two arguments from a standard library callback.
        /// </summary>
        internal LuaValue CallLibraryFunction(
            in LuaValue function,
            in LuaValue first,
            in LuaValue second,
            bool reuseInstructionBudget = true
        )
        {
            CallArguments2 args = default;
            CallArguments2.Init(ref args, first, second);
            ReadOnlySpan<LuaValue> span = args.AsSpan();
            return CallCore(
                function,
                span,
                flags: reuseInstructionBudget
                    ? CallCoreFlags.LibraryCall
                    : CallCoreFlags.LibraryBoundary
            );
        }

        /// <summary>
        /// Invokes a Lua function with three arguments from a standard library callback.
        /// </summary>
        internal LuaValue CallLibraryFunction(
            in LuaValue function,
            in LuaValue first,
            in LuaValue second,
            in LuaValue third,
            bool reuseInstructionBudget = true
        )
        {
            CallArguments3 args = default;
            CallArguments3.Init(ref args, first, second, third);
            ReadOnlySpan<LuaValue> span = args.AsSpan();
            return CallCore(
                function,
                span,
                flags: reuseInstructionBudget
                    ? CallCoreFlags.LibraryCall
                    : CallCoreFlags.LibraryBoundary
            );
        }

        /// <summary>
        /// Invokes a Lua function with four arguments from a standard library callback.
        /// </summary>
        internal LuaValue CallLibraryFunction(
            in LuaValue function,
            in LuaValue first,
            in LuaValue second,
            in LuaValue third,
            in LuaValue fourth,
            bool reuseInstructionBudget = true
        )
        {
            CallArguments4 args = default;
            CallArguments4.Init(ref args, first, second, third, fourth);
            ReadOnlySpan<LuaValue> span = args.AsSpan();
            return CallCore(
                function,
                span,
                flags: reuseInstructionBudget
                    ? CallCoreFlags.LibraryCall
                    : CallCoreFlags.LibraryBoundary
            );
        }

        /// <summary>
        /// Enters a synchronous CLR-to-Lua boundary, enforcing the reference-compatible
        /// C-stack ceiling so deep callback re-entry raises a catchable Lua error instead of
        /// exhausting the host stack.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool EnterSynchronousEntry()
        {
            int limit = ErrorHandlerSlotInUse
                ? MaxSynchronousEntryDepth + ErrorHandlerCallbackReserve
                : MaxSynchronousEntryDepth;
            if (SynchronousEntryDepth >= limit)
            {
                ThrowSynchronousEntryStackOverflow();
            }

            bool isOutermost = SynchronousEntryDepth == 0;
            SynchronousEntryDepth++;
            return isOutermost;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ThrowSynchronousEntryStackOverflow()
        {
            throw ScriptRuntimeException.CStackOverflow();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void LeaveSynchronousEntry()
        {
            SynchronousEntryDepth--;
        }

        internal static bool IsOutermostSynchronousEntry => SynchronousEntryDepth == 0;

        /// <summary>
        /// Error message handlers run while the failing nested entry is still at the ceiling.
        /// Reuse that entry's slot once so the handler can run under the reference before-unwind
        /// semantics without allowing further nested handler recursion past the ceiling.
        /// </summary>
        private static bool RelaxSynchronousEntryDepthForErrorHandler()
        {
            if (SynchronousEntryDepth < MaxSynchronousEntryDepth || ErrorHandlerSlotInUse)
            {
                return false;
            }

            ErrorHandlerSlotInUse = true;
            SynchronousEntryDepth--;
            return true;
        }

        private static void RestoreSynchronousEntryDepthAfterErrorHandler(bool relaxed)
        {
            if (relaxed)
            {
                ErrorHandlerSlotInUse = false;
                SynchronousEntryDepth++;
            }
        }

        /// <summary>
        /// Entry options passed to <see cref="CallCore"/> without adding a fifth argument to the
        /// hot call frame. <see cref="LibraryBoundary"/> matches the frame flag bit directly so
        /// entry flags can be formed with one mask on the common path.
        /// </summary>
        private enum CallCoreFlags
        {
            None = 0,
            LibraryBoundary = (int)CallStackItemFlags.LibraryCallEntryBit,
            ReuseInstructionBudget = 16,
            LibraryCall = LibraryBoundary | ReuseInstructionBudget,
        }

        private LuaValue CallCore(
            in LuaValue function,
            ReadOnlySpan<LuaValue> args,
            SourceRef callingSource = null,
            CallCoreFlags flags = CallCoreFlags.None
        )
        {
            Processor active = ActiveProcessor;
            if (active != this)
            {
                return active.CallCore(in function, args, callingSource, flags);
            }

            bool isOutermostEntry = EnterSynchronousEntry();
            bool entered = false;
            try
            {
                try
                {
                    EnterProcessor(ref entered);
                    ThrowPendingResumeAbort();

                    IDisposable stopwatch = _script.PerformanceStats.Enabled
                        ? _script.PerformanceStats.StartStopwatch(
                            Diagnostics.PerformanceCounter.Execution
                        )
                        : null;

                    bool previousCanYield = _canYield;
                    _canYield = false;

                    try
                    {
                        CallStackItemFlags entryFlags =
                            CallStackItemFlagsPresets.CallEntryPoint
                            | ((CallStackItemFlags)flags & CallStackItemFlags.LibraryCallEntryBit);

                        int entrypoint = PushClrToScriptStackFrame(entryFlags, in function, args);
                        if (callingSource != null)
                        {
                            _executionStack.Peek().CallingSourceRef = callingSource;
                        }
                        LuaValue result = ProcessingLoop(
                            entrypoint,
                            (flags & CallCoreFlags.ReuseInstructionBudget) != 0
                        );
                        CopyBorrowedTupleIfNeeded(ref result);
                        return result;
                    }
                    finally
                    {
                        _canYield = previousCanYield;

                        if (stopwatch != null)
                        {
                            stopwatch.Dispose();
                        }
                    }
                }
                catch (CoroutineSelfCloseException selfCloseException)
                    when (selfCloseException.AbortResume
                        && callingSource == null
                        && (flags & CallCoreFlags.ReuseInstructionBudget) == 0
                    )
                {
                    _pendingResumeAbort = selfCloseException;
                    throw;
                }
                finally
                {
                    if (entered)
                    {
                        LeaveProcessor(leaveSynchronousEntry: true);
                    }
                    else
                    {
                        LeaveSynchronousEntry();
                    }
                }
            }
            catch (InterpreterException ex) when (isOutermostEntry)
            {
                ex.AppendCompatibilityContext(_script);
                throw;
            }
        }

        /// <summary>
        /// Rethrows a Lua 5.5 self-close abort that a host callback swallowed. The marker stays
        /// set until the abort reaches the resume boundary or the processor is reset, so a host
        /// boundary that swallows it again cannot let the coroutine continue.
        /// </summary>
        internal void ThrowPendingResumeAbort()
        {
            CoroutineSelfCloseException abort = _pendingResumeAbort;
            if (abort != null)
            {
                throw abort;
            }
        }

        /// <summary>
        /// Pushes the stack frame metadata needed to transition from CLR into Lua code.
        /// </summary>
        /// <param name="Flags">Flags describing the call entry point.</param>
        /// <param name="function">Function being invoked.</param>
        /// <param name="args">Arguments to copy.</param>
        /// <returns>The instruction pointer to start executing.</returns>
        private int PushClrToScriptStackFrame(
            CallStackItemFlags Flags,
            in LuaValue function,
            ReadOnlySpan<LuaValue> args
        )
        {
            return PushClrToScriptStackFrameCore(Flags, in function, args);
        }

        /// <summary>
        /// Pushes a CLR-to-script frame when the function is already at the top of the value stack.
        /// </summary>
        private int PushClrToScriptStackFrame(CallStackItemFlags Flags, ReadOnlySpan<LuaValue> args)
        {
            // This entry setup runs outside the instruction loop's unwind, so a stack overflow thrown here
            // must leave the value stack pristine: a CLR pcall/xpcall target can catch the error, after which
            // orphaned slots would be popped in place of real call args and corrupt later execution.
            // RentCallFrame() checks the execution-stack ceiling before renting, so nothing is ever rented on
            // the overflow path; only the value slots pushed below need rolling back.
            int valueStackBaseline = _valueStack.Count;
            try
            {
                LuaValue function = _valueStack.Peek();
                int argCount = PushAdjustedArguments(args);
                return AttachClrToScriptStackFrame(Flags, in function, argCount);
            }
            catch (ScriptRuntimeException)
            {
                _valueStack.CropAtCount(valueStackBaseline);
                _valueStack.ClearDeadRange();
                throw;
            }
        }

        private int PushClrToScriptStackFrameCore(
            CallStackItemFlags Flags,
            in LuaValue function,
            ReadOnlySpan<LuaValue> args
        )
        {
            int valueStackBaseline = _valueStack.Count;
            try
            {
                function.CopyTo(ref _valueStack.AppendReference()); // func val
                int argCount = PushAdjustedArguments(args);
                return AttachClrToScriptStackFrame(Flags, in function, argCount);
            }
            catch (ScriptRuntimeException)
            {
                _valueStack.CropAtCount(valueStackBaseline);
                _valueStack.ClearDeadRange();
                throw;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int AttachClrToScriptStackFrame(
            CallStackItemFlags Flags,
            in LuaValue function,
            int argCount
        )
        {
            Closure closure = function.Function;
            int entryPoint = closure.EntryPointByteCodeLocation;
            CallStackItem frame = RentCallFrame();
            frame.BasePointer = _valueStack.Count - argCount - 1;
            frame.ArgumentCount = argCount;
            frame.DebugEntryPoint = entryPoint;
            frame.ReturnAddress = -1;
            frame.ClosureScope = closure.ClosureContext;
            frame.FunctionClosure = closure;
            frame.CallingSourceRef = SourceRef.GetClrLocation();
            frame.Flags = Flags | ConsumeCallEntryOrigin();
            _executionStack.Push(frame);
            return entryPoint;
        }

        private void PushChunkEntryPointStackFrame(
            int entryPointAddress,
            ClosureContext closureScope,
            bool hasFunction,
            LuaValue function
        )
        {
            // RET cleanup expects the CLR entry layout: function slot followed by argument count.
            // Stack-level debug/getfenv paths read the frame metadata and closure scope instead.
            // As in PushClrToScriptStackFrame, this runs outside the loop's unwind, so roll the value slots
            // back if a stack overflow is thrown during setup (RentCallFrame never rents on that path).
            int valueStackBaseline = _valueStack.Count;
            try
            {
                _valueStack.Push(LuaValue.Void);

                CallStackItem frame = RentCallFrame();
                frame.BasePointer = _valueStack.Count - 1;
                frame.ArgumentCount = 0;
                frame.DebugEntryPoint = entryPointAddress;
                frame.ReturnAddress = -1;
                frame.ClosureScope = closureScope;
                frame.Function = hasFunction ? function : LuaValue.Nil;
                frame.CallingSourceRef = SourceRef.GetClrLocation();
                frame.Flags = CallStackItemFlagsPresets.CallEntryPoint | ConsumeCallEntryOrigin();
                _executionStack.Push(frame);
            }
            catch (ScriptRuntimeException)
            {
                _valueStack.CropAtCount(valueStackBaseline);
                _valueStack.ClearDeadRange();
                throw;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int PushAdjustedArguments(ReadOnlySpan<LuaValue> args)
        {
            if (args.Length == 0)
            {
                return 0;
            }

            if (args.Length == 1)
            {
                return PushAdjustedTrailingValue(in args[0], 0);
            }

            return PushAdjustedArgumentsGeneral(args);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int PushAdjustedArgumentsGeneral(ReadOnlySpan<LuaValue> args)
        {
            int count = args.Length;
            if (count == 2)
            {
                DataType firstType = args[0].Type;
                DataType secondType = args[1].Type;
                if (
                    firstType != DataType.Tuple
                    && firstType != DataType.Void
                    && secondType != DataType.Tuple
                )
                {
                    if (secondType == DataType.Void)
                    {
                        Span<LuaValue> oneArgPairSlots = _valueStack.AppendUninitialized(1);
                        args[0].CopyTo(ref oneArgPairSlots[0]);
                        return 1;
                    }

                    Span<LuaValue> pairSlots = _valueStack.AppendUninitialized(2);
                    args[0].CopyTo(ref pairSlots[0]);
                    args[1].CopyTo(ref pairSlots[1]);
                    return 2;
                }
            }

            for (int i = 0; i < count - 1; i++)
            {
                _valueStack.Push(args[i].ToScalar());
            }

            return PushAdjustedTrailingValue(in args[count - 1], count - 1);
        }

        private int PushAdjustedTrailingValue(in LuaValue value, int pushedCount)
        {
            DataType type = value.Type;
            if (type == DataType.Void)
            {
                return pushedCount;
            }

            if (type != DataType.Tuple)
            {
                value.CopyTo(ref _valueStack.AppendReference());
                return pushedCount + 1;
            }

            return PushAdjustedTrailingTuple(value.Tuple, pushedCount);
        }

        private int PushAdjustedTrailingTuple(LuaValue[] tuple, int pushedCount)
        {
            int tupleLength = tuple.Length;
            if (tupleLength == 0)
            {
                return pushedCount;
            }

            for (int i = 0; i < tupleLength - 1; i++)
            {
                _valueStack.Push(tuple[i].ToScalar());
                pushedCount++;
            }

            return PushAdjustedTrailingValue(in tuple[tupleLength - 1], pushedCount);
        }

        private int _executionNesting;
        private int _callFrameCacheHolds;

        /// <summary>
        /// Releases value-stack slots that earlier call returns left dead above the head.
        /// Host callbacks can run GC and observe weak references, so the dead references must not
        /// stay reachable across a CLR callback invocation.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void ReleaseDeferredValueStackSlots()
        {
            if (_valueStack.HasDeferredClear)
            {
                _valueStack.ClearDeadRange();
            }
        }

        /// <summary>
        /// Unwinds processor bookkeeping and signals debugger listeners when execution ends.
        /// </summary>
        private void LeaveProcessor(bool leaveSynchronousEntry)
        {
            _executionNesting -= 1;
            bool outermostLeave = _executionNesting == 0;

            try
            {
                if (_parent != null)
                {
                    _parent._coroutinesStack.RemoveAt(_parent._coroutinesStack.Count - 1);
                }

                if (
                    outermostLeave
                    && _debug != null
                    && _debug.DebuggerEnabled
                    && _debug.DebuggerAttached != null
                )
                {
                    ReleaseDeferredValueStackSlots();
                    _debug.DebuggerAttached.SignalExecutionEnded();
                }
            }
            finally
            {
                if (leaveSynchronousEntry)
                {
                    LeaveSynchronousEntry();
                }

                if (outermostLeave && _parent == null)
                {
                    // The VM crops dead temporaries on every call return without clearing them.
                    // Release the whole dead region once per outermost execution so references
                    // cannot outlive the host call.
                    _valueStack.ClearDeadRange();
                    if (_valueStack.Count == 0 && _borrowedTupleBuffers != null)
                    {
                        ClearBorrowedTupleBuffers();
                    }
                }
                else if (!outermostLeave)
                {
                    // A nested CLR-to-Lua call returns to host code (a callback or an
                    // environment hook) while the outer execution stays active. Release the
                    // crop tail before control returns to that host caller.
                    _valueStack.ClearDeadRange();
                }
                else if (
                    leaveSynchronousEntry
                    && _parent != null
                    && _state != CoroutineState.Running
                )
                {
                    // A suspended or dead coroutine is not covered by the main processor's
                    // execution boundary, and either state can outlive the host call. Release
                    // the temporaries its calls cropped before it can sit idle.
                    _valueStack.ClearDeadRange();
                    if (_state == CoroutineState.Dead)
                    {
                        // Finished coroutine handles can stay reachable in game code; return spare
                        // frames to the shared pool instead of retaining them on a dead processor.
                        DrainHeldCallFrameCache();
                    }
                }

                // A host debugger can re-enter from SignalExecutionEnded after _executionNesting
                // reached zero, so the cache and thread ownership follow their own entry count
                // and are released only by the last leave.
                _callFrameCacheHolds -= 1;
                if (_callFrameCacheHolds == 0)
                {
                    ReleaseCallFrameCache();
                }
            }
        }

        private void LeaveProcessor()
        {
            LeaveProcessor(leaveSynchronousEntry: false);
        }

        /// <summary>
        /// Gets whether the calling thread may access this processor's stacks. Unguarded host
        /// entry paths use this best-effort check to avoid writing a processor another thread owns.
        /// </summary>
        internal bool IsOwnedByCurrentThread()
        {
            int owner = DecodeExecutionOwner(Volatile.Read(ref _executionState));
            return owner != -1 && owner == GetThreadId();
        }

        /// <summary>
        /// Gets whether another thread currently owns this processor's execution state.
        /// </summary>
        internal bool IsActiveOnAnotherThread()
        {
            int owner = DecodeExecutionOwner(Volatile.Read(ref _executionState));
            return owner != -1 && owner != GetThreadId();
        }

        /// <summary>
        /// Claims an idle processor's execution state for short host-side work that must exclude
        /// new script entries. Returns <c>false</c> when the processor is already active.
        /// </summary>
        internal bool TryBeginExclusiveIdle()
        {
            return Interlocked.CompareExchange(
                    ref _executionState,
                    ExecutionStateTrimming,
                    ExecutionStateIdle
                ) == ExecutionStateIdle;
        }

        /// <summary>
        /// Releases an idle claim acquired by <see cref="TryBeginExclusiveIdle"/>.
        /// </summary>
        internal void EndExclusiveIdle()
        {
            Interlocked.CompareExchange(
                ref _executionState,
                ExecutionStateIdle,
                ExecutionStateTrimming
            );
        }

        /// <summary>
        /// Gets the managed thread identifier used by processor ownership and frame-cache checks.
        /// </summary>
        private static int GetThreadId()
        {
            return Environment.CurrentManagedThreadId;
        }

        private static long EncodeExecutionOwner(int threadId)
        {
            return threadId < 0 ? 0L : (uint)threadId + 1u;
        }

        private static int DecodeExecutionOwner(long executionState)
        {
            uint ownerToken = (uint)executionState;
            return ownerToken == 0u ? -1 : (int)(ownerToken - 1u);
        }

        /// <summary>
        /// Validates thread affinity and records nested execution entry. Callers invoke it inside
        /// the <c>try</c> whose <c>finally</c> calls <see cref="LeaveProcessor"/> only when
        /// <paramref name="entered"/> is set, like <c>Monitor.Enter(object, ref bool)</c>.
        /// </summary>
        /// <param name="entered">Set to <c>true</c> in the same <c>finally</c> block that claims
        /// the processor, so a thread abort (Unity Mono) cannot separate the claim from the
        /// caller's knowledge of it.</param>
        /// <exception cref="InvalidOperationException">Thrown, with nothing claimed, when another
        /// thread owns the processor and thread checks are enabled.</exception>
        private void EnterProcessor(ref bool entered)
        {
            int threadId = GetThreadId();
            long ownerToken = EncodeExecutionOwner(threadId);
            long desired = ExecutionStateExecuting | ownerToken;
            int previousOwner = -1;

            try { }
            finally
            {
                bool reentrant = false;
                if (_callFrameCacheHolds > 0)
                {
                    long currentState = Volatile.Read(ref _executionState);
                    reentrant =
                        (currentState & ExecutionOwnerMask) == ownerToken
                        && (currentState & ExecutionCacheStateMask) == ExecutionStateExecuting;
                }

                if (reentrant)
                {
                    _callFrameCacheHolds += 1;
                    _executionNesting += 1;
                    if (_parent != null)
                    {
                        _parent._coroutinesStack.Add(this);
                    }

                    entered = true;
                }
                else
                {
                    long priorState = Interlocked.CompareExchange(
                        ref _executionState,
                        desired,
                        ExecutionStateIdle
                    );
                    if (priorState == ExecutionStateIdle)
                    {
                        _callFrameCacheHolds += 1;
                        _executionNesting += 1;
                        if (_parent != null)
                        {
                            _parent._coroutinesStack.Add(this);
                        }

                        entered = true;
                    }
                    else
                    {
                        previousOwner = EnterProcessorNonIdle(
                            ownerToken,
                            desired,
                            priorState,
                            ref entered
                        );
                    }
                }
            }

            if (!entered)
            {
                string msg = string.Format(
                    CultureInfo.InvariantCulture,
                    "Cannot enter the same NovaSharp processor from two different threads : {0} and {1}",
                    previousOwner,
                    threadId
                );
                throw new InvalidOperationException(msg);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int EnterProcessorNonIdle(
            long ownerToken,
            long desired,
            long priorState,
            ref bool entered
        )
        {
            int previousOwner = -1;
            try { }
            finally
            {
                bool allowed = false;
                if (_script.Options.CheckThreadAccess)
                {
                    long state = priorState;
                    if ((state & ExecutionCacheStateMask) == ExecutionStateTrimming)
                    {
                        state = ClaimExecutionStateWhileTrimming(desired);
                    }

                    if (
                        (state & ExecutionOwnerMask) == ownerToken
                        && (state & ExecutionCacheStateMask) == ExecutionStateExecuting
                    )
                    {
                        allowed = true;
                    }
                    else
                    {
                        previousOwner = DecodeExecutionOwner(state);
                    }
                }
                else
                {
                    ClaimExecutionStateWithoutThreadChecks(ownerToken);
                    allowed = true;
                }

                if (allowed)
                {
                    _callFrameCacheHolds += 1;
                    _executionNesting += 1;
                    if (_parent != null)
                    {
                        _parent._coroutinesStack.Add(this);
                    }

                    entered = true;
                }
            }

            return previousOwner;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private long ClaimExecutionStateWhileTrimming(long desired)
        {
            SpinWait spinner = default;
            while (true)
            {
                spinner.SpinOnce();
                long priorState = Interlocked.CompareExchange(
                    ref _executionState,
                    desired,
                    ExecutionStateIdle
                );
                if (priorState == ExecutionStateIdle)
                {
                    return desired;
                }

                if ((priorState & ExecutionCacheStateMask) != ExecutionStateTrimming)
                {
                    return priorState;
                }
            }
        }

        private void ClaimExecutionStateWithoutThreadChecks(long ownerToken)
        {
            long desired = ExecutionStateExecuting | ownerToken;
            SpinWait spinner = default;
            while (true)
            {
                long priorState = Volatile.Read(ref _executionState);
                if ((priorState & ExecutionCacheStateMask) == ExecutionStateTrimming)
                {
                    spinner.SpinOnce();
                    continue;
                }

                if (
                    Interlocked.CompareExchange(ref _executionState, desired, priorState)
                    == priorState
                )
                {
                    return;
                }
            }
        }

        /// <summary>
        /// Gets the source location where the current coroutine last yielded.
        /// </summary>
        internal SourceRef GetCoroutineSuspendedLocation()
        {
            return GetCurrentSourceRef(_savedInstructionPtr);
        }

        /// <summary>
        /// Forces the coroutine state (test-only helper).
        /// </summary>
        internal void ForceStateForTests(CoroutineState state)
        {
            _state = state;
        }

        /// <summary>
        /// Pushes a synthetic call stack frame to aid debugger/tests.
        /// </summary>
        /// <param name="frame">Frame to inject.</param>
        internal void PushCallStackFrameForTests(CallStackItem frame)
        {
            if (frame == null)
            {
                throw new ArgumentNullException(nameof(frame));
            }

            _executionStack.Push(frame);
        }

        /// <summary>
        /// Clears the execution stack, restoring an idle processor (test-only helper).
        /// </summary>
        internal void ClearCallStackForTests()
        {
            while (_executionStack.Count > 0)
            {
                ReturnCallFrame(_executionStack.Pop());
            }

            TrimRetainedCallFrames();
        }
    }
}
