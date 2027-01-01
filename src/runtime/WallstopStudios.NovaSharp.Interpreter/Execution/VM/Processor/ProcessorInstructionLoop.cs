namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
    using System.Collections.Generic;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using System.Threading;
    using global::NovaSharp;
    using Cysharp.Text;
    using Debugging;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Execution.Scopes;
    using WallstopStudios.NovaSharp.Interpreter.Interop;
    using WallstopStudios.NovaSharp.Interpreter.Interop.PredefinedUserData;
    using WallstopStudios.NovaSharp.Interpreter.Sandboxing;
    using WallstopStudios.NovaSharp.Interpreter.Utilities;

    /// <content>
    /// Hosts the VM instruction loop and per-opcode execution helpers.
    /// </content>
    internal sealed partial class Processor
    {
        private const int YieldSpecialTrap = -99;
        private const CallStackItemFlags OperatorCallFlags =
            CallStackItemFlags.SingleOperatorResult | CallStackItemFlags.Lua51OperatorYieldBoundary;

        /// <summary>
        /// Frame flags that survive a tail-call frame reuse. Entry-point markers delimit a CLR or
        /// coroutine boundary, so error unwinding must still stop there after the frame is reused
        /// for a tail call.
        /// </summary>
        private const CallStackItemFlags TailCallReuseFlags =
            OperatorCallFlags
            | CallStackItemFlags.EntryPoint
            | CallStackItemFlags.ResumeEntryPointBit
            | CallStackItemFlags.CallEntryPointBit
            | CallStackItemFlags.LibraryCallEntryBit
            | CallStackItemFlags.VmCloseCallEntryBit
            | CallStackItemFlags.CannotYield;

        private static readonly LuaValue ReplayCloseResult = LuaValue.NewCallbackView(
            static (in CallbackArgumentsView args) => args[0]
        );
        private SandboxInstructionBudget _sandboxInstructionBudget;

        private struct SandboxInstructionBudget
        {
            public SandboxInstructionBudget(SandboxOptions options, long limit)
            {
                Options = options;
                Limit = limit;
                Executed = 0;
            }

            public SandboxOptions Options { get; }
            public long Limit { get; }
            public long Executed { get; set; }
        }

        private readonly struct TailCallFrameReuseState
        {
            public TailCallFrameReuseState(
                int returnAddress,
                CallbackFunction errorHandler,
                CallbackFunction continuation,
                LuaValue errorHandlerBeforeUnwind,
                bool hasErrorHandlerBeforeUnwind,
                CallStackItemFlags returnFlags,
                bool discardResult
            )
            {
                ReturnAddress = returnAddress;
                ErrorHandler = errorHandler;
                Continuation = continuation;
                ErrorHandlerBeforeUnwind = errorHandlerBeforeUnwind;
                HasErrorHandlerBeforeUnwind = hasErrorHandlerBeforeUnwind;
                ReturnFlags = returnFlags;
                DiscardResult = discardResult;
            }

            public int ReturnAddress { get; }

            public CallbackFunction ErrorHandler { get; }

            public CallbackFunction Continuation { get; }

            public LuaValue ErrorHandlerBeforeUnwind { get; }

            public bool HasErrorHandlerBeforeUnwind { get; }

            public CallStackItemFlags ReturnFlags { get; }

            /// <summary>Gets whether the call result must be discarded.</summary>
            public bool DiscardResult { get; }
        }

        /// <summary>
        /// Gets or sets how many instructions the VM may execute before automatically yielding.
        /// </summary>
        internal long AutoYieldCounter { get; set; }

        internal bool HasActiveSandboxInstructionBudget => _sandboxInstructionBudget.Limit > 0;

        internal NativeInstructionBudgetScope EnterNativeInstructionBudget()
        {
            if (_sandboxInstructionBudget.Options != null)
            {
                return default;
            }

            SandboxOptions sandbox = _script.Options.Sandbox;
            long limit = sandbox.MaxInstructions;
            if (limit == 0)
            {
                return default;
            }

            _sandboxInstructionBudget = new SandboxInstructionBudget(sandbox, limit);
            return new NativeInstructionBudgetScope(this);
        }

        internal readonly struct NativeInstructionBudgetScope : IDisposable
        {
            private readonly Processor _processor;

            internal NativeInstructionBudgetScope(Processor processor)
            {
                _processor = processor;
            }

            public void Dispose()
            {
                if (_processor != null)
                {
                    _processor._sandboxInstructionBudget = default;
                }
            }
        }

        internal bool ChargeSandboxInstruction()
        {
            if (++_sandboxInstructionBudget.Executed <= _sandboxInstructionBudget.Limit)
            {
                return false;
            }

            RenewSandboxInstructionBudget();
            return true;
        }

        private void RenewSandboxInstructionBudget()
        {
            SandboxInstructionBudget exhausted = _sandboxInstructionBudget;
            Func<Script, long, bool> callback = exhausted.Options.OnInstructionLimitExceeded;
            bool renewed = false;
            if (callback != null && !_script.IsRenewingSandboxInstructionBudget)
            {
                // Give host renewal work a fresh allowance without recursively calling the host.
                _sandboxInstructionBudget.Executed = 0;
                _script.IsRenewingSandboxInstructionBudget = true;
                try
                {
                    ReleaseDeferredValueStackSlots();
                    renewed = callback(_script, exhausted.Executed);
                }
                finally
                {
                    _sandboxInstructionBudget = exhausted;
                    _script.IsRenewingSandboxInstructionBudget = false;
                }
            }

            if (!renewed)
            {
                throw new SandboxViolationException(
                    SandboxViolationType.InstructionLimitExceeded,
                    exhausted.Limit,
                    exhausted.Executed
                );
            }

            _sandboxInstructionBudget.Executed = 0;
        }

        private LuaValue ProcessingLoop(int instructionPtr, bool reuseInstructionBudget = false)
        {
            _code.PrepareForExecution();
            SandboxOptions sandbox = _script.Options.Sandbox;
            if (
                sandbox.MaxInstructions == 0
                && !HasActiveSandboxInstructionBudget
                && AutoYieldCounter <= 0
                && !sandbox.HasMemoryLimit
                && _debug.DebuggerAttached == null
            )
            {
                InstructionStore code = _code;
                while (true)
                {
                    bool switchToInstrumented;
                    try
                    {
                        LuaValue plainResult = RunPlainDispatchLoop(
                            ref instructionPtr,
                            code,
                            out switchToInstrumented
                        );

                        if (!switchToInstrumented)
                        {
                            return plainResult;
                        }
                    }
                    catch (InterpreterException ex)
                    {
                        if (HandleInterpreterException(ref instructionPtr, ex))
                        {
                            continue;
                        }

                        ex.Rethrow();
                        throw;
                    }

                    // A same-thread host callback attached a debugger. Hand off outside the
                    // enclosing try/catch so the instrumented loop owns its own unwind handling
                    // and does not report the same exception twice. The plain path's original
                    // budget settings stay in effect.
                    return ProcessingLoopAfterDebuggerAttached(instructionPtr, sandbox);
                }
            }

            return ProcessingLoopSlow(instructionPtr, reuseInstructionBudget, sandbox);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue ProcessingLoopSlow(
            int instructionPtr,
            bool reuseInstructionBudget,
            SandboxOptions sandbox
        )
        {
            // A synchronous library callback is part of the active execution entry.
            if (reuseInstructionBudget && HasActiveSandboxInstructionBudget)
            {
                return ProcessingLoopCore(
                    instructionPtr,
                    sandbox,
                    hasSandboxInstructionLimit: true
                );
            }

            long instructionLimit = sandbox.MaxInstructions;
            if (instructionLimit == 0 && !HasActiveSandboxInstructionBudget)
            {
                return ProcessingLoopCore(
                    instructionPtr,
                    sandbox,
                    hasSandboxInstructionLimit: false
                );
            }

            // Nested VM entries retain their existing independent budget and restore the caller's
            // count when they return, including when a native callback reenters Lua.
            SandboxInstructionBudget previousBudget = _sandboxInstructionBudget;
            _sandboxInstructionBudget = new SandboxInstructionBudget(sandbox, instructionLimit);
            try
            {
                return ProcessingLoopCore(instructionPtr, sandbox, instructionLimit > 0);
            }
            finally
            {
                _sandboxInstructionBudget = previousBudget;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue ProcessingLoopAfterDebuggerAttached(
            int instructionPtr,
            SandboxOptions sandbox
        )
        {
            long executedInstructions = 0;
            AllocationTracker allocationTracker = _script.AllocationTracker;
            InstructionStore code = _code;

            while (true)
            {
                try
                {
                    return RunInstrumentedDispatchLoop(
                        ref instructionPtr,
                        code,
                        sandbox,
                        canAutoYield: false,
                        trackInstructionBudget: false,
                        hasSandboxInstructionLimit: false,
                        hasSandboxMemoryLimit: false,
                        sandboxMaxMemoryBytes: 0,
                        allocationTracker,
                        ref executedInstructions
                    );
                }
                catch (InterpreterException ex)
                {
                    if (!HandleInterpreterException(ref instructionPtr, ex))
                    {
                        ex.Rethrow();
                        throw;
                    }
                }
            }
        }

        private LuaValue ProcessingLoopCore(
            int instructionPtr,
            SandboxOptions sandbox,
            bool hasSandboxInstructionLimit
        )
        {
            // This is the main loop of the processor, has a weird control flow and needs to be as fast as possible.
            // This sentence is just a convoluted way to say "don't complain about gotos".

            long executedInstructions = 0;
            bool canAutoYield =
                (AutoYieldCounter > 0) && _canYield && (State != CoroutineState.Main);
            bool hasSandboxMemoryLimit = sandbox.HasMemoryLimit;
            bool trackInstructionBudget =
                canAutoYield || hasSandboxInstructionLimit || hasSandboxMemoryLimit;
            long sandboxMaxMemoryBytes = sandbox.MaxMemoryBytes;
            AllocationTracker allocationTracker = _script.AllocationTracker;
            InstructionStore code = _code;

            // The instruction budget is fixed for one VM entry; nested entries (native
            // callbacks, coroutines) re-evaluate it. The plain loop re-checks the
            // debugger at each dispatch boundary so a same-thread host callback can
            // hand off to the instrumented loop.
            bool instrumented = trackInstructionBudget || _debug.DebuggerAttached != null;

            repeat_execution:

            try
            {
                if (instrumented)
                {
                    return RunInstrumentedDispatchLoop(
                        ref instructionPtr,
                        code,
                        sandbox,
                        canAutoYield,
                        trackInstructionBudget,
                        hasSandboxInstructionLimit,
                        hasSandboxMemoryLimit,
                        sandboxMaxMemoryBytes,
                        allocationTracker,
                        ref executedInstructions
                    );
                }

                LuaValue plainResult = RunPlainDispatchLoop(
                    ref instructionPtr,
                    code,
                    out bool switchToInstrumented
                );

                if (!switchToInstrumented)
                {
                    return plainResult;
                }

                // A same-thread host callback attached a debugger. Re-enter at the
                // next instruction with per-instruction debugger visits enabled.
                instrumented = true;
                goto repeat_execution;
            }
            catch (InterpreterException ex)
            {
                if (HandleInterpreterException(ref instructionPtr, ex))
                {
                    goto repeat_execution;
                }

                ex.Rethrow();
                throw;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool HandleInterpreterException(ref int instructionPtr, InterpreterException ex)
        {
            FillDebugData(ex, instructionPtr);

            if (!(ex is ScriptRuntimeException exception))
            {
                return false;
            }

            if (_debug.DebuggerAttached != null)
            {
                ReleaseDeferredValueStackSlots();
                if (_debug.DebuggerAttached.SignalRuntimeException(exception))
                {
                    if (instructionPtr >= 0 && instructionPtr < _rootChunk.Code.Count)
                    {
                        ListenDebugger(_rootChunk.Code[instructionPtr], instructionPtr);
                    }
                }
            }

            DecorateNearestErrorHandlerBeforeUnwind(exception, instructionPtr);

            if (ShouldDeferCoroutineClose())
            {
                return false;
            }

            LuaCompatibilityVersion errorVersion = LuaVersionDefaults.Resolve(
                _script.CompatibilityVersion
            );
            ScriptRuntimeException activeException = exception;
            while (_executionStack.Count > 0)
            {
                if (
                    _isClosingCoroutine
                    && _closeUnwindBoundaryDepth >= 0
                    && _executionStack.Count <= _closeUnwindBoundaryDepth
                )
                {
                    break;
                }

                CallStackItem csi = PopToBasePointer();
                bool returnedToPool = false;

                try
                {
                    LuaValue closeError = activeException.GetCaughtErrorObject(errorVersion);
                    try
                    {
                        CloseAllPendingBlocks(
                            csi,
                            closeError,
                            instructionPtr,
                            decorateCloseErrorsBeforeUnwind: true
                        );
                    }
                    catch (ScriptRuntimeException closeException)
                    {
                        activeException = closeException;
                    }

                    if (csi.ErrorHandler != null)
                    {
                        instructionPtr = csi.ReturnAddress;

                        if (csi.ClrFunction != null && !csi.CallInputsConsumed)
                        {
                            // CLR frames keep their function and argument inputs on the value
                            // stack until the callback returns normally. An error handler resumes
                            // at the call site, so consume those inputs now to mirror that path.
                            _valueStack.RemoveLastDeferred(csi.ArgumentCount + 1);
                        }

                        CallbackFunction errorHandler = csi.ErrorHandler;
                        SourceRef sourceRef = GetCurrentSourceRef(instructionPtr);
                        CallStackItemFlags returnFlags = csi.Flags;
                        ReturnCallFrame(csi);
                        returnedToPool = true;

                        // Use pooled array for error handler invocation
                        using (
                            PooledResource<LuaValue[]> pooled = DynValueArrayPool.Get(
                                1,
                                out LuaValue[] cbargs
                            )
                        )
                        {
                            cbargs[0] = activeException.GetCaughtErrorObject(errorVersion);
                            ReleaseDeferredValueStackSlots();

                            LuaValue handled = errorHandler.Invoke(
                                new ScriptExecutionContext(this, errorHandler, sourceRef),
                                cbargs
                            );

                            _valueStack.Push(AdjustCallResult(handled, returnFlags));
                        }

                        return true;
                    }

                    if ((csi.Flags & CallStackItemFlags.EntryPoint) != 0)
                    {
                        activeException.Rethrow();
                        return false;
                    }
                }
                finally
                {
                    if (!returnedToPool)
                    {
                        ReturnCallFrame(csi);
                    }
                }
            }

            activeException.Rethrow();
            return false;
        }

        private LuaValue RunPlainDispatchLoop(
            ref int instructionPtr,
            InstructionStore code,
            out bool switchToInstrumented
        )
        {
            // Dispatch-only variant: no debugger is attached and no sandbox/auto-yield
            // accounting is active, so the per-instruction instrumentation is absent.
            // A same-thread host callback can still attach a debugger; re-check at each
            // dispatch boundary and hand off to the instrumented loop when that happens.
            // This switch must stay semantically identical to the instrumented loop;
            // normal execution exercises this path and sandbox/debugger tests cover the
            // instrumented one.
            switchToInstrumented = false;
            ReadOnlySpan<Instruction> flatSpan = code.GetExecutionSpan();
            // The top frame is cached for the hot local/loop/argument handlers so they avoid a
            // bounds-checked execution-stack peek per operand. Entry sets it on Meta/BeginFn,
            // returns refresh it to the caller frame, and host/re-entered entries start with the
            // already-pushed entry frame on top.
            CallStackItem currentFrame = _executionStack.Peek();

            while (true)
            {
                if (_debug.DebuggerAttached != null)
                {
                    switchToInstrumented = true;
                    return LuaValue.Nil;
                }

                ref readonly Instruction i = ref FetchExecutable(
                    code,
                    instructionPtr,
                    ref flatSpan
                );

                ++instructionPtr;

                switch (i.OpCode)
                {
                    case OpCode.Nop:
                    case OpCode.Debug:
                        break;
                    case OpCode.Meta:
                        // Every closure call enters at its Meta instruction, which only
                        // carries reflection/debug metadata for the function that follows.
                        // Enter the function in the same dispatch when nothing needs to
                        // observe the separate instruction.
                        if (
                            (uint)instructionPtr < (uint)code.Count
                            && code.GetExecutable(instructionPtr).OpCode == OpCode.BeginFn
                        )
                        {
                            // Advance before entry so a failure reports the BeginFn line,
                            // matching the separate dispatch.
                            ++instructionPtr;
                            ref readonly Instruction begin = ref code.GetExecutable(
                                instructionPtr - 1
                            );
                            currentFrame = _executionStack.Peek();
                            instructionPtr = ExecBeginFnAndFusedArgs(
                                in begin,
                                instructionPtr,
                                code,
                                trackInstructionBudget: false,
                                currentFrame
                            );
                        }

                        break;
                    case OpCode.Pop:
                        _valueStack.RemoveLastDeferred(i.NumVal);
                        break;
                    case OpCode.Copy:
                        ExecCopy(i);
                        break;
                    case OpCode.Swap:
                        ExecSwap(i);
                        break;
                    case OpCode.Literal:
                        if (i.HasValue)
                        {
                            code.GetValueReferenceAt(i.ValueIndex)
                                .CopyTo(ref _valueStack.AppendReference());
                        }
                        else
                        {
                            _valueStack.Push(LuaValue.Nil);
                        }

                        break;
                    case OpCode.AddLiteral:
                        instructionPtr = ExecBinaryLiteralAdd(in i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.SubLiteral:
                        instructionPtr = ExecBinaryLiteralSub(in i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.MulLiteral:
                        instructionPtr = ExecBinaryLiteralMul(in i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.DivLiteral:
                        instructionPtr = ExecBinaryLiteralDiv(in i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.ModLiteral:
                        instructionPtr = ExecBinaryLiteralMod(in i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.FloorDivLiteral:
                        instructionPtr = ExecBinaryLiteralFloorDiv(in i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.PowerLiteral:
                        instructionPtr = ExecBinaryLiteralPower(in i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.EqLiteral:
                        instructionPtr = ExecBinaryLiteralEqPlain(in i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.LessLiteral:
                        instructionPtr = ExecBinaryLiteralLessPlain(in i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.LessEqLiteral:
                        instructionPtr = ExecBinaryLiteralLessEqPlain(in i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Add:
                        instructionPtr = ExecAdd(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Concat:
                        instructionPtr = ExecConcat(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Neg:
                        instructionPtr = ExecNeg(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Sub:
                        instructionPtr = ExecSub(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Mul:
                        instructionPtr = ExecMul(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Div:
                        instructionPtr = ExecDiv(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Mod:
                        instructionPtr = ExecMod(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.FloorDiv:
                        instructionPtr = ExecFloorDiv(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Power:
                        instructionPtr = ExecPower(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.BitAnd:
                        instructionPtr = ExecBitAnd(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.BitOr:
                        instructionPtr = ExecBitOr(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.BitXor:
                        instructionPtr = ExecBitXor(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Eq:
                        instructionPtr = ExecEqPlain(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.LessEq:
                        instructionPtr = ExecLessEqPlain(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Less:
                        instructionPtr = ExecLessPlain(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Len:
                        instructionPtr = ExecLen(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.BitNot:
                        instructionPtr = ExecBitNot(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Call:
                        if (IsTailCallReturnSite(instructionPtr))
                        {
                            instructionPtr = InternalExecTailCall(
                                i.NumVal,
                                instructionPtr,
                                false,
                                i.Name
                            );
                        }
                        else
                        {
                            instructionPtr = InternalExecCallLuaNoTail(
                                i.NumVal,
                                instructionPtr,
                                i.Name,
                                i.SourceCodeRef
                            );
                        }

                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        if (instructionPtr < 0 && instructionPtr != YieldSpecialTrap)
                        {
                            goto return_to_native_code;
                        }

                        break;
                    case OpCode.ThisCall:
                        instructionPtr = InternalExecTailCall(
                            i.NumVal,
                            instructionPtr,
                            true,
                            i.Name
                        );
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        if (instructionPtr < 0 && instructionPtr != YieldSpecialTrap)
                        {
                            goto return_to_native_code;
                        }

                        break;
                    case OpCode.Scalar:
                        if (_valueStack.PeekReference().Type is DataType.Tuple or DataType.Void)
                        {
                            ScalarizeTopSlow();
                        }

                        break;
                    case OpCode.Not:
                        ExecNot(i);
                        break;
                    case OpCode.ShiftLeft:
                        instructionPtr = ExecShiftLeft(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.ShiftRight:
                        instructionPtr = ExecShiftRight(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.CNot:
                        ExecCNot(i);
                        break;
                    case OpCode.JfOrPop:
                    case OpCode.JtOrPop:
                        instructionPtr = ExecShortCircuitingOperator(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.JNil:
                        {
                            ref LuaValue jnilValue = ref _valueStack.PeekReference();
                            DataType jnilType = jnilValue.Type;
                            if (jnilType is DataType.Tuple or DataType.Void)
                            {
                                if (PopScalarIsNil())
                                {
                                    instructionPtr = i.NumVal;
                                }
                            }
                            else
                            {
                                _valueStack.RemoveLastDeferred(1);
                                if (jnilType == DataType.Nil)
                                {
                                    instructionPtr = i.NumVal;
                                }
                            }
                        }
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Jf:
                        // Truthiness cannot invoke a metamethod or yield, so test inline.
                        {
                            ref LuaValue jfValue = ref _valueStack.PeekReference();
                            bool truthy;
                            if (jfValue.Type is DataType.Tuple or DataType.Void)
                            {
                                truthy = PopScalarTruthy();
                            }
                            else
                            {
                                truthy = LuaValue.CastToBool(in jfValue);
                                _valueStack.RemoveLastDeferred(1);
                            }

                            if (!truthy)
                            {
                                instructionPtr = i.NumVal;
                            }
                        }

                        break;
                    case OpCode.Jump:
                        instructionPtr = i.NumVal;
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.MkTuple:
                        ExecMkTuple(i);
                        break;
                    case OpCode.Enter:
                        ExecEnter(i, instructionPtr);
                        break;
                    case OpCode.Leave:
                        ExecLeave(i, instructionPtr);
                        break;
                    case OpCode.Exit:
                        ExecExit(i, instructionPtr);
                        break;
                    case OpCode.Clean:
                        CleanBlockData(i, instructionPtr);
                        break;
                    case OpCode.Closure:
                        ExecClosure(i);
                        break;
                    case OpCode.BeginFn:
                        currentFrame = _executionStack.Peek();
                        instructionPtr = ExecBeginFnAndFusedArgsOutOfLine(
                            in i,
                            instructionPtr,
                            code,
                            trackInstructionBudget: false,
                            currentFrame
                        );
                        break;
                    case OpCode.ToBool:
                        ExecuteToBool();
                        break;
                    case OpCode.Args:
                        ExecArgsOutOfLine(i, currentFrame);
                        break;
                    case OpCode.Ret:
                        {
                            CallStackItem returnFrame = currentFrame;
                            if (TryFastReturn(i, out int fastReturnPoint, returnFrame))
                            {
                                if (fastReturnPoint < 0)
                                {
                                    currentFrame = null;
                                    goto return_to_native_code;
                                }

                                currentFrame = _executionStack.Peek();
                                instructionPtr = fastReturnPoint;
                                continue;
                            }

                            instructionPtr = ExecRet(i, instructionPtr, returnFrame);
                            if (instructionPtr == YieldSpecialTrap)
                            {
                                currentFrame =
                                    _executionStack.Count > 0 ? _executionStack.Peek() : null;
                                goto yield_to_calling_coroutine;
                            }

                            if (instructionPtr < 0)
                            {
                                currentFrame = null;
                                goto return_to_native_code;
                            }

                            currentFrame = _executionStack.Peek();
                        }

                        break;
                    case OpCode.ForLoop:
                        instructionPtr = ExecForLoop(i, instructionPtr, currentFrame);
                        break;
                    case OpCode.ForPrep:
                        instructionPtr = ExecForPrep(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.NewTable:
                        ExecNewTable(i);
                        break;
                    case OpCode.IterPrep:
                        ExecIterPrep(i);
                        break;
                    case OpCode.IterCall:
                        instructionPtr = ExecIterCall(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.IterLoop:
                        instructionPtr = ExecIterLoop(i, instructionPtr);
                        break;
                    case OpCode.Local:
                        {
                            ValueSlot[] scope = currentFrame.LocalScope;
                            int index = i.Symbol.IndexValue;
                            scope[index].CopyValueTo(ref _valueStack.AppendReference());
                        }
                        break;
                    case OpCode.UpValue:
                        ExecLoadUpvalue(i, currentFrame);
                        break;
                    case OpCode.StoreUpv:
                        ExecStoreUpv(i, currentFrame);
                        break;
                    case OpCode.StoreLcl:
                        ExecStoreLcl(i, currentFrame);
                        break;
                    case OpCode.StoreLclPop:
                        ExecStoreLcl(i, currentFrame);
                        _valueStack.RemoveLastDeferred(1);
                        break;
                    case OpCode.TblInitN:
                        ExecTblInitN(i);
                        break;
                    case OpCode.TblInitI:
                        ExecTblInitI(i);
                        break;
                    case OpCode.Index:
                        instructionPtr =
                            i.Symbol != null ? ExecIndexLocal(in i, instructionPtr, currentFrame)
                            : i.HasValue ? ExecIndexBasicNamed(i, instructionPtr)
                            : ExecIndexBasic(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.IndexN:
                        instructionPtr =
                            i.Symbol != null
                                ? ExecIndexLocalNamed(in i, instructionPtr, currentFrame)
                            : i.HasValue ? ExecIndexNamed(i, instructionPtr)
                            : ExecIndex(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.IndexL:
                        instructionPtr = ExecIndex(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.IndexSet:
                        instructionPtr =
                            i.Symbol != null && !i.HasValue
                                ? ExecIndexSetLocalIndex(in i, instructionPtr, currentFrame)
                            : i.HasValue ? ExecIndexSetBasicNamed(i, instructionPtr)
                            : ExecIndexSetBasic(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.IndexSetN:
                        instructionPtr =
                            i.Symbol != null
                                ? ExecIndexSetLocalNamed(in i, instructionPtr, currentFrame)
                            : i.HasValue ? ExecIndexSetNamed(i, instructionPtr)
                            : ExecIndexSet(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.IndexSetL:
                        instructionPtr = ExecIndexSet(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Invalid:
                        throw new NotImplementedException(
                            ZString.Concat("Invalid opcode : ", i.Name)
                        );
                    default:
                        throw new NotImplementedException(
                            ZString.Concat("Execution for ", i.OpCode, " not implemented yet!")
                        );
                }
            }

            yield_to_calling_coroutine:
            return HandleYieldFromPlainDispatch();

            return_to_native_code:
            return PopPlainDispatchReturnValue();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue HandleYieldFromPlainDispatch()
        {
            LuaValue yieldRequest = _valueStack.Pop().ToScalar();

            if (_canYield)
            {
                return yieldRequest;
            }

            if (State == CoroutineState.Main)
            {
                throw ScriptRuntimeException.CannotYieldMain();
            }

            throw ScriptRuntimeException.CannotYield();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue PopPlainDispatchReturnValue()
        {
            return _valueStack.Pop();
        }

        /// <summary>
        /// Fetches the instruction at <paramref name="index"/>, keeping the contiguous storage
        /// cached across dispatches while falling back to the store when the stream grows.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ref readonly Instruction FetchExecutable(
            InstructionStore code,
            int index,
            ref ReadOnlySpan<Instruction> flatSpan
        )
        {
            if ((uint)index < (uint)flatSpan.Length)
            {
                return ref MemoryMarshal.GetReference(flatSpan.Slice(index));
            }

            return ref FetchExecutableSlow(code, index, ref flatSpan);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static ref readonly Instruction FetchExecutableSlow(
            InstructionStore code,
            int index,
            ref ReadOnlySpan<Instruction> flatSpan
        )
        {
            int count = code.Count;
            if ((uint)index >= (uint)count)
            {
                return ref code.GetExecutable(index);
            }

            Instruction[] current = code.Flat;
            if (current != null)
            {
                int covered = Math.Min(current.Length, count);
                if ((uint)index < (uint)covered)
                {
                    flatSpan = new ReadOnlySpan<Instruction>(current, 0, covered);
                    return ref current[index];
                }
            }

            flatSpan = default;
            return ref code.GetExecutable(index);
        }

        private LuaValue RunInstrumentedDispatchLoop(
            ref int instructionPtr,
            InstructionStore code,
            SandboxOptions sandbox,
            bool canAutoYield,
            bool trackInstructionBudget,
            bool hasSandboxInstructionLimit,
            bool hasSandboxMemoryLimit,
            long sandboxMaxMemoryBytes,
            AllocationTracker allocationTracker,
            ref long executedInstructions
        )
        {
            const int MemoryCheckInterval = 1024;
            ReadOnlySpan<Instruction> flatSpan = code.GetExecutionSpan();

            while (true)
            {
                ref readonly Instruction i = ref FetchExecutable(
                    code,
                    instructionPtr,
                    ref flatSpan
                );

                if (_debug.DebuggerAttached != null)
                {
                    ListenDebugger(in i, instructionPtr);
                }

                ++executedInstructions;

                if (canAutoYield && executedInstructions > AutoYieldCounter)
                {
                    _savedInstructionPtr = instructionPtr;
                    return LuaValue.NewForcedYieldReq();
                }

                if (hasSandboxInstructionLimit && ChargeSandboxInstruction())
                {
                    // Keep the existing VM counter reset independent of native work units.
                    executedInstructions = 0;
                }

                // Check sandbox memory limit (less frequently to reduce overhead)
                if (
                    hasSandboxMemoryLimit
                    && (executedInstructions & (MemoryCheckInterval - 1)) == 0
                )
                {
                    long currentMemory = allocationTracker.CurrentBytes;
                    if (currentMemory > sandboxMaxMemoryBytes)
                    {
                        Func<Script, long, bool> callback = sandbox.OnMemoryLimitExceeded;
                        ReleaseDeferredValueStackSlots();
                        if (callback == null || !callback(_script, currentMemory))
                        {
                            throw new SandboxViolationException(
                                SandboxViolationType.MemoryLimitExceeded,
                                sandboxMaxMemoryBytes,
                                currentMemory
                            );
                        }
                    }
                }

                ++instructionPtr;

                switch (i.OpCode)
                {
                    case OpCode.Nop:
                    case OpCode.Debug:
                        break;
                    case OpCode.Meta:
                        // The instrumented loop never fuses function entry: the debugger
                        // or instruction accounting must observe Meta and BeginFn separately.
                        break;
                    case OpCode.Pop:
                        _valueStack.RemoveLastDeferred(i.NumVal);
                        break;
                    case OpCode.Copy:
                        ExecCopy(i);
                        break;
                    case OpCode.Swap:
                        ExecSwap(i);
                        break;
                    case OpCode.Literal:
                        if (i.HasValue)
                        {
                            code.GetValueReferenceAt(i.ValueIndex)
                                .CopyTo(ref _valueStack.AppendReference());
                        }
                        else
                        {
                            _valueStack.Push(LuaValue.Nil);
                        }

                        break;
                    case OpCode.AddLiteral:
                        instructionPtr = ExecBinaryLiteralAdd(in i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.SubLiteral:
                        instructionPtr = ExecBinaryLiteralSub(in i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.MulLiteral:
                        instructionPtr = ExecBinaryLiteralMul(in i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.DivLiteral:
                        instructionPtr = ExecBinaryLiteralDiv(in i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.ModLiteral:
                        instructionPtr = ExecBinaryLiteralMod(in i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.FloorDivLiteral:
                        instructionPtr = ExecBinaryLiteralFloorDiv(in i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.PowerLiteral:
                        instructionPtr = ExecBinaryLiteralPower(in i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.EqLiteral:
                        instructionPtr = ExecBinaryLiteralEq(in i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.LessLiteral:
                        instructionPtr = ExecBinaryLiteralLess(in i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.LessEqLiteral:
                        instructionPtr = ExecBinaryLiteralLessEq(in i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Add:
                        instructionPtr = ExecAdd(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Concat:
                        instructionPtr = ExecConcat(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Neg:
                        instructionPtr = ExecNeg(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Sub:
                        instructionPtr = ExecSub(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Mul:
                        instructionPtr = ExecMul(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Div:
                        instructionPtr = ExecDiv(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Mod:
                        instructionPtr = ExecMod(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.FloorDiv:
                        instructionPtr = ExecFloorDiv(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Power:
                        instructionPtr = ExecPower(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.BitAnd:
                        instructionPtr = ExecBitAnd(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.BitOr:
                        instructionPtr = ExecBitOr(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.BitXor:
                        instructionPtr = ExecBitXor(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Eq:
                        instructionPtr = ExecEq(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.LessEq:
                        instructionPtr = ExecLessEq(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Less:
                        instructionPtr = ExecLess(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Len:
                        instructionPtr = ExecLen(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.BitNot:
                        instructionPtr = ExecBitNot(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Call:
                        if (IsTailCallReturnSite(instructionPtr))
                        {
                            instructionPtr = InternalExecTailCall(
                                i.NumVal,
                                instructionPtr,
                                false,
                                i.Name
                            );
                        }
                        else
                        {
                            instructionPtr = InternalExecCallLuaNoTail(
                                i.NumVal,
                                instructionPtr,
                                i.Name,
                                i.SourceCodeRef
                            );
                        }

                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        if (instructionPtr < 0 && instructionPtr != YieldSpecialTrap)
                        {
                            goto return_to_native_code;
                        }

                        break;
                    case OpCode.ThisCall:
                        instructionPtr = InternalExecTailCall(
                            i.NumVal,
                            instructionPtr,
                            true,
                            i.Name
                        );
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        if (instructionPtr < 0 && instructionPtr != YieldSpecialTrap)
                        {
                            goto return_to_native_code;
                        }

                        break;
                    case OpCode.Scalar:
                        if (_valueStack.PeekReference().Type is DataType.Tuple or DataType.Void)
                        {
                            ScalarizeTopSlow();
                        }

                        break;
                    case OpCode.Not:
                        ExecNot(i);
                        break;
                    case OpCode.ShiftLeft:
                        instructionPtr = ExecShiftLeft(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.ShiftRight:
                        instructionPtr = ExecShiftRight(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.CNot:
                        ExecCNot(i);
                        break;
                    case OpCode.JfOrPop:
                    case OpCode.JtOrPop:
                        instructionPtr = ExecShortCircuitingOperator(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.JNil:
                        {
                            ref LuaValue jnilValue = ref _valueStack.PeekReference();
                            DataType jnilType = jnilValue.Type;
                            if (jnilType is DataType.Tuple or DataType.Void)
                            {
                                if (PopScalarIsNil())
                                {
                                    instructionPtr = i.NumVal;
                                }
                            }
                            else
                            {
                                _valueStack.RemoveLastDeferred(1);
                                if (jnilType == DataType.Nil)
                                {
                                    instructionPtr = i.NumVal;
                                }
                            }
                        }
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Jf:
                        // Truthiness cannot invoke a metamethod or yield, so test inline.
                        {
                            ref LuaValue jfValue = ref _valueStack.PeekReference();
                            bool truthy;
                            if (jfValue.Type is DataType.Tuple or DataType.Void)
                            {
                                truthy = PopScalarTruthy();
                            }
                            else
                            {
                                truthy = LuaValue.CastToBool(in jfValue);
                                _valueStack.RemoveLastDeferred(1);
                            }

                            if (!truthy)
                            {
                                instructionPtr = i.NumVal;
                            }
                        }

                        break;
                    case OpCode.Jump:
                        instructionPtr = i.NumVal;
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.MkTuple:
                        ExecMkTuple(i);
                        break;
                    case OpCode.Enter:
                        ExecEnter(i, instructionPtr);
                        break;
                    case OpCode.Leave:
                        ExecLeave(i, instructionPtr);
                        break;
                    case OpCode.Exit:
                        ExecExit(i, instructionPtr);
                        break;
                    case OpCode.Clean:
                        CleanBlockData(i, instructionPtr);
                        break;
                    case OpCode.Closure:
                        ExecClosure(i);
                        break;
                    case OpCode.BeginFn:
                        instructionPtr = ExecBeginFnAndFusedArgsOutOfLine(
                            in i,
                            instructionPtr,
                            code,
                            trackInstructionBudget,
                            _executionStack.Peek()
                        );
                        break;
                    case OpCode.ToBool:
                        ExecuteToBool();
                        break;
                    case OpCode.Args:
                        ExecArgsOutOfLine(i, _executionStack.Peek());
                        break;
                    case OpCode.Ret:
                        {
                            CallStackItem returnFrame = _executionStack.Peek();
                            if (TryFastReturn(i, out int fastReturnPoint, returnFrame))
                            {
                                if (fastReturnPoint < 0)
                                {
                                    goto return_to_native_code;
                                }

                                instructionPtr = fastReturnPoint;
                                continue;
                            }

                            instructionPtr = ExecRet(i, instructionPtr, returnFrame);
                        }
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        if (instructionPtr < 0 && instructionPtr != YieldSpecialTrap)
                        {
                            goto return_to_native_code;
                        }

                        break;
                    case OpCode.ForLoop:
                        instructionPtr = ExecForLoop(i, instructionPtr, _executionStack.Peek());
                        break;
                    case OpCode.ForPrep:
                        instructionPtr = ExecForPrep(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.NewTable:
                        ExecNewTable(i);
                        break;
                    case OpCode.IterPrep:
                        ExecIterPrep(i);
                        break;
                    case OpCode.IterCall:
                        instructionPtr = ExecIterCall(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.IterLoop:
                        instructionPtr = ExecIterLoop(i, instructionPtr);
                        break;
                    case OpCode.Local:
                        ValueSlot[] scope = _executionStack.Peek().LocalScope;
                        int index = i.Symbol.IndexValue;
                        _valueStack.Push(scope[index].Value);
                        break;
                    case OpCode.UpValue:
                        ExecLoadUpvalue(i, _executionStack.Peek());
                        break;
                    case OpCode.StoreUpv:
                        ExecStoreUpv(i, _executionStack.Peek());
                        break;
                    case OpCode.StoreLcl:
                        ExecStoreLcl(i, _executionStack.Peek());
                        break;
                    case OpCode.StoreLclPop:
                        ExecStoreLcl(i, _executionStack.Peek());
                        _valueStack.RemoveLastDeferred(1);
                        break;
                    case OpCode.TblInitN:
                        ExecTblInitN(i);
                        break;
                    case OpCode.TblInitI:
                        ExecTblInitI(i);
                        break;
                    case OpCode.Index:
                        instructionPtr =
                            i.Symbol != null
                                ? ExecIndexLocal(in i, instructionPtr, _executionStack.Peek())
                            : i.HasValue ? ExecIndexBasicNamed(i, instructionPtr)
                            : ExecIndexBasic(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.IndexN:
                        instructionPtr =
                            i.Symbol != null
                                ? ExecIndexLocalNamed(in i, instructionPtr, _executionStack.Peek())
                            : i.HasValue ? ExecIndexNamed(i, instructionPtr)
                            : ExecIndex(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.IndexL:
                        instructionPtr = ExecIndex(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.IndexSet:
                        instructionPtr =
                            i.Symbol != null && !i.HasValue
                                ? ExecIndexSetLocalIndex(
                                    in i,
                                    instructionPtr,
                                    _executionStack.Peek()
                                )
                            : i.HasValue ? ExecIndexSetBasicNamed(i, instructionPtr)
                            : ExecIndexSetBasic(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.IndexSetN:
                        instructionPtr =
                            i.Symbol != null
                                ? ExecIndexSetLocalNamed(
                                    in i,
                                    instructionPtr,
                                    _executionStack.Peek()
                                )
                            : i.HasValue ? ExecIndexSetNamed(i, instructionPtr)
                            : ExecIndexSet(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.IndexSetL:
                        instructionPtr = ExecIndexSet(i, instructionPtr);
                        if (instructionPtr == YieldSpecialTrap)
                        {
                            goto yield_to_calling_coroutine;
                        }

                        break;
                    case OpCode.Invalid:
                        throw new NotImplementedException(
                            ZString.Concat("Invalid opcode : ", i.Name)
                        );
                    default:
                        throw new NotImplementedException(
                            ZString.Concat("Execution for ", i.OpCode, " not implemented yet!")
                        );
                }
            }

            yield_to_calling_coroutine:

            LuaValue yieldRequest = _valueStack.Pop().ToScalar();

            if (_canYield)
            {
                return yieldRequest;
            }
            else if (State == CoroutineState.Main)
            {
                throw ScriptRuntimeException.CannotYieldMain();
            }
            else
            {
                throw ScriptRuntimeException.CannotYield();
            }

            return_to_native_code:
            return _valueStack.Pop();
        }

        /// <summary>
        /// Lua keeps a failed coroutine's pending close handlers until <c>coroutine.close</c>.
        /// Protected calls still unwind immediately to their handler.
        /// </summary>
        private bool IsInsideProtectedCall()
        {
            if (_protectedClrCallDepth > 0)
            {
                return true;
            }

            // Suspended protected calls below the frame being closed can never
            // catch a close error raised above them.
            int boundary = _closeUnwindBoundaryDepth >= 0 ? _closeUnwindBoundaryDepth : 0;
            for (int index = _executionStack.Count - 1; index >= boundary; index--)
            {
                CallStackItem frame = _executionStack[index];
                if (frame.ErrorHandler != null || frame.HasErrorHandlerBeforeUnwind)
                {
                    return true;
                }
            }

            return false;
        }

        private bool ShouldDeferCoroutineClose()
        {
            if (State == CoroutineState.Main || _isClosingCoroutine || _protectedClrCallDepth > 0)
            {
                return false;
            }

            for (int index = _executionStack.Count - 1; index >= 0; index--)
            {
                CallStackItem frame = _executionStack[index];

                if (frame.ErrorHandler != null)
                {
                    return false;
                }

                if ((frame.Flags & CallStackItemFlags.ResumeEntryPointBit) != 0)
                {
                    return true;
                }

                CallStackItemFlags entryFlags =
                    frame.Flags
                    & (
                        CallStackItemFlags.CallEntryPointBit
                        | CallStackItemFlags.LibraryCallEntryBit
                        | CallStackItemFlags.VmCloseCallEntryBit
                    );
                if (entryFlags == CallStackItemFlags.CallEntryPointBit)
                {
                    // A host CLR-to-script call inside the coroutine is a boundary its caller
                    // can catch. Unwind to it instead of retaining the coroutine frames.
                    // Library and VM-owned close entries keep Lua callback semantics.
                    return false;
                }
            }

            return false;
        }

        private void DecorateNearestErrorHandlerBeforeUnwind(
            ScriptRuntimeException exception,
            int instructionPtr
        )
        {
            DecorateNearestErrorHandlerBeforeUnwind(exception, instructionPtr, currentFrame: null);
        }

        private void DecorateNearestErrorHandlerBeforeUnwind(
            ScriptRuntimeException exception,
            int instructionPtr,
            CallStackItem currentFrame
        )
        {
            if (exception.ErrorHandlerBeforeUnwindDecorated)
            {
                return;
            }

            if (TryDecorateErrorHandlerBeforeUnwind(currentFrame, exception, instructionPtr))
            {
                return;
            }

            int framesToScan = _executionStack.Count;
            if (_errorHandlerBeforeUnwindScanBoundaryDepth >= 0)
            {
                framesToScan = Math.Max(
                    0,
                    _executionStack.Count - _errorHandlerBeforeUnwindScanBoundaryDepth
                );
            }

            for (int i = 0; i < framesToScan; i++)
            {
                CallStackItem frame = _executionStack.Peek(i);
                CallStackItemFlags entryFlags =
                    frame.Flags
                    & (
                        CallStackItemFlags.CallEntryPointBit
                        | CallStackItemFlags.LibraryCallEntryBit
                        | CallStackItemFlags.VmCloseCallEntryBit
                    );
                if (entryFlags == CallStackItemFlags.CallEntryPointBit)
                {
                    // Host CLR-to-script boundaries may catch the error. Decorate only if the
                    // error escapes the boundary and reaches the owning VM loop. VM-owned
                    // close handlers keep their failing frame visible for message handlers.
                    return;
                }

                if (TryDecorateErrorHandlerBeforeUnwind(frame, exception, instructionPtr))
                {
                    return;
                }
            }
        }

        private bool TryDecorateErrorHandlerBeforeUnwind(
            CallStackItem frame,
            ScriptRuntimeException exception,
            int instructionPtr
        )
        {
            if (frame == null || frame.ErrorHandler == null)
            {
                return false;
            }

            if (frame.HasErrorHandlerBeforeUnwind)
            {
                LuaValue messageHandler = frame.ErrorHandlerBeforeUnwind;
                if (frame.ErrorHandlerBeforeUnwindInProgress)
                {
                    return true;
                }

                frame.ErrorHandlerBeforeUnwindInProgress = true;
                try
                {
                    LuaValue leadingError = PerformMessageDecorationBeforeUnwind(
                        messageHandler,
                        exception.GetErrorObject(),
                        GetCurrentSourceRef(instructionPtr),
                        out string decoratedMessage
                    );
                    exception.SetErrorValue(leadingError);
                    exception.DecoratedMessage = decoratedMessage;
                    exception.ErrorHandlerBeforeUnwindDecorated = true;
                }
                finally
                {
                    frame.ErrorHandlerBeforeUnwindInProgress = false;
                }
            }

            return true;
        }

        /// <summary>
        /// Invokes the provided message handler with the Lua error object before the stack unwinds.
        /// </summary>
        /// <param name="messageHandler">Function handling the error.</param>
        /// <param name="errorObject">Lua error object observed by the handler.</param>
        /// <param name="sourceRef">Source reference associated with the error.</param>
        /// <param name="decoratedMessage">Host-facing text produced from the handler result.</param>
        /// <returns>The Lua error object produced by the handler.</returns>
        internal LuaValue PerformMessageDecorationBeforeUnwind(
            LuaValue messageHandler,
            LuaValue errorObject,
            SourceRef sourceRef,
            out string decoratedMessage
        )
        {
            try
            {
                // Use pooled array for message handler invocation
                using (
                    PooledResource<LuaValue[]> pooled = DynValueArrayPool.Get(
                        1,
                        out LuaValue[] args
                    )
                )
                {
                    args[0] = errorObject;
                    LuaValue ret = LuaValue.Nil;

                    if (messageHandler.Type == DataType.Function)
                    {
                        bool relaxedSynchronousDepth = RelaxSynchronousEntryDepthForErrorHandler();
                        try
                        {
                            ret = Call(messageHandler, args);
                        }
                        finally
                        {
                            RestoreSynchronousEntryDepthAfterErrorHandler(relaxedSynchronousDepth);
                        }
                    }
                    else if (messageHandler.Type == DataType.ClrFunction)
                    {
                        ReleaseDeferredValueStackSlots();
                        ScriptExecutionContext ctx = new(this, messageHandler.Callback, sourceRef);
                        ret = messageHandler.Callback.Invoke(ctx, args);
                    }
                    else
                    {
                        throw new ScriptRuntimeException("error handler not set to a function");
                    }

                    ret = ret.ToScalar();
                    ret = ret.IsVoid() ? LuaValue.Nil : ret;
                    decoratedMessage = ret.ToPrintString(
                        LuaVersionDefaults.Resolve(_script.CompatibilityVersion)
                    );
                    return ret;
                }
            }
            catch (ScriptRuntimeException)
            {
                // When the error handler fails for any reason (including when it's not callable
                // in Lua 5.1/5.2, or when it throws an error in any version), the result is
                // always "error in error handling" per the Lua specification.
                decoratedMessage = "error in error handling";
                return LuaValue.NewString(decoratedMessage);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void AssignLocal(SymbolRef symref, LuaValue value)
        {
            CallStackItem stackframe = _executionStack.Peek();

            if (stackframe.ToBeClosedIndices == null)
            {
                stackframe.LocalScope[symref.IndexValue].Assign(value);
                return;
            }

            AssignLocalSlow(stackframe, symref, value);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void AssignLocalSlow(CallStackItem stackframe, SymbolRef symref, LuaValue value)
        {
            ref ValueSlot slot = ref stackframe.LocalScope[symref.IndexValue];

            bool isToBeClosed = IsSymbolToBeClosed(stackframe, symref.IndexValue);

            if (isToBeClosed)
            {
                EnsureToBeClosedValue(symref, value);

                LuaValue previous = slot.Value;
                if (slot.IsActive && !previous.IsNil)
                {
                    CloseValue(symref, previous, LuaValue.Nil, instructionPtr: -1);
                }
            }

            slot.Assign(value);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsSymbolToBeClosed(CallStackItem stackframe, int index)
        {
            return stackframe.ToBeClosedIndices != null
                && stackframe.ToBeClosedIndices.Contains(index);
        }

        private void ExecEnter(in Instruction i, int instructionPtr)
        {
            ClearBlockData(i, instructionPtr);

            SymbolRef[] closers = i.SymbolList;
            if (closers == null || closers.Length == 0)
            {
                return;
            }

            CallStackItem stackframe = _executionStack.Peek();

            if (stackframe.BlocksToClose == null)
            {
                stackframe.BlocksToClose = ListPool<List<SymbolRef>>.Rent();
            }

            List<SymbolRef> closersList = ListPool<SymbolRef>.Rent(closers.Length);
            for (int idx = 0; idx < closers.Length; idx++)
            {
                closersList.Add(closers[idx]);
            }
            stackframe.BlocksToClose.Add(closersList);

            if (stackframe.ToBeClosedIndices == null)
            {
                stackframe.ToBeClosedIndices = HashSetPool<int>.Rent();
            }

            foreach (SymbolRef sym in closers)
            {
                stackframe.ToBeClosedIndices.Add(sym.IndexValue);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ExecLeave(in Instruction i, int instructionPtr)
        {
            CallStackItem stackframe = _executionStack.Peek();
            SymbolRef[] closers = i.SymbolList;
            if (closers != null && closers.Length > 0)
            {
                CloseCurrentBlock(stackframe, LuaValue.Nil, instructionPtr);
            }

            ClearBlockData(i, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ExecExit(in Instruction i, int instructionPtr)
        {
            CallStackItem stackframe = _executionStack.Peek();
            SymbolRef[] closers = i.SymbolList;
            if (closers != null && closers.Length > 0)
            {
                CloseCurrentBlock(stackframe, LuaValue.Nil, instructionPtr);
            }

            ClearBlockData(i, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool ShouldIgnoreToBeClosedValue(LuaValue value)
        {
            return value.IsNil || (value.Type == DataType.Boolean && value.Boolean == false);
        }

        private void EnsureToBeClosedValue(SymbolRef symbol, LuaValue value)
        {
            LuaValue candidate = value.ToScalar();

            if (ShouldIgnoreToBeClosedValue(candidate))
            {
                return;
            }

            LuaValue metamethod = GetMetamethod(candidate, Metamethods.Close);

            if (metamethod.IsNil)
            {
                throw new ScriptRuntimeException(
                    "variable '{0}' got a non-closable value",
                    symbol.Name
                );
            }
        }

        private void CloseValue(
            SymbolRef symbol,
            LuaValue value,
            LuaValue error,
            int instructionPtr
        )
        {
            LuaValue scalar = value.ToScalar();

            if (ShouldIgnoreToBeClosedValue(scalar))
            {
                return;
            }

            LuaValue metamethod = GetMetamethod(scalar, Metamethods.Close);
            bool isLua55 =
                LuaVersionDefaults.Resolve(_script.CompatibilityVersion)
                >= LuaCompatibilityVersion.Lua55;
            bool passError = !isLua55 || error.IsNotNil();

            if (metamethod.Type == DataType.Function)
            {
                CallArguments2 arguments = default;
                if (passError)
                {
                    CallArguments2.Init(ref arguments, scalar, error);
                }
                else
                {
                    CallArguments2.Init(ref arguments, scalar, default);
                }

                int count = passError ? 2 : 1;
                using (EnterVmCloseCallBoundary())
                {
                    CallCore(
                        metamethod,
                        arguments.AsSpan().Slice(0, count),
                        GetCurrentSourceRef(instructionPtr - 1)
                    );
                }
                return;
            }

            if (metamethod.Type == DataType.ClrFunction)
            {
                CallbackFunction callback = metamethod.Callback;
                ReleaseDeferredValueStackSlots();
                LuaValue result = default;
                try
                {
                    if (callback.HasArgumentViewNoContextCallback)
                    {
                        result = passError
                            ? callback.InvokeArgumentViewFixed(_script, scalar, error)
                            : callback.InvokeArgumentViewFixed(_script, scalar);
                    }
                    else
                    {
                        ScriptExecutionContext context = new(
                            this,
                            callback,
                            GetCurrentSourceRef(instructionPtr - 1)
                        );

                        if (callback.HasArgumentViewCallback)
                        {
                            result = passError
                                ? callback.InvokeArgumentViewFixed(in context, scalar, error)
                                : callback.InvokeArgumentViewFixed(in context, scalar);
                        }
                        else
                        {
                            result = passError
                                ? callback.InvokeLegacyFixed(context, scalar, error)
                                : callback.InvokeLegacyFixed(context, scalar);
                        }
                    }
                }
                catch
                {
                    // A host close handler can catch a Lua 5.5 self-close abort raised by a
                    // nested call; the abort must still unwind the coroutine.
                    ThrowPendingResumeAbort();
                    throw;
                }

                ThrowPendingResumeAbort();

                if (result.Type is DataType.TailCallRequest or DataType.YieldRequest)
                {
                    CallArguments2 replayArguments = default;
                    CallArguments2.Init(ref replayArguments, ReplayCloseResult, result);
                    CallCore(
                        _script.GetCloseMetamethodDispatcher(),
                        replayArguments.AsSpan(),
                        GetCurrentSourceRef(instructionPtr - 1)
                    );
                }
                return;
            }

            CallIndirectCloser(
                metamethod,
                scalar,
                error,
                isLua55,
                passError,
                GetCurrentSourceRef(instructionPtr - 1)
            );
        }

        private void CallIndirectCloser(
            LuaValue callable,
            LuaValue value,
            LuaValue error,
            bool isLua55,
            bool passError,
            SourceRef callingSource
        )
        {
            const int maxLua55CallChainLength = 15;
            using PooledResource<List<LuaValue>> pooledReceivers = ListPool<LuaValue>.Get(
                out List<LuaValue> receivers
            );
            int capacity = _valueStack.MaxCapacity;
            int availableSlots =
                capacity > 0 ? capacity - _valueStack.Count : VmStackDefaults.ValueStackMaxCapacity;
            // Lua 5.4 grows its own stack to its limit. Detect deterministic cycles here
            // before spending time building an argument list that cannot complete.
            HashSet<LuaValue> visited = null;
            try
            {
                while (callable.Type is not (DataType.Function or DataType.ClrFunction))
                {
                    LuaValue next = GetMetamethod(callable, Metamethods.Call);
                    if (next.IsNil || !CanCallMetamethod(next))
                    {
                        throw ScriptRuntimeException.AttemptToCallMetamethod(
                            callable.Type,
                            "close"
                        );
                    }

                    if (isLua55 && receivers.Count == maxLua55CallChainLength)
                    {
                        throw new ScriptRuntimeException("'__call' chain too long");
                    }

                    if (!isLua55 && callable.Type != DataType.UserData)
                    {
                        visited ??= HashSetPool<LuaValue>.Rent();
                        if (!visited.Add(callable))
                        {
                            throw ScriptRuntimeException.StackOverflow();
                        }
                    }

                    int requiredSlots = receivers.Count + (passError ? 4 : 3);
                    if (requiredSlots > availableSlots)
                    {
                        throw ScriptRuntimeException.StackOverflow();
                    }

                    receivers.Add(callable);
                    callable = next;
                }
            }
            finally
            {
                HashSetPool<LuaValue>.Return(visited);
            }

            int argumentCount = 2 + receivers.Count + (passError ? 1 : 0);
            using PooledResource<LuaValue[]> pooledArgs = DynValueArrayPool.Get(
                argumentCount,
                out LuaValue[] arguments
            );
            arguments[0] = callable;
            for (int index = 0; index < receivers.Count; index++)
            {
                arguments[index + 1] = receivers[receivers.Count - 1 - index];
            }
            arguments[receivers.Count + 1] = value;
            if (passError)
            {
                arguments[argumentCount - 1] = error;
            }

            CallCore(
                _script.GetCloseMetamethodDispatcher(),
                arguments.AsSpan(0, argumentCount),
                callingSource
            );
        }

        private void CloseCurrentBlock(CallStackItem stackframe, LuaValue error, int instructionPtr)
        {
            if (stackframe.BlocksToClose == null || stackframe.BlocksToClose.Count == 0)
            {
                return;
            }

            List<SymbolRef> closers = stackframe.BlocksToClose[^1];
            stackframe.BlocksToClose.RemoveAt(stackframe.BlocksToClose.Count - 1);

            if (closers.Count == 0)
            {
                ListPool<SymbolRef>.Return(closers);
                return;
            }

            if (stackframe.ToBeClosedIndices != null)
            {
                foreach (SymbolRef sym in closers)
                {
                    stackframe.ToBeClosedIndices.Remove(sym.IndexValue);
                }
            }

            LuaValue activeError = error;
            ScriptRuntimeException closeException = null;
            try
            {
                CloseClosers(
                    closers,
                    stackframe,
                    ref activeError,
                    ref closeException,
                    instructionPtr,
                    decorateCloseErrorsBeforeUnwind: true
                );
            }
            finally
            {
                ListPool<SymbolRef>.Return(closers);
            }

            if (closeException != null)
            {
                throw closeException;
            }
        }

        private void CloseClosers(
            IReadOnlyList<SymbolRef> closers,
            CallStackItem stackframe,
            ref LuaValue activeError,
            ref ScriptRuntimeException closeException,
            int instructionPtr,
            bool decorateCloseErrorsBeforeUnwind
        )
        {
            CallStackItem previousCloseBlockFrame = _closeBlockFrame;
            int previousCloseBlockFrameDepth = _closeBlockFrameDepth;
            _closeBlockFrame = stackframe;
            _closeBlockFrameDepth = _executionStack.Count;
            try
            {
                CloseClosersFrom(
                    closers,
                    closers.Count - 1,
                    stackframe,
                    ref activeError,
                    ref closeException,
                    instructionPtr,
                    decorateCloseErrorsBeforeUnwind,
                    drainSelfClose: false
                );
            }
            finally
            {
                _closeBlockFrame = previousCloseBlockFrame;
                _closeBlockFrameDepth = previousCloseBlockFrameDepth;
            }
        }

        private void CloseClosersFrom(
            IReadOnlyList<SymbolRef> closers,
            int lastIndex,
            CallStackItem stackframe,
            ref LuaValue activeError,
            ref ScriptRuntimeException closeException,
            int instructionPtr,
            bool decorateCloseErrorsBeforeUnwind,
            bool drainSelfClose
        )
        {
            ScriptRuntimeException inheritedFailure = closeException;
            ScriptRuntimeException firstFailure = null;
            for (int idx = lastIndex; idx >= 0; idx--)
            {
                SymbolRef sym = closers[idx];
                ref ValueSlot slot = ref stackframe.LocalScope[sym.IndexValue];

                try
                {
                    closeException = CloseValueAndTrackError(
                        sym,
                        ref slot,
                        ref activeError,
                        closeException,
                        stackframe,
                        instructionPtr,
                        decorateCloseErrorsBeforeUnwind
                    );
                    if (
                        firstFailure == null
                        && closeException != null
                        && !ReferenceEquals(closeException, inheritedFailure)
                    )
                    {
                        firstFailure = closeException;
                    }
                }
                catch (CoroutineSelfCloseException selfCloseException)
                {
                    // The first self-close preserves a failure that happened
                    // before it, but every self-close resets the error seen by
                    // the closers it aborts. Later self-closes during the drain
                    // therefore clear errors raised since the first one.
                    if (!_selfCloseStarted)
                    {
                        _selfCloseStarted = true;
                        if (closeException != null)
                        {
                            _selfCloseFailed = true;
                        }
                    }

                    if (
                        !drainSelfClose
                        && selfCloseException.AbortResume
                        && selfCloseException.PendingError == null
                    )
                    {
                        // Lua 5.5 reports the first close-handler failure raised before the
                        // self-close, even if later handlers also fail. An ordinary execution
                        // error still unwinding is reset by the self-close.
                        selfCloseException.PendingError = firstFailure;
                    }

                    activeError = LuaValue.Nil;
                    closeException = null;

                    if (drainSelfClose)
                    {
                        // Another closer requested its own self-close; it must
                        // not skip the closers that remain in this block. Carry
                        // its error with the abort instead of throwing it as a
                        // normal error that a protected call could catch.
                        closeException = selfCloseException.CloseError;
                        if (closeException != null)
                        {
                            activeError = closeException.GetCaughtErrorObject(
                                LuaVersionDefaults.Resolve(_script.CompatibilityVersion)
                            );
                        }

                        continue;
                    }

                    // The self-close may have carried an error from a nested
                    // drain; the remaining siblings must receive it.
                    if (selfCloseException.CloseError != null)
                    {
                        closeException = selfCloseException.CloseError;
                        activeError = closeException.GetCaughtErrorObject(
                            LuaVersionDefaults.Resolve(_script.CompatibilityVersion)
                        );
                    }

                    // A Lua 5.5 self-close aborts the handler that requested it,
                    // but the closers already detached with this block must
                    // still run before the abort leaves the handler frame.
                    CloseClosersFrom(
                        closers,
                        idx - 1,
                        stackframe,
                        ref activeError,
                        ref closeException,
                        instructionPtr,
                        decorateCloseErrorsBeforeUnwind,
                        drainSelfClose: true
                    );

                    selfCloseException.CloseError = closeException;

                    throw;
                }
            }
        }

        private void CloseAllPendingBlocks(CallStackItem stackframe, LuaValue error)
        {
            CloseAllPendingBlocks(
                stackframe,
                error,
                instructionPtr: -1,
                decorateCloseErrorsBeforeUnwind: false
            );
        }

        private void CloseAllPendingBlocks(
            CallStackItem stackframe,
            LuaValue error,
            int instructionPtr,
            bool decorateCloseErrorsBeforeUnwind
        )
        {
            if (stackframe.BlocksToClose == null || stackframe.BlocksToClose.Count == 0)
            {
                return;
            }

            LuaValue activeError = error;
            ScriptRuntimeException closeException = null;
            CoroutineSelfCloseException abort = null;
            while (stackframe.BlocksToClose.Count > 0)
            {
                List<SymbolRef> closers = stackframe.BlocksToClose[^1];
                stackframe.BlocksToClose.RemoveAt(stackframe.BlocksToClose.Count - 1);

                if (stackframe.ToBeClosedIndices != null && closers.Count > 0)
                {
                    foreach (SymbolRef sym in closers)
                    {
                        stackframe.ToBeClosedIndices.Remove(sym.IndexValue);
                    }
                }

                if (closers.Count == 0)
                {
                    ListPool<SymbolRef>.Return(closers);
                    continue;
                }

                try
                {
                    CloseClosers(
                        closers,
                        stackframe,
                        ref activeError,
                        ref closeException,
                        instructionPtr,
                        decorateCloseErrorsBeforeUnwind
                    );
                }
                catch (CoroutineSelfCloseException selfCloseException)
                    when (selfCloseException.AbortResume)
                {
                    // The frame is already popped from the execution stack, so this is the
                    // last chance to run its remaining blocks. Lua resets the error seen by
                    // the handlers the self-close aborts, then keeps closing.
                    abort = selfCloseException;
                    closeException = null;
                    activeError =
                        selfCloseException.CloseError != null
                            ? selfCloseException.CloseError.GetCaughtErrorObject(
                                LuaVersionDefaults.Resolve(_script.CompatibilityVersion)
                            )
                            : LuaValue.Nil;
                }
                finally
                {
                    ListPool<SymbolRef>.Return(closers);
                }
            }

            stackframe.ToBeClosedIndices?.Clear();

            if (abort != null)
            {
                if (closeException != null)
                {
                    abort.CloseError = closeException;
                }

                throw abort;
            }

            if (closeException != null)
            {
                throw closeException;
            }
        }

        private ScriptRuntimeException CloseValueAndTrackError(
            SymbolRef symbol,
            ref ValueSlot slot,
            ref LuaValue activeError,
            ScriptRuntimeException activeException,
            CallStackItem stackframe,
            int instructionPtr,
            bool decorateCloseErrorsBeforeUnwind
        )
        {
            if (!slot.IsActive)
            {
                return activeException;
            }

            LuaValue previous = slot.Value;
            int previousBoundaryDepth = _errorHandlerBeforeUnwindScanBoundaryDepth;
            _errorHandlerBeforeUnwindScanBoundaryDepth = _executionStack.Count;
            _closeHandlerDepth++;
            try
            {
                CloseValue(symbol, previous, activeError, instructionPtr);
            }
            catch (CoroutineSelfCloseException selfCloseException)
            {
                if (selfCloseException.AbortResume || _closeHandlerDepth > 1)
                {
                    // The first handler's self-close from ordinary execution aborts the resume
                    // boundary after the remaining siblings are drained by CloseClosersFrom.
                    throw;
                }

                if (!_selfCloseStarted)
                {
                    _selfCloseStarted = true;
                    if (activeException != null)
                    {
                        _selfCloseFailed = true;
                    }
                }

                _selfCloseError = selfCloseException.CloseError;
                _selfCloseErrorSet = _selfCloseError != null;

                activeError = LuaValue.Nil;
                activeException = null;
                return null;
            }
            catch (ScriptRuntimeException closeException)
            {
                if (closeException.CallStack == null)
                {
                    FillDebugData(closeException, instructionPtr);
                }

                if (decorateCloseErrorsBeforeUnwind)
                {
                    DecorateNearestErrorHandlerBeforeUnwind(
                        closeException,
                        instructionPtr,
                        stackframe
                    );
                }

                if (!_selfCloseStarted && !IsInsideProtectedCall())
                {
                    _selfCloseFailed = true;
                }

                activeError = closeException.GetCaughtErrorObject(
                    LuaVersionDefaults.Resolve(_script.CompatibilityVersion)
                );
                activeException = closeException;
                _selfCloseResetRequested = false;
            }
            finally
            {
                _closeHandlerDepth--;
                _errorHandlerBeforeUnwindScanBoundaryDepth = previousBoundaryDepth;
                slot.Deactivate();
            }

            return activeException;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void ExecStoreLcl(in Instruction i, CallStackItem stackframe)
        {
            SymbolRef symref = i.Symbol;
            if (i.NumVal2 == 0)
            {
                ref readonly LuaValue source = ref _valueStack.PeekReference(i.NumVal);
                if (source.Type is not (DataType.Tuple or DataType.Void))
                {
                    if (stackframe.ToBeClosedIndices == null)
                    {
                        stackframe.LocalScope[symref.IndexValue].Assign(source);
                        return;
                    }

                    AssignLocalSlow(stackframe, symref, source);
                    return;
                }
            }

            ExecStoreLclSlow(i, symref);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ExecStoreLclSlow(in Instruction i, SymbolRef symref)
        {
            LuaValue value = GetStoreValue(i);
            AssignLocal(symref, value);
        }

        private void ExecStoreUpv(in Instruction i, CallStackItem stackframe)
        {
            SymbolRef symref = i.Symbol;

            if (i.NumVal2 == 0)
            {
                ref readonly LuaValue source = ref _valueStack.PeekReference(i.NumVal);
                if (source.Type is not (DataType.Tuple or DataType.Void))
                {
                    stackframe.ClosureScope.GetSlot(symref.IndexValue).SetValue(in source);
                    return;
                }
            }

            ExecStoreUpvSlow(i, stackframe, symref);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ExecStoreUpvSlow(in Instruction i, CallStackItem stackframe, SymbolRef symref)
        {
            LuaValue value = GetStoreValue(i);
            stackframe.ClosureScope.GetSlot(symref.IndexValue).SetValue(in value);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ExecCopy(in Instruction i)
        {
            _valueStack.Push(_valueStack.Peek(i.NumVal));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ExecSwap(in Instruction i)
        {
            ref LuaValue first = ref _valueStack.PeekReference(i.NumVal);
            ref LuaValue second = ref _valueStack.PeekReference(i.NumVal2);
            LuaValue temporary = first;
            first = second;
            second = temporary;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private LuaValue GetStoreValue(in Instruction i)
        {
            return SelectResult(_valueStack.Peek(i.NumVal), i.NumVal2);
        }

        /// <summary>
        /// Selects the value an assignment target at <paramref name="tupleIndex"/> receives from
        /// an expression result: a tuple element, the scalar itself at index 0, or nil.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static LuaValue SelectResult(LuaValue value, int tupleIndex)
        {
            if (value.Type == DataType.Tuple)
            {
                LuaValue[] values = value.Tuple;
                value = tupleIndex < values.Length ? values[tupleIndex] : LuaValue.Nil;
            }
            else if (tupleIndex != 0)
            {
                return LuaValue.Nil;
            }

            // An absent result still occupies one value slot after assignment.
            return value.IsVoid() ? LuaValue.Nil : value;
        }

        private void ExecClosure(in Instruction i)
        {
            using (
                ListPool<UpvalueCell>.Get(
                    i.SymbolList.Length,
                    out List<UpvalueCell> resolvedSymbols
                )
            )
            {
                foreach (SymbolRef symbol in i.SymbolList)
                {
                    resolvedSymbols.Add(GetUpValueSymbol(symbol));
                }

                Closure c = new(_script, i.NumVal, i.SymbolList, resolvedSymbols);

                _valueStack.Push(LuaValue.NewClosure(c));
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private UpvalueCell GetUpValueSymbol(SymbolRef s)
        {
            if (s.Type == SymbolRefType.Local)
            {
                CallStackItem frame = _executionStack.Peek();
                ref ValueSlot slot = ref frame.LocalScope[s.IndexValue];
                return slot.Capture();
            }
            else if (s.Type == SymbolRefType.UpValue)
            {
                return _executionStack.Peek().ClosureScope.GetSlot(s.IndexValue);
            }
            throw new InvalidOperationException("Unsupported symbol type in closure capture.");
        }

        private void ExecMkTuple(in Instruction i)
        {
            Slice<LuaValue> slice = new(_valueStack, _valueStack.Count - i.NumVal, i.NumVal, false);

            LuaValue[] v = InternalAdjustTuple(slice);

            _valueStack.RemoveLastDeferred(i.NumVal);

            _valueStack.Push(LuaValue.NewTuple(v));
        }

        /// <summary>
        /// Calls the generic-for iterator (<see cref="OpCode.IterCall"/>): pushes the function,
        /// state, and control of the iterator tuple <see cref="ExecIterPrep"/> left on the stack,
        /// then calls <c>function(state, control)</c>. The results stay on the stack for
        /// <see cref="ExecIterLoop"/>.
        /// </summary>
        /// <returns>The instruction to execute next, or the yield trap.</returns>
        private int ExecIterCall(in Instruction i, int instructionPtr)
        {
            ref readonly LuaValue iterator = ref _valueStack.PeekReference(0);

            if (iterator.Type == DataType.Tuple)
            {
                LuaValue[] controls = iterator.Tuple;
                for (int idx = 0; idx < controls.Length; idx++)
                {
                    _valueStack.Push(controls[idx]);
                }
            }
            else
            {
                _valueStack.Push(iterator);
            }

            return InternalExecCallLuaNoTail(2, instructionPtr, i.Name);
        }

        /// <summary>
        /// Finishes a generic-for iterator call (<see cref="OpCode.IterLoop"/>), the counterpart of
        /// reference Lua's <c>OP_TFORLOOP</c>: pops the results and ends the loop when the first is
        /// nil. Otherwise it records the first result as the next control value and assigns every
        /// result to the loop variables. The loop scope was cleared on entry or by the previous
        /// iteration's <c>Leave</c>, so each variable starts fresh, as Lua requires.
        /// </summary>
        /// <returns>The instruction to execute next: the loop body, or the loop exit.</returns>
        private int ExecIterLoop(in Instruction i, int instructionPtr)
        {
            LuaValue results = _valueStack.Pop();
            LuaValue control = SelectResult(results, 0);
            LuaValue scalar = control.ToScalar();

            if (scalar.Type == DataType.Nil || scalar.Type == DataType.Void)
            {
                return i.NumVal;
            }

            _valueStack.Peek(0).Tuple[2] = control;

            ValueSlot[] scope = _executionStack.Peek().LocalScope;
            SymbolRef[] variables = i.SymbolList;
            scope[variables[0].IndexValue].AssignFresh(control);
            for (int idx = 1; idx < variables.Length; idx++)
            {
                scope[variables[idx].IndexValue].AssignFresh(SelectResult(results, idx));
            }

            return instructionPtr;
        }

        private void ExecIterPrep(in Instruction i)
        {
            LuaValue v = _valueStack.Pop();

            if (v.Type != DataType.Tuple)
            {
                v = LuaValue.NewTuple(v, LuaValue.Nil, LuaValue.Nil);
            }

            LuaValue f = v.Tuple.Length >= 1 ? v.Tuple[0] : LuaValue.Nil;
            LuaValue s = v.Tuple.Length >= 2 ? v.Tuple[1] : LuaValue.Nil;
            LuaValue var = v.Tuple.Length >= 3 ? v.Tuple[2] : LuaValue.Nil;

            // NovaSharp additions - given f, s, var
            // 1) if f is not a function and has a __iterator metamethod, call __iterator to get the triplet
            // 2) if f is a table with no __call metamethod, use a default table iterator

            if (f.Type != DataType.Function && f.Type != DataType.ClrFunction)
            {
                LuaValue meta = GetMetamethod(f, Metamethods.Iterator);

                if (!meta.IsNil)
                {
                    if (meta.Type != DataType.Tuple)
                    {
                        v = GetScript().CallLibraryValues(meta, f, s, var);
                    }
                    else
                    {
                        v = meta;
                    }

                    f = v.Tuple.Length >= 1 ? v.Tuple[0] : LuaValue.Nil;
                    s = v.Tuple.Length >= 2 ? v.Tuple[1] : LuaValue.Nil;
                    var = v.Tuple.Length >= 3 ? v.Tuple[2] : LuaValue.Nil;

                    _valueStack.Push(LuaValue.NewTuple(f, s, var));
                    return;
                }
                else if (f.Type == DataType.Table)
                {
                    LuaValue callmeta = GetMetamethod(f, Metamethods.Call);

                    if (callmeta.IsNil)
                    {
                        _valueStack.Push(EnumerableWrapper.ConvertTable(f.TableUnchecked));
                        return;
                    }
                }
            }

            _valueStack.Push(LuaValue.NewTuple(f, s, var));
        }

        /// <summary>
        /// Prepares the numeric for-loop control triple on the value stack — [limit, step, index]
        /// bottom to top, still holding the raw expression results — and decides whether the body
        /// may run at all. Mirrors reference Lua's <c>forprep</c> (lvm.c), including its
        /// validation order: the loop flavor comes from the raw index and step (an integer loop
        /// needs both to already be integers, which only exists from Lua 5.3 on; a zero integer
        /// step therefore reports before the limit is validated), then the limit, then the step,
        /// then the index. An integer loop replaces its limit slot with a remaining-iteration
        /// counter computed with wrapping-free unsigned arithmetic, so <see cref="ExecForLoop"/>
        /// never needs to infer overflow from value signs and the visible
        /// control variable cannot wrap around (Lua 5.4 manual, section 3.3.5). Every other loop
        /// is comparison-driven; from Lua 5.3 on it normalizes all three controls to floats
        /// exactly like reference Lua's float-loop preparation, while the float limit slot itself
        /// marks the comparison protocol in every profile.
        /// </summary>
        /// <returns>The instruction to execute next: the loop body, or the loop exit when the
        /// body must not run.</returns>
        private int ExecForPrep(in Instruction i, int instructionPtr)
        {
            int head = _valueStack.HeadIndex;
            LuaValue[] stack = _valueStack.RawStorage;
            if (head >= 3 && head <= stack.Length)
            {
                ref LuaValue limitSlot = ref stack[head - 3];
                ref LuaValue stepSlot = ref stack[head - 2];
                ref LuaValue indexSlot = ref stack[head - 1];
                if (
                    limitSlot.IsInteger
                    && stepSlot.IsInteger
                    && indexSlot.IsInteger
                    && LuaVersionDefaults.Resolve(_script.Options.CompatibilityVersion)
                        >= LuaCompatibilityVersion.Lua53
                )
                {
                    long stepVal = stepSlot.IntegerPayload;
                    if (stepVal != 0)
                    {
                        long init = indexSlot.IntegerPayload;
                        long limit = limitSlot.IntegerPayload;
                        if (stepVal > 0 ? init > limit : init < limit)
                        {
                            limitSlot.OverwriteInteger(0L);
                            return i.NumVal;
                        }

                        ulong remaining;
                        if (stepVal > 0)
                        {
                            remaining = (ulong)limit - (ulong)init;
                            if (stepVal != 1)
                            {
                                remaining /= (ulong)stepVal;
                            }
                        }
                        else
                        {
                            remaining = (ulong)init - (ulong)limit;
                            remaining /= (ulong)(-(stepVal + 1)) + 1;
                        }

                        ulong total = remaining + 1;
                        if (total == 0)
                        {
                            total = ulong.MaxValue;
                        }

                        limitSlot.OverwriteInteger(unchecked((long)total));
                        return instructionPtr;
                    }
                }
            }

            return ExecForPrepSlow(in i, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecForPrepSlow(in Instruction i, int instructionPtr)
        {
            // The validation order and integer-loop gates branch on concrete version
            // bands, so resolve the Latest alias to its concrete profile first.
            LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                _script.Options.CompatibilityVersion
            );
            LuaValue rawIndex = _valueStack.Peek(0).ToScalar();
            LuaValue rawStep = _valueStack.Peek(1).ToScalar();
            LuaValue rawLimit = _valueStack.Peek(2).ToScalar();

            bool integerLoop =
                version >= LuaCompatibilityVersion.Lua53
                && IsIntegerNumber(rawIndex)
                && IsIntegerNumber(rawStep);

            if (integerLoop)
            {
                long init = rawIndex.LuaNumber.AsInteger;
                long stepVal = rawStep.LuaNumber.AsInteger;

                // Lua 5.4+ rejects a zero step before validating the limit; Lua 5.3
                // validates the limit first and then silently runs zero iterations.
                if (stepVal == 0 && version >= LuaCompatibilityVersion.Lua54)
                {
                    throw ScriptRuntimeException.ForStepIsZero();
                }

                LuaNumber limit = CoerceForControlOrThrow(rawLimit, 3, version);

                if (stepVal == 0)
                {
                    _valueStack.Set(2, LuaValue.NewNumber(LuaNumber.Zero));
                    return i.NumVal;
                }

                if (!TryResolveIntegerForLimit(limit, stepVal > 0, out long resolvedLimit))
                {
                    _valueStack.Set(2, LuaValue.NewNumber(LuaNumber.Zero));
                    return i.NumVal;
                }

                if (stepVal > 0 ? init > resolvedLimit : init < resolvedLimit)
                {
                    // Initial value already beyond the limit: the body must not run.
                    _valueStack.Set(2, LuaValue.NewNumber(LuaNumber.Zero));
                    return i.NumVal;
                }

                ulong remaining;
                if (stepVal > 0)
                {
                    remaining = (ulong)resolvedLimit - (ulong)init;
                    if (stepVal != 1)
                    {
                        remaining /= (ulong)stepVal;
                    }
                }
                else
                {
                    remaining = (ulong)init - (ulong)resolvedLimit;
                    // Dividing by -(stepVal + 1) + 1 yields |stepVal| without ever
                    // negating long.MinValue.
                    remaining /= (ulong)(-(stepVal + 1)) + 1;
                }

                // remaining counts the iterations after the first; the counter ForLoop tests
                // must include the iteration about to run. The only overflow case (a full
                // long-range scan with unit step) is capped at ulong.MaxValue, which keeps
                // the loop effectively unbounded without ever visiting a wrapped index.
                ulong total = remaining + 1;
                if (total == 0)
                {
                    total = ulong.MaxValue;
                }

                // A multi-value call adjusts to its first value (Lua 5.4 manual, section
                // 3.4.12); ForLoop reads the index and step slots as plain integers.
                _valueStack.Set(0, rawIndex);
                _valueStack.Set(1, rawStep);
                _valueStack.Set(
                    2,
                    LuaValue.NewNumber(LuaNumber.FromInteger(unchecked((long)total)))
                );
                return instructionPtr;
            }

            // Reference Lua's control validation order is version-specific: Lua
            // 5.1/5.2 FORPREP converts the initial value first, then the limit, then
            // the step (lvm.c), so the initial value's error wins when several
            // controls are invalid; Lua 5.3+ validate the limit, then the step, then
            // the initial value (verified against lua5.1-lua5.4).
            LuaNumber coercedIndex;
            LuaNumber coercedLimit;
            LuaNumber coercedStep;
            if (version <= LuaCompatibilityVersion.Lua52)
            {
                coercedIndex = CoerceForControlOrThrow(rawIndex, 1, version);
                coercedLimit = CoerceForControlOrThrow(rawLimit, 3, version);
                coercedStep = CoerceForControlOrThrow(rawStep, 2, version);
            }
            else
            {
                coercedLimit = CoerceForControlOrThrow(rawLimit, 3, version);
                coercedStep = CoerceForControlOrThrow(rawStep, 2, version);
                coercedIndex = CoerceForControlOrThrow(rawIndex, 1, version);
            }

            if (coercedStep.AsFloat == 0.0 && version >= LuaCompatibilityVersion.Lua54)
            {
                throw ScriptRuntimeException.ForStepIsZero();
            }

            // A zero float step on Lua 5.1-5.3 is left to the entry check below, exactly
            // like reference Lua: an ascending loop skips, while a descending loop enters
            // and never terminates (verified against lua5.1-5.3; sandbox instruction
            // limits bound such scripts).

            // Float loops use double arithmetic from the first iteration. The
            // limit slot also marks the comparison-driven protocol.
            double index = coercedIndex.AsFloat;
            double floatLimit = coercedLimit.AsFloat;
            double step = coercedStep.AsFloat;
            bool stepPositive = step > 0.0;
            bool skip;
            if (version >= LuaCompatibilityVersion.Lua54)
            {
                // A NaN limit permits one iteration before the bottom check.
                skip = stepPositive ? floatLimit < index : index < floatLimit;
            }
            else
            {
                // Lua 5.1–5.3 subtract the step in FORPREP and add it in the
                // first FORLOOP. The rounded result becomes the running index.
                index = (index - step) + step;
                skip = !(stepPositive ? index <= floatLimit : floatLimit <= index);
            }

            _valueStack.Set(0, LuaValue.NewFloat(index));
            _valueStack.Set(1, LuaValue.NewFloat(step));
            _valueStack.Set(2, LuaValue.NewFloat(floatLimit));
            return skip ? i.NumVal : instructionPtr;
        }

        /// <summary>
        /// Coerces a numeric <c>for</c>-loop control to a number or throws the
        /// version-appropriate "control must be a number" runtime error naming the
        /// invalid control (1 = initial value, 2 = step, 3 = limit; see
        /// <see cref="ScriptRuntimeException.ForControlNotANumber"/>).
        /// </summary>
        private static LuaNumber CoerceForControlOrThrow(
            LuaValue value,
            int operand,
            LuaCompatibilityVersion version
        )
        {
            LuaNumber? coerced = value.CastToLuaNumber(version);
            if (!coerced.HasValue)
            {
                throw ScriptRuntimeException.ForControlNotANumber(operand, value.Type, version);
            }

            return coerced.Value;
        }

        /// <summary>
        /// Determines whether a raw value is a number of the integer subtype.
        /// </summary>
        private static bool IsIntegerNumber(LuaValue value)
        {
            return value.Type == DataType.Number && value.LuaNumber.IsInteger;
        }

        /// <summary>
        /// Resolves the integer limit of an integer for-loop whose limit expression
        /// produced a float, mirroring reference Lua's <c>forlimit</c> (lvm.c): the float
        /// converts with floor rounding for ascending loops and ceil rounding for
        /// descending loops; a limit beyond the integer range clamps to the boundary the
        /// loop walks toward, except when no integer limit could ever satisfy the loop
        /// condition, in which case the loop must not run.
        /// </summary>
        /// <param name="limit">The limit as produced by the loop's limit expression.</param>
        /// <param name="ascending">Whether the step is positive.</param>
        /// <param name="resolved">The integer limit to iterate toward.</param>
        /// <returns><c>true</c> if the loop may run; <c>false</c> when it must be skipped.</returns>
        private static bool TryResolveIntegerForLimit(
            LuaNumber limit,
            bool ascending,
            out long resolved
        )
        {
            if (limit.IsInteger)
            {
                resolved = limit.AsInteger;
                return true;
            }

            double floatLimit = limit.AsFloat;
            double rounded = ascending ? Math.Floor(floatLimit) : Math.Ceiling(floatLimit);
            if (
                !double.IsNaN(floatLimit)
                && rounded >= -9223372036854775808.0
                && rounded < 9223372036854775808.0
            )
            {
                resolved = (long)rounded;
                return true;
            }

            if (floatLimit > 0)
            {
                // Positive but at or beyond maxinteger: ascending loops clamp, descending
                // loops can never satisfy their condition.
                if (!ascending)
                {
                    resolved = 0;
                    return false;
                }

                resolved = long.MaxValue;
                return true;
            }

            // Negative beyond mininteger, negative infinity, or NaN: descending loops
            // clamp, ascending loops can never satisfy their condition.
            if (ascending)
            {
                resolved = 0;
                return false;
            }

            resolved = long.MinValue;
            return true;
        }

        /// <summary>
        /// Runs the numeric for-loop back edge (<see cref="OpCode.ForLoop"/>), the counterpart of
        /// reference Lua's <c>OP_FORLOOP</c>. An integer loop consumes one unit of the
        /// remaining-iteration counter <see cref="ExecForPrep"/> installed and ends exactly when
        /// it reaches zero, so the index never has to be compared against the limit and cannot
        /// wrap around; a float loop adds the step and compares the index against the limit.
        /// A finished loop leaves the controls untouched: the exit pops them.
        /// </summary>
        /// <remarks>
        /// In the fused form (<c>NumVal2 &gt;= 0</c>, emitted when the loop scope has no
        /// to-be-closed variables) a continuing iteration performs the scope work of the
        /// <c>Leave</c>/<c>Enter</c>/<c>StoreLcl</c> sequence it replaces: it clears the loop
        /// scope's slots, so body locals and captured upvalue cells start fresh every iteration,
        /// then stores the new index into the control variable and resumes at the body.
        /// </remarks>
        /// <returns>The instruction to execute next: the loop body, or the loop exit.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int ExecForLoop(in Instruction i, int instructionPtr, CallStackItem stackframe)
        {
            int head = _valueStack.HeadIndex;
            LuaValue[] stack = _valueStack.RawStorage;
            if (head < 3 || head > stack.Length)
            {
                throw new InternalErrorException("Invalid numeric for-loop stack range");
            }

            ref LuaValue limitSlot = ref stack[head - 3];
            ref LuaValue stepSlot = ref stack[head - 2];
            ref LuaValue indexSlot = ref stack[head - 1];

            // ForPrep installs a plain integer remaining count in slot 2 for integer loops and
            // normalizes slots 0/1 to integer payloads, so the integer branch reads them raw
            // instead of rebuilding LuaNumber wrappers on every back edge (the hottest
            // instruction of numeric loops). The float branch never touches those payloads.
            System.Diagnostics.Debug.Assert(
                !limitSlot.IsInteger || (indexSlot.IsInteger && stepSlot.IsInteger),
                "ForPrep must install integer index/step payloads for integer numeric-for loops."
            );

            bool integerLoop = limitSlot.IsInteger;
            long nextInteger = 0;
            double nextFloat = 0.0;
            if (integerLoop)
            {
                long remaining = limitSlot.IntegerPayload - 1;
                if (remaining == 0)
                {
                    return instructionPtr;
                }

                limitSlot.OverwriteInteger(remaining);
                nextInteger = unchecked(indexSlot.IntegerPayload + stepSlot.IntegerPayload);
                indexSlot.OverwriteInteger(nextInteger);
            }
            else
            {
                double step = stepSlot.Number;
                double next = indexSlot.Number + step;
                double limit = limitSlot.Number;
                if (!(step > 0.0 ? next <= limit : limit <= next))
                {
                    return instructionPtr;
                }

                nextFloat = next;
                indexSlot.OverwriteFloat(next);
            }

            int loopTop = i.NumVal;
            int clearToInclusive = i.NumVal2;
            if (clearToInclusive < 0)
            {
                return loopTop;
            }

            ValueSlot[] scope = stackframe.LocalScope;
            int controlSlot = i.Symbol.IndexValue;
            int firstClearedSlot = controlSlot + 1;
            if (clearToInclusive == firstClearedSlot)
            {
                scope[firstClearedSlot] = default;
            }
            else if (clearToInclusive > firstClearedSlot)
            {
                for (int slot = firstClearedSlot; slot <= clearToInclusive; slot++)
                {
                    scope[slot] = default;
                }
            }

            if (integerLoop)
            {
                scope[controlSlot].AssignFreshInteger(nextInteger);
            }
            else
            {
                scope[controlSlot].AssignFreshNumber(nextFloat);
            }

            return loopTop + 2;
        }

        private void ExecCNot(in Instruction i)
        {
            ref LuaValue value = ref _valueStack.PeekReference(0);
            ref LuaValue not = ref _valueStack.PeekReference(1);
            if (not.Type == DataType.Boolean && value.Type is not (DataType.Tuple or DataType.Void))
            {
                bool result = LuaValue.CastToBool(in not)
                    ? !LuaValue.CastToBool(in value)
                    : LuaValue.CastToBool(in value);
                _valueStack.Set(1, LuaValue.FromBoolean(result));
                _valueStack.RemoveLastDeferred(1);
                return;
            }

            ExecCNotSlow();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ExecCNotSlow()
        {
            LuaValue value = _valueStack.Pop().ToScalar();
            LuaValue not = _valueStack.Pop().ToScalar();

            if (not.Type != DataType.Boolean)
            {
                throw new InternalErrorException("CNOT had non-bool arg");
            }

            _valueStack.Push(
                LuaValue.FromBoolean(
                    LuaValue.CastToBool(in not)
                        ? !LuaValue.CastToBool(in value)
                        : LuaValue.CastToBool(in value)
                )
            );
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ExecNot(in Instruction i)
        {
            ref LuaValue value = ref _valueStack.PeekReference(0);
            if (value.Type is not (DataType.Tuple or DataType.Void))
            {
                _valueStack.ReplaceTop(LuaValue.FromBoolean(!LuaValue.CastToBool(in value)));
                return;
            }

            ExecNotSlow();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ExecNotSlow()
        {
            LuaValue value = _valueStack.Pop().ToScalar();
            _valueStack.Push(LuaValue.FromBoolean(!LuaValue.CastToBool(in value)));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool PopScalarIsNil()
        {
            LuaValue value = _valueStack.Pop().ToScalar();
            return value.Type is DataType.Nil or DataType.Void;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool PopScalarTruthy()
        {
            LuaValue value = _valueStack.Pop().ToScalar();
            return LuaValue.CastToBool(in value);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ScalarizeTopSlow()
        {
            LuaValue value = _valueStack.Pop().ToScalar();
            _valueStack.Push(value);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ExecuteToBool()
        {
            ref LuaValue value = ref _valueStack.PeekReference();
            if (value.Type is DataType.Tuple or DataType.Void)
            {
                ExecuteToBoolSlow();
                return;
            }

            _valueStack.ReplaceTop(LuaValue.FromBoolean(LuaValue.CastToBool(in value)));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ExecuteToBoolSlow()
        {
            LuaValue value = _valueStack.Pop().ToScalar();
            _valueStack.Push(LuaValue.FromBoolean(LuaValue.CastToBool(in value)));
        }

        /// <summary>
        /// Executes the supplied <see cref="OpCode.BeginFn"/> and, when no debugger or instruction
        /// accounting needs to observe the separate instruction, the <see cref="OpCode.Args"/>
        /// parameter binding that usually follows it.
        /// </summary>
        /// <returns>The next instruction index.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int ExecBeginFnAndFusedArgs(
            in Instruction begin,
            int nextIndex,
            InstructionStore code,
            bool trackInstructionBudget,
            CallStackItem frame
        )
        {
            ExecBeginFn(in begin, nextIndex, frame);

            // Most compiled function bodies start with BeginFn followed by Args; zero-parameter
            // and environment-prologue functions skip the pair, so the guard below checks the
            // actual opcode.
            if (
                !trackInstructionBudget
                && _debug.DebuggerAttached == null
                && (uint)nextIndex < (uint)code.Count
            )
            {
                ref readonly Instruction next = ref code.GetExecutable(nextIndex);
                if (next.OpCode == OpCode.Args)
                {
                    // Bind the parameters in the same dispatch. Errors report the Args source
                    // line, matching the separate dispatch.
                    ExecArgs(in next, frame);
                    return nextIndex + 1;
                }
            }

            return nextIndex;
        }

        /// <summary>
        /// Out-of-line entry for separate <see cref="OpCode.BeginFn"/> dispatches so the fused
        /// Meta/BeginFn hot path is the only copy inlined into the dispatch loop.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBeginFnAndFusedArgsOutOfLine(
            in Instruction begin,
            int nextIndex,
            InstructionStore code,
            bool trackInstructionBudget,
            CallStackItem frame
        )
        {
            return ExecBeginFnAndFusedArgs(
                in begin,
                nextIndex,
                code,
                trackInstructionBudget,
                frame
            );
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ExecBeginFn(in Instruction i, int instructionPtr, CallStackItem cur)
        {
            cur.DebugSymbols = i.SymbolList;
            ValueSlot[] localScope = cur.LocalScope;
            // Retained scopes are cleared by CallStackItem.Reset when their frame is returned
            // to the pool, and oversized scopes are returned to the shared pool with
            // clearArray: true, so a matching retained scope is already zeroed.
            if (localScope == null || localScope.Length < i.NumVal)
            {
                EnsureBeginFnLocalScope(cur, localScope, i.NumVal);
            }

            if (i.NumVal > cur.LocalScopeClearCount)
            {
                cur.LocalScopeClearCount = i.NumVal;
            }

            // Only frames with to-be-closed locals need block-close bookkeeping. Ordinary
            // functions (the overwhelming majority of calls) must not rent and return pooled
            // lists, sets, or lock their per-thread pools on every call. The compiler stores -1
            // when the root block declares no to-be-closed variable, so the common path skips
            // the symbol scan entirely.
            if (i.NumVal2 >= 0 || cur.BlocksToClose != null || cur.ToBeClosedIndices != null)
            {
                ExecBeginFnRootClosers(cur, in i);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void EnsureBeginFnLocalScope(
            CallStackItem cur,
            ValueSlot[] localScope,
            int localCount
        )
        {
            if (localScope != null)
            {
                SystemArrayPool<ValueSlot>.Return(localScope, clearArray: true);
            }

            ValueSlot[] rented = SystemArrayPool<ValueSlot>.Rent(localCount);
            CallStackItemPool.RecordLocalScopeRentalForTests();
            cur.LocalScope = rented;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ExecBeginFnRootClosers(CallStackItem cur, in Instruction i)
        {
            int rootBlockLastIndex = i.NumVal2;
            SymbolRef[] symbols = i.SymbolList;
            List<SymbolRef> rootClosers = null;

            if (symbols != null && symbols.Length > 0 && rootBlockLastIndex >= 0)
            {
                foreach (SymbolRef symbol in symbols)
                {
                    if (
                        symbol != null
                        && symbol.IsToBeClosed
                        && symbol.IndexValue <= rootBlockLastIndex
                    )
                    {
                        rootClosers ??= ListPool<SymbolRef>.Rent();
                        rootClosers.Add(symbol);
                    }
                }
            }

            if (cur.BlocksToClose != null)
            {
                // Return all inner lists before clearing the outer list
                foreach (List<SymbolRef> innerList in cur.BlocksToClose)
                {
                    ListPool<SymbolRef>.Return(innerList);
                }
                cur.BlocksToClose.Clear();

                if (rootClosers == null)
                {
                    ListPool<List<SymbolRef>>.Return(cur.BlocksToClose);
                    cur.BlocksToClose = null;
                }
            }
            else if (rootClosers != null)
            {
                cur.BlocksToClose = ListPool<List<SymbolRef>>.Rent();
            }

            if (rootClosers != null)
            {
                cur.BlocksToClose.Add(rootClosers);

                if (cur.ToBeClosedIndices == null)
                {
                    cur.ToBeClosedIndices = HashSetPool<int>.Rent();
                }
                else
                {
                    cur.ToBeClosedIndices.Clear();
                }

                foreach (SymbolRef symbol in rootClosers)
                {
                    cur.ToBeClosedIndices.Add(symbol.IndexValue);
                }
            }
            else
            {
                ListPool<SymbolRef>.Return(rootClosers);
                if (cur.ToBeClosedIndices != null)
                {
                    cur.ToBeClosedIndices.Clear();
                    HashSetPool<int>.Return(cur.ToBeClosedIndices);
                    cur.ToBeClosedIndices = null;
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private CallStackItem PopToBasePointer()
        {
            CallStackItem csi = _executionStack.Pop();
            if (csi.BasePointer >= 0)
            {
                _valueStack.CropAtCount(csi.BasePointer);
            }

            return csi;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int PopExecStackAndCheckVStack(int vstackguard)
        {
            CallStackItem xs = _executionStack.Pop();
            if (vstackguard != xs.BasePointer)
            {
                ReturnCallFrame(xs);
                throw new InternalErrorException("StackGuard violation");
            }

            int returnAddress = xs.ReturnAddress;
            ReturnCallFrame(xs);
            return returnAddress;
        }

        private IList<LuaValue> CreateArgsListForFunctionCall(int numargs, int offsFromTop)
        {
            if (numargs == 0)
            {
                return Array.Empty<LuaValue>();
            }

            LuaValue lastParam = _valueStack.Peek(offsFromTop);

            // Handle tuple expansion: when the last argument is a tuple, it needs special handling.
            // In Lua, when a function/varargs returns multiple values (or no values), those values
            // are expanded in the argument list, not passed as a single tuple argument.
            // - Empty tuple (0 elements): contributes 0 arguments
            // - Single-element tuple: contributes 1 argument (the element)
            // - Multi-element tuple: contributes N arguments (all elements)
            if (lastParam.Type == DataType.Tuple)
            {
                int tupleLength = lastParam.Tuple.Length;

                // Empty tuple: skip it entirely, return only the preceding arguments
                if (tupleLength == 0)
                {
                    if (numargs == 1)
                    {
                        return Array.Empty<LuaValue>();
                    }

                    // Return all arguments except the last (empty) tuple
                    return new Slice<LuaValue>(
                        _valueStack,
                        _valueStack.Count - numargs - offsFromTop,
                        numargs - 1,
                        false
                    );
                }

                // Single-element tuple: use just the first element
                if (tupleLength == 1)
                {
                    // Note: We can't use ListPool here because the caller needs the list
                    // to persist until ExecArgs completes.
#pragma warning disable NS1001 // Tuple expansion currently materializes an escaped argument list until A5 stack windows land.
                    List<LuaValue> values = new(numargs);
#pragma warning restore NS1001

                    for (int idx = 0; idx < numargs - 1; idx++)
                    {
                        values.Add(_valueStack.Peek(numargs - idx - 1 + offsFromTop));
                    }

                    values.Add(lastParam.Tuple[0]);
                    return values;
                }

                // Multi-element tuple: expand all elements
                // Note: We can't use ListPool here because the caller needs the list
                // to persist until ExecArgs completes.
#pragma warning disable NS1001 // Tuple expansion currently materializes an escaped argument list until A5 stack windows land.
                List<LuaValue> expandedValues = new(numargs - 1 + tupleLength);
#pragma warning restore NS1001

                for (int idx = 0; idx < numargs - 1; idx++)
                {
                    expandedValues.Add(_valueStack.Peek(numargs - idx - 1 + offsFromTop));
                }

                for (int idx = 0; idx < tupleLength; idx++)
                {
                    expandedValues.Add(lastParam.Tuple[idx]);
                }

                return expandedValues;
            }
            else
            {
                return new Slice<LuaValue>(
                    _valueStack,
                    _valueStack.Count - numargs - offsFromTop,
                    numargs,
                    false
                );
            }
        }

        private readonly ref struct VmCallArguments
        {
            private readonly ReadOnlySpan<LuaValue> _storedArguments;
            private readonly LuaValue[] _expandedTail;
            private readonly int _prefixCount;

            internal VmCallArguments(ReadOnlySpan<LuaValue> storedArguments)
            {
                _storedArguments = storedArguments;

                // A trailing call or `...` contributes all its values: a tuple expands, and
                // Void (a call that returned nothing) contributes none, including as the last
                // value of an expanded tuple (pcall of a function that returned nothing).
                if (storedArguments.Length > 0 && storedArguments[^1].Type == DataType.Tuple)
                {
                    _expandedTail = storedArguments[^1].Tuple;
                    _prefixCount = storedArguments.Length - 1;
                    int tailCount = _expandedTail.Length;
                    if (tailCount > 0 && _expandedTail[tailCount - 1].Type == DataType.Void)
                    {
                        tailCount--;
                    }

                    Count = _prefixCount + tailCount;
                }
                else if (storedArguments.Length > 0 && storedArguments[^1].Type == DataType.Void)
                {
                    _expandedTail = null;
                    _prefixCount = storedArguments.Length - 1;
                    Count = _prefixCount;
                }
                else
                {
                    _expandedTail = null;
                    _prefixCount = storedArguments.Length;
                    Count = storedArguments.Length;
                }
            }

            internal int Count { get; }

            /// <summary>
            /// Tries to expose the arguments as one contiguous span. Returns <c>false</c> only
            /// when the final stored argument is a tuple that must be expanded; a trailing void
            /// contributes no values and remains contiguous.
            /// </summary>
            internal bool TryGetContiguous(out ReadOnlySpan<LuaValue> arguments)
            {
                if (_expandedTail == null)
                {
                    arguments = _storedArguments.Slice(0, Count);
                    return true;
                }

                arguments = default;
                return false;
            }

            internal LuaValue this[int index]
            {
                get
                {
                    if ((uint)index >= (uint)Count)
                    {
                        throw new ArgumentOutOfRangeException(nameof(index));
                    }

                    return index < _prefixCount
                        ? _storedArguments[index]
                        : _expandedTail[index - _prefixCount];
                }
            }
        }

        private VmCallArguments CreateArgsViewForFunctionCall(int numargs, int offsFromTop)
        {
            int start = _valueStack.Count - numargs - offsFromTop;
            if (!_valueStack.TryGetSpan(start, numargs, out ReadOnlySpan<LuaValue> arguments))
            {
                throw new InternalErrorException("Invalid function argument stack range");
            }

            return new VmCallArguments(arguments);
        }

        /// <summary>
        /// Binds call arguments for the current frame. The exact one-scalar-argument path stays
        /// inline with the dispatch loop; every other shape defers to the out-of-line binder so
        /// JIT compilation cost and native instruction growth stay bounded.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void ExecArgs(in Instruction instruction, CallStackItem frame)
        {
            int numargs = frame.ArgumentCount;
            SymbolRef[] symbols = instruction.SymbolList;
            if (symbols.Length == 1)
            {
                SymbolRef symbol = symbols[0];
                if (!symbol.IsVarArgs && numargs == 1)
                {
                    ref readonly LuaValue singleArgument = ref _valueStack.PeekReference();
                    if (
                        singleArgument.Type != DataType.Tuple
                        && singleArgument.Type != DataType.Void
                    )
                    {
                        frame.LocalScope[symbol.IndexValue].Assign(singleArgument);
                        return;
                    }
                }
            }
            else if (symbols.Length == 2 && numargs == 2)
            {
                SymbolRef firstSymbol = symbols[0];
                SymbolRef secondSymbol = symbols[1];
                if (!firstSymbol.IsVarArgs && !secondSymbol.IsVarArgs)
                {
                    ref readonly LuaValue lastArgument = ref _valueStack.PeekReference();
                    ref readonly LuaValue firstArgument = ref _valueStack.PeekReference(1);
                    if (
                        firstArgument.Type != DataType.Tuple
                        && firstArgument.Type != DataType.Void
                        && lastArgument.Type != DataType.Tuple
                        && lastArgument.Type != DataType.Void
                    )
                    {
                        ValueSlot[] scope = frame.LocalScope;
                        scope[firstSymbol.IndexValue].Assign(in firstArgument);
                        scope[secondSymbol.IndexValue].Assign(in lastArgument);
                        return;
                    }
                }
            }
            ExecArgsDispatchSlow(in instruction, frame);
        }

        /// <summary>
        /// Out-of-line entry for separate <see cref="OpCode.Args"/> dispatches so only the hot
        /// fused Meta/BeginFn entry carries an inlined copy of the binder in the dispatch loop.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ExecArgsOutOfLine(in Instruction instruction, CallStackItem frame)
        {
            ExecArgs(in instruction, frame);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ExecArgsDispatchSlow(in Instruction instruction, CallStackItem frame)
        {
            int numargs = frame.ArgumentCount;
            SymbolRef[] symbols = instruction.SymbolList;
            if (numargs == 4 && symbols.Length == 4)
            {
                ExecArgsFixedFour(frame, in instruction, symbols);
                return;
            }

            ExecArgsDispatchSlowCore(frame, in instruction, numargs, symbols);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ExecArgsDispatchSlowCore(
            CallStackItem frame,
            in Instruction instruction,
            int numargs,
            SymbolRef[] symbols
        )
        {
            if (symbols.Length == 0)
            {
                if (numargs != 0)
                {
                    ExecArgsValidateEmptyStack(numargs);
                }

                return;
            }

            // One plain parameter is by far the most common Lua signature. Reject the varargs
            // marker and multi-parameter signatures before entering the general binder so the
            // single-argument fast path keeps a small dispatch frame.
            if (symbols.Length == 1)
            {
                SymbolRef symbol = symbols[0];
                if (!symbol.IsVarArgs)
                {
                    int slot = symbol.IndexValue;
                    if (numargs == 1)
                    {
                        ref readonly LuaValue singleArgument = ref _valueStack.PeekReference();
                        if (
                            singleArgument.Type != DataType.Tuple
                            && singleArgument.Type != DataType.Void
                        )
                        {
#if DEBUG
                            System.Diagnostics.Debug.Assert(!symbol.IsToBeClosed);
                            System.Diagnostics.Debug.Assert(
                                frame.ToBeClosedIndices == null
                                    || !frame.ToBeClosedIndices.Contains(slot)
                            );
#endif
                            frame.LocalScope[slot].Assign(singleArgument);
                            return;
                        }
                    }
                    else if (numargs == 0)
                    {
                        frame.LocalScope[slot].Assign(LuaValue.Nil);
                        return;
                    }
                }
            }
            else if (symbols.Length == 2)
            {
                SymbolRef firstSymbol = symbols[0];
                SymbolRef secondSymbol = symbols[1];
                if (!firstSymbol.IsVarArgs && !secondSymbol.IsVarArgs)
                {
                    int firstSlot = firstSymbol.IndexValue;
                    int secondSlot = secondSymbol.IndexValue;
#if DEBUG
                    System.Diagnostics.Debug.Assert(!firstSymbol.IsToBeClosed);
                    System.Diagnostics.Debug.Assert(!secondSymbol.IsToBeClosed);
                    System.Diagnostics.Debug.Assert(
                        frame.ToBeClosedIndices == null
                            || (
                                !frame.ToBeClosedIndices.Contains(firstSlot)
                                && !frame.ToBeClosedIndices.Contains(secondSlot)
                            )
                    );
#endif
                    if (numargs == 2)
                    {
                        ref readonly LuaValue lastArgument = ref _valueStack.PeekReference();
                        ref readonly LuaValue firstArgument = ref _valueStack.PeekReference(1);
                        if (
                            firstArgument.Type != DataType.Tuple
                            && firstArgument.Type != DataType.Void
                            && lastArgument.Type != DataType.Tuple
                            && lastArgument.Type != DataType.Void
                        )
                        {
                            ValueSlot[] scope = frame.LocalScope;
                            scope[firstSlot].Assign(in firstArgument);
                            scope[secondSlot].Assign(in lastArgument);
                            return;
                        }
                    }
                    else if (numargs == 1)
                    {
                        ref readonly LuaValue argument = ref _valueStack.PeekReference();
                        if (argument.Type != DataType.Tuple && argument.Type != DataType.Void)
                        {
                            ValueSlot[] scope = frame.LocalScope;
                            scope[firstSlot].Assign(in argument);
                            scope[secondSlot].Assign(LuaValue.Nil);
                            return;
                        }
                    }
                    else if (numargs == 0)
                    {
                        ValueSlot[] scope = frame.LocalScope;
                        scope[firstSlot].Assign(LuaValue.Nil);
                        scope[secondSlot].Assign(LuaValue.Nil);
                        return;
                    }
                }
            }
            else if (symbols.Length == numargs && (numargs == 3 || numargs == 4))
            {
                ExecArgsFixedMany(frame, in instruction, numargs);
                return;
            }

            ExecArgsGeneral(frame, in instruction, numargs);
        }

        /// <summary>
        /// Binds an exact four-parameter scalar call in a compact out-of-line helper so the hot
        /// fused dispatch frame stays small while avoiding the general binder.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ExecArgsFixedFour(
            CallStackItem frame,
            in Instruction instruction,
            SymbolRef[] symbols
        )
        {
            if (!symbols[3].IsVarArgs)
            {
                ref readonly LuaValue firstArgument = ref _valueStack.PeekReference(3);
                ref readonly LuaValue secondArgument = ref _valueStack.PeekReference(2);
                ref readonly LuaValue thirdArgument = ref _valueStack.PeekReference(1);
                ref readonly LuaValue fourthArgument = ref _valueStack.PeekReference();
                if (
                    firstArgument.Type != DataType.Tuple
                    && firstArgument.Type != DataType.Void
                    && secondArgument.Type != DataType.Tuple
                    && secondArgument.Type != DataType.Void
                    && thirdArgument.Type != DataType.Tuple
                    && thirdArgument.Type != DataType.Void
                    && fourthArgument.Type != DataType.Tuple
                    && fourthArgument.Type != DataType.Void
                )
                {
#if DEBUG
                    for (int assertIndex = 0; assertIndex < 4; assertIndex++)
                    {
                        System.Diagnostics.Debug.Assert(!symbols[assertIndex].IsToBeClosed);
                        System.Diagnostics.Debug.Assert(
                            frame.ToBeClosedIndices == null
                                || !frame.ToBeClosedIndices.Contains(
                                    symbols[assertIndex].IndexValue
                                )
                        );
                    }
#endif
                    ValueSlot[] scope = frame.LocalScope;
                    scope[symbols[0].IndexValue].Assign(in firstArgument);
                    scope[symbols[1].IndexValue].Assign(in secondArgument);
                    scope[symbols[2].IndexValue].Assign(in thirdArgument);
                    scope[symbols[3].IndexValue].Assign(in fourthArgument);
                    return;
                }
            }

            ExecArgsGeneral(frame, in instruction, 4);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ExecArgsFixedMany(CallStackItem frame, in Instruction instruction, int numargs)
        {
            SymbolRef[] symbols = instruction.SymbolList;
            if (!symbols[numargs - 1].IsVarArgs)
            {
                ref readonly LuaValue lastArgument = ref _valueStack.PeekReference();
                if (numargs == 3)
                {
                    ref readonly LuaValue secondArgument = ref _valueStack.PeekReference(1);
                    ref readonly LuaValue firstArgument = ref _valueStack.PeekReference(2);
                    if (
                        firstArgument.Type != DataType.Tuple
                        && firstArgument.Type != DataType.Void
                        && secondArgument.Type != DataType.Tuple
                        && secondArgument.Type != DataType.Void
                        && lastArgument.Type != DataType.Tuple
                        && lastArgument.Type != DataType.Void
                    )
                    {
#if DEBUG
                        for (int assertIndex = 0; assertIndex < 3; assertIndex++)
                        {
                            System.Diagnostics.Debug.Assert(!symbols[assertIndex].IsToBeClosed);
                            System.Diagnostics.Debug.Assert(
                                frame.ToBeClosedIndices == null
                                    || !frame.ToBeClosedIndices.Contains(
                                        symbols[assertIndex].IndexValue
                                    )
                            );
                        }
#endif
                        ValueSlot[] scope = frame.LocalScope;
                        scope[symbols[0].IndexValue].Assign(in firstArgument);
                        scope[symbols[1].IndexValue].Assign(in secondArgument);
                        scope[symbols[2].IndexValue].Assign(in lastArgument);
                        return;
                    }

                    ExecArgsGeneral(frame, in instruction, numargs: 3);
                    return;
                }

                ref readonly LuaValue thirdArgument = ref _valueStack.PeekReference(1);
                ref readonly LuaValue secondArgument4 = ref _valueStack.PeekReference(2);
                ref readonly LuaValue firstArgument4 = ref _valueStack.PeekReference(3);
                if (
                    firstArgument4.Type != DataType.Tuple
                    && firstArgument4.Type != DataType.Void
                    && secondArgument4.Type != DataType.Tuple
                    && secondArgument4.Type != DataType.Void
                    && thirdArgument.Type != DataType.Tuple
                    && thirdArgument.Type != DataType.Void
                    && lastArgument.Type != DataType.Tuple
                    && lastArgument.Type != DataType.Void
                )
                {
#if DEBUG
                    for (int assertIndex = 0; assertIndex < 4; assertIndex++)
                    {
                        System.Diagnostics.Debug.Assert(!symbols[assertIndex].IsToBeClosed);
                        System.Diagnostics.Debug.Assert(
                            frame.ToBeClosedIndices == null
                                || !frame.ToBeClosedIndices.Contains(
                                    symbols[assertIndex].IndexValue
                                )
                        );
                    }
#endif
                    ValueSlot[] scope = frame.LocalScope;
                    scope[symbols[0].IndexValue].Assign(in firstArgument4);
                    scope[symbols[1].IndexValue].Assign(in secondArgument4);
                    scope[symbols[2].IndexValue].Assign(in thirdArgument);
                    scope[symbols[3].IndexValue].Assign(in lastArgument);
                    return;
                }
            }

            ExecArgsGeneral(frame, in instruction, numargs);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ExecArgsValidateEmptyStack(int numargs)
        {
            if (!_valueStack.TryGetSpan(_valueStack.Count - numargs, numargs, out _))
            {
                throw new InternalErrorException("Invalid function argument stack range");
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ExecArgsGeneral(CallStackItem frame, in Instruction instruction, int numargs)
        {
            ValueSlot[] scope = frame.LocalScope;
            SymbolRef[] symbols = instruction.SymbolList;

            // The varargs symbol, when present, is the last parameter. Parameters before it are
            // fixed and map one-to-one onto the leading arguments.
            int lastIndex = symbols.Length - 1;
            bool hasVarargs = lastIndex >= 0 && symbols[lastIndex].IsVarArgs;
            int fixedCount = hasVarargs ? lastIndex : symbols.Length;

            // Function parameters are plain names at every Args emitter (FunctionDefinitionExpression,
            // ChunkStatement, and both Script dispatchers), so none can be to-be-closed, and this
            // frame is already the top of the execution stack. Assign straight into the slots
            // instead of re-entering AssignLocal, which repeats both lookups for every parameter.
            //
            // The overwhelming majority of calls have no varargs and no trailing expanded tuple or
            // void, so bind their arguments directly from the value-stack span. VmCallArguments
            // only needs to unpack the final argument when it expands to a different arity.
            if (!hasVarargs)
            {
                if (numargs == 0)
                {
                    for (int parameterIndex = 0; parameterIndex < fixedCount; parameterIndex++)
                    {
                        scope[symbols[parameterIndex].IndexValue].Assign(LuaValue.Nil);
                    }

                    return;
                }

                if (
                    _valueStack.Peek().Type is not (DataType.Tuple or DataType.Void)
                    && _valueStack.TryGetSpan(
                        _valueStack.Count - numargs,
                        numargs,
                        out ReadOnlySpan<LuaValue> directArguments
                    )
                )
                {
                    int directCopyCount = Math.Min(numargs, fixedCount);
#if DEBUG
                    for (int assertIndex = 0; assertIndex < directCopyCount; assertIndex++)
                    {
                        System.Diagnostics.Debug.Assert(!symbols[assertIndex].IsToBeClosed);
                        System.Diagnostics.Debug.Assert(
                            frame.ToBeClosedIndices == null
                                || !frame.ToBeClosedIndices.Contains(
                                    symbols[assertIndex].IndexValue
                                )
                        );
                    }
#endif
                    int copyIndex = 0;
                    for (; copyIndex < directCopyCount; copyIndex++)
                    {
                        scope[symbols[copyIndex].IndexValue]
                            .Assign(directArguments[copyIndex].ToScalar());
                    }

                    for (; copyIndex < fixedCount; copyIndex++)
                    {
                        scope[symbols[copyIndex].IndexValue].Assign(LuaValue.Nil);
                    }

                    return;
                }
            }

            ExecArgsSlow(frame, in instruction, numargs);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ExecArgsSlow(CallStackItem frame, in Instruction instruction, int numargs)
        {
            SymbolRef[] symbols = instruction.SymbolList;
            ValueSlot[] scope = frame.LocalScope;
            int lastIndex = symbols.Length - 1;
            bool hasVarargs = lastIndex >= 0 && symbols[lastIndex].IsVarArgs;
            int fixedCount = hasVarargs ? lastIndex : symbols.Length;

            // unpacks last tuple arguments to simplify a lot of code down under
            VmCallArguments argsList = CreateArgsViewForFunctionCall(numargs, 0);
            int copyCount = Math.Min(argsList.Count, fixedCount);
            int i = 0;
            if (copyCount > 0)
            {
#if DEBUG
                for (int assertIndex = 0; assertIndex < copyCount; assertIndex++)
                {
                    System.Diagnostics.Debug.Assert(!symbols[assertIndex].IsToBeClosed);
                    System.Diagnostics.Debug.Assert(
                        frame.ToBeClosedIndices == null
                            || !frame.ToBeClosedIndices.Contains(symbols[assertIndex].IndexValue)
                    );
                }
#endif

                if (argsList.TryGetContiguous(out ReadOnlySpan<LuaValue> arguments))
                {
                    for (; i < copyCount; i++)
                    {
                        scope[symbols[i].IndexValue].Assign(arguments[i].ToScalar());
                    }
                }
                else
                {
                    for (; i < copyCount; i++)
                    {
                        scope[symbols[i].IndexValue].Assign(argsList[i].ToScalar());
                    }
                }
            }

            for (; i < fixedCount; i++)
            {
                scope[symbols[i].IndexValue].Assign(LuaValue.Nil);
            }

            if (!hasVarargs)
            {
                return;
            }

            int len = argsList.Count - copyCount;

            // Handle empty varargs specially: use EmptyTuple to distinguish "zero arguments"
            // from "one nil argument". This is critical for select("#", ...) to return 0 when
            // no varargs are passed.
            if (len == 0)
            {
                scope[symbols[lastIndex].IndexValue].Assign(LuaValue.EmptyTuple);
                return;
            }

            LuaValue[] pooledVarargs = DynValueArrayPool.Rent(len);
            for (int ii = 0; ii < len; ii++)
            {
                pooledVarargs[ii] = argsList[fixedCount + ii].ToScalar();
            }

            LuaValue[] varargs = DynValueArrayPool.ToArrayAndReturn(pooledVarargs, len);
            scope[symbols[lastIndex].IndexValue]
                .Assign(LuaValue.NewTuple(InternalAdjustTuple(varargs)));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int InternalExecCallLuaNoTail(int argsCount, int instructionPtr, string debugText)
        {
            return InternalExecCallLuaNoTail(
                argsCount,
                instructionPtr,
                debugText,
                GetCurrentSourceRef(instructionPtr - 1)
            );
        }

        /// <summary>
        /// Dispatches a tail-call return site to a Lua function through the frame-reusing
        /// generic path, or to a direct CLR callback through the smaller fast path that keeps
        /// the same tail-request and method-call semantics.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private int InternalExecTailCall(
            int argsCount,
            int instructionPtr,
            bool thisCall,
            string debugText
        )
        {
            ref readonly LuaValue fn = ref _valueStack.PeekReference(argsCount);
            if (fn.Type == DataType.ClrFunction)
            {
                CheckSandboxCallStackDepth();
                CallbackFunction callback = fn.Callback;
                if (
                    !thisCall
                    && callback.FastBuiltin != FastBuiltinKind.None
                    && TryInvokeFastBuiltinCallback(callback, argsCount)
                )
                {
                    return instructionPtr;
                }

                return InternalExecTailCallClrFast(
                    callback,
                    argsCount,
                    instructionPtr,
                    GetCurrentSourceRef(instructionPtr - 1),
                    thisCall
                );
            }

            return InternalExecTailCallNonClr(argsCount, instructionPtr, thisCall, debugText);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int InternalExecTailCallNonClr(
            int argsCount,
            int instructionPtr,
            bool thisCall,
            string debugText
        )
        {
            ref readonly LuaValue fn = ref _valueStack.PeekReference(argsCount);
            if (fn.Type == DataType.Function)
            {
                CallStackItemFlags flags = thisCall ? CallStackItemFlags.MethodCall : default;
                return InternalExecCallLua(
                    argsCount,
                    instructionPtr,
                    fn,
                    null,
                    null,
                    flags,
                    LuaValue.Nil,
                    hasUnwindHandler: false,
                    allowTailCallFrameReuse: true,
                    discardResult: false
                );
            }

            return InternalExecCall(
                argsCount,
                instructionPtr,
                null,
                null,
                thisCall,
                debugText,
                allowTailCallFrameReuse: true
            );
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int InternalExecCallLuaNoTail(
            int argsCount,
            int instructionPtr,
            string debugText,
            SourceRef callingSourceRef
        )
        {
            ref readonly LuaValue fn = ref _valueStack.PeekReference(argsCount);
            if (fn.Type != DataType.Function)
            {
                if (fn.Type == DataType.ClrFunction)
                {
                    CheckSandboxCallStackDepth();
                    CallbackFunction callback = fn.Callback;
                    if (
                        callback.FastBuiltin != FastBuiltinKind.None
                        && TryInvokeFastBuiltinCallback(callback, argsCount)
                    )
                    {
                        return instructionPtr;
                    }

                    return InternalExecCallClrFast(
                        callback,
                        argsCount,
                        instructionPtr,
                        callingSourceRef
                    );
                }

                return InternalExecCallNonFunctionNoTail(argsCount, instructionPtr, debugText);
            }

            CheckSandboxCallStackDepth();
            Closure closure = fn.Function;
            CallStackItem frame = RentCallFrame();
            frame.BasePointer = _valueStack.Count - argsCount - 1;
            frame.ArgumentCount = argsCount;
            frame.ReturnAddress = instructionPtr;
            frame.DebugEntryPoint = closure.EntryPointByteCodeLocation;
            frame.CallingSourceRef = callingSourceRef;
            frame.ClosureScope = closure.ClosureContext;
            frame.FunctionClosure = closure;
            _executionStack.Push(frame);
            return frame.DebugEntryPoint;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int InternalExecCallNonFunctionNoTail(
            int argsCount,
            int instructionPtr,
            string debugText
        )
        {
            return InternalExecCall(
                argsCount,
                instructionPtr,
                null,
                null,
                false,
                debugText,
                allowTailCallFrameReuse: false
            );
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void InvokeNoContextArgumentViewCallback(
            CallbackFunction callback,
            int argsCount,
            bool isMethodCall,
            ref LuaValue result
        )
        {
            int offset = _valueStack.Count - argsCount;
            if (_valueStack.TryGetSpan(offset, argsCount, out ReadOnlySpan<LuaValue> span))
            {
                callback.InvokeArgumentViewNoContextSpan(_script, span, isMethodCall, ref result);
                return;
            }

            callback.InvokeArgumentViewStack(
                _script,
                _valueStack,
                offset,
                argsCount,
                isMethodCall,
                ref result
            );
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool TryInvokeFastBuiltinCallback(CallbackFunction callback, int argsCount)
        {
            FastBuiltinKind fastBuiltin = callback.FastBuiltin;
            if (argsCount != 1 || _debug.DebuggerAttached != null)
            {
                return false;
            }

            ref readonly LuaValue argument = ref _valueStack.PeekReference();
            if (argument.Type != DataType.Number || !callback.IsOwnedBy(_script))
            {
                return false;
            }

            double value = argument.Number;
            double computed;
            switch (fastBuiltin)
            {
                case FastBuiltinKind.Sin:
                    computed = Math.Sin(value);
                    break;
                case FastBuiltinKind.Cos:
                    computed = Math.Cos(value);
                    break;
                case FastBuiltinKind.Sqrt:
                    computed = Math.Sqrt(value);
                    break;
                default:
                    return false;
            }

            ref LuaValue resultSlot = ref _valueStack.PeekReference(1);
            resultSlot = LuaValue.NewFloat(computed);
            _valueStack.RemoveLast(1);
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int InternalExecCallClrFast(
            CallbackFunction callback,
            int argsCount,
            int instructionPtr,
            SourceRef callingSourceRef
        )
        {
            ReleaseDeferredValueStackSlots();
            LuaValue ret = default;
            CallStackItem frame = RentCallFrame();
            frame.ClrFunction = callback;
            frame.ReturnAddress = instructionPtr;
            frame.CallingSourceRef = callingSourceRef;
            frame.BasePointer = -1;
            frame.ArgumentCount = argsCount;
            _executionStack.Push(frame);

            try
            {
                if (callback.HasArgumentViewNoContextCallback)
                {
                    InvokeNoContextArgumentViewCallback(
                        callback,
                        argsCount,
                        isMethodCall: false,
                        ref ret
                    );
                }
                else if (callback.HasArgumentViewCallback)
                {
                    ScriptExecutionContext context = new(this, callback, callingSourceRef);
                    callback.InvokeArgumentViewStack(
                        context,
                        _valueStack,
                        _valueStack.Count - argsCount,
                        argsCount,
                        isMethodCall: false,
                        ref ret
                    );
                }
                else
                {
                    InvokeLegacyCallbackFromStackSlow(
                        callback,
                        argsCount,
                        callingSourceRef,
                        isMethodCall: false,
                        ref ret
                    );
                }
            }
            catch when (_pendingResumeAbort != null)
            {
                ThrowPendingResumeAbort();
                throw;
            }

            ThrowPendingResumeAbort();

            _valueStack.RemoveLastDeferred(argsCount + 1);
            frame.CallInputsConsumed = true;
            return CompleteClrFastCall(ret, instructionPtr, allowTailCallFrameReuse: false);
        }

        private int CompleteClrFastCall(
            LuaValue ret,
            int instructionPtr,
            bool allowTailCallFrameReuse
        )
        {
            DataType resultType = ret.Type;
            if (resultType == DataType.YieldRequest)
            {
                ValidateCallYield(ret);
                _valueStack.Push(ret);
                ReturnClrFastCallFrame(_executionStack.Pop());
                _resumeYieldWithSingleResult = false;
                _discardResumeResult = false;
                _savedInstructionPtr = instructionPtr;
                return YieldSpecialTrap;
            }

            _valueStack.Push(ret);
            ReturnClrFastCallFrame(_executionStack.Pop());
            if (resultType == DataType.TailCallRequest)
            {
                return CompleteClrFastTailCall(
                    instructionPtr,
                    allowTailCallFrameReuse: allowTailCallFrameReuse
                );
            }

            return instructionPtr;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int CompleteClrFastTailCall(int instructionPtr, bool allowTailCallFrameReuse)
        {
            return HandleTailRequest(
                instructionPtr,
                allowTailCallFrameReuse: allowTailCallFrameReuse,
                returnFlags: default,
                discardResult: false
            );
        }

        private int HandleTailRequest(
            int instructionPtr,
            bool allowTailCallFrameReuse,
            CallStackItemFlags returnFlags,
            bool discardResult
        )
        {
            return InternalCheckForTailRequests(
                instructionPtr,
                allowTailCallFrameReuse: allowTailCallFrameReuse,
                returnFlags: returnFlags,
                discardResult: discardResult,
                outerContinuation: null,
                outerErrorHandler: null,
                outerCannotYield: false,
                outerUnwindHandler: default,
                outerHasUnwindHandler: false
            );
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int InternalExecTailCallClrFast(
            CallbackFunction callback,
            int argsCount,
            int instructionPtr,
            SourceRef callingSourceRef,
            bool thisCall
        )
        {
            ReleaseDeferredValueStackSlots();
            LuaValue ret = default;
            CallStackItem frame = RentCallFrame();
            frame.ClrFunction = callback;
            frame.ReturnAddress = instructionPtr;
            frame.CallingSourceRef = callingSourceRef;
            frame.BasePointer = -1;
            frame.ArgumentCount = argsCount;
            if (thisCall)
            {
                frame.Flags = CallStackItemFlags.MethodCall;
            }

            _executionStack.Push(frame);

            try
            {
                if (callback.HasArgumentViewNoContextCallback)
                {
                    InvokeNoContextArgumentViewCallback(callback, argsCount, thisCall, ref ret);
                }
                else if (callback.HasArgumentViewCallback)
                {
                    ScriptExecutionContext context = new(this, callback, callingSourceRef);
                    callback.InvokeArgumentViewStack(
                        context,
                        _valueStack,
                        _valueStack.Count - argsCount,
                        argsCount,
                        isMethodCall: thisCall,
                        ref ret
                    );
                }
                else
                {
                    InvokeLegacyCallbackFromStackSlow(
                        callback,
                        argsCount,
                        callingSourceRef,
                        isMethodCall: thisCall,
                        ref ret
                    );
                }
            }
            catch when (_pendingResumeAbort != null)
            {
                ThrowPendingResumeAbort();
                throw;
            }

            ThrowPendingResumeAbort();

            _valueStack.RemoveLastDeferred(argsCount + 1);
            frame.CallInputsConsumed = true;
            return CompleteClrFastCall(ret, instructionPtr, allowTailCallFrameReuse: true);
        }

        private int InternalExecCall(
            int argsCount,
            int instructionPtr,
            CallbackFunction handler = null,
            CallbackFunction Continuation = null,
            bool thisCall = false,
            string debugText = null,
            bool allowTailCallFrameReuse = false,
            CallStackItemFlags returnFlags = default,
            bool discardResult = false
        )
        {
            return InternalExecCall(
                argsCount,
                instructionPtr,
                handler,
                Continuation,
                thisCall,
                debugText,
                LuaValue.Nil,
                hasUnwindHandler: false,
                allowTailCallFrameReuse,
                returnFlags,
                discardResult
            );
        }

        // Route by target type so each call path keeps only its own locals in its frame.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private int InternalExecCall(
            int argsCount,
            int instructionPtr,
            CallbackFunction handler,
            CallbackFunction Continuation,
            bool thisCall,
            string debugText,
            LuaValue unwindHandler,
            bool hasUnwindHandler,
            bool allowTailCallFrameReuse,
            CallStackItemFlags returnFlags,
            bool discardResult = false,
            bool cannotYield = false
        )
        {
            LuaValue fn = _valueStack.Peek(argsCount);
            CallStackItemFlags flags = returnFlags;
            if (thisCall)
            {
                flags |= CallStackItemFlags.MethodCall;
            }

            if (cannotYield)
            {
                flags |= CallStackItemFlags.CannotYield;
            }

            if (fn.Type == DataType.Function)
            {
                return InternalExecCallLua(
                    argsCount,
                    instructionPtr,
                    fn,
                    handler,
                    Continuation,
                    flags,
                    unwindHandler,
                    hasUnwindHandler,
                    allowTailCallFrameReuse,
                    discardResult
                );
            }

            if (fn.Type == DataType.ClrFunction)
            {
                return InternalExecCallClr(
                    argsCount,
                    instructionPtr,
                    fn.Callback,
                    handler,
                    Continuation,
                    thisCall,
                    flags,
                    returnFlags,
                    unwindHandler,
                    hasUnwindHandler,
                    allowTailCallFrameReuse,
                    discardResult
                );
            }

            return InternalExecCallNonFunction(
                argsCount,
                instructionPtr,
                fn,
                handler,
                Continuation,
                debugText,
                unwindHandler,
                hasUnwindHandler,
                allowTailCallFrameReuse,
                returnFlags,
                discardResult,
                cannotYield
            );
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int InternalExecCallLua(
            int argsCount,
            int instructionPtr,
            LuaValue fn,
            CallbackFunction handler,
            CallbackFunction continuation,
            CallStackItemFlags flags,
            LuaValue unwindHandler,
            bool hasUnwindHandler,
            bool allowTailCallFrameReuse,
            bool discardResult
        )
        {
            bool canReuseTailCallFrame =
                allowTailCallFrameReuse
                && CanReuseFrameForKnownTailCallSite(
                    instructionPtr,
                    handler,
                    continuation,
                    hasUnwindHandler
                );
            if (!canReuseTailCallFrame)
            {
                CheckSandboxCallStackDepth();
            }

            SourceRef callingSourceRef = GetCurrentSourceRef(instructionPtr - 1);
            CallbackFunction effectiveHandler = handler;
            CallbackFunction effectiveContinuation = continuation;
            LuaValue effectiveUnwindHandler = unwindHandler;
            bool hasEffectiveUnwindHandler = hasUnwindHandler;
            bool effectiveDiscardResult = discardResult;

            if (canReuseTailCallFrame)
            {
                TailCallFrameReuseState reuseState = PerformTco(instructionPtr, argsCount);
                instructionPtr = reuseState.ReturnAddress;
                effectiveHandler = reuseState.ErrorHandler;
                effectiveContinuation = reuseState.Continuation;
                effectiveUnwindHandler = reuseState.ErrorHandlerBeforeUnwind;
                hasEffectiveUnwindHandler = reuseState.HasErrorHandlerBeforeUnwind;
                flags |= CallStackItemFlags.TailCall | reuseState.ReturnFlags;
                effectiveDiscardResult |= reuseState.DiscardResult;
            }

            // BasePointer points at the function slot; RET crops the function and argument slots.
            Closure closure = fn.Function;
            CallStackItem frame = RentCallFrame();
            frame.BasePointer = _valueStack.Count - argsCount - 1;
            frame.ArgumentCount = argsCount;
            frame.ReturnAddress = instructionPtr;
            frame.DebugEntryPoint = closure.EntryPointByteCodeLocation;
            frame.CallingSourceRef = callingSourceRef;
            frame.ClosureScope = closure.ClosureContext;
            frame.FunctionClosure = closure;
            frame.ErrorHandler = effectiveHandler;
            frame.Continuation = effectiveContinuation;
            frame.SetErrorHandlerBeforeUnwind(effectiveUnwindHandler, hasEffectiveUnwindHandler);
            frame.Flags = flags;
            frame.DiscardResult = effectiveDiscardResult;
            _executionStack.Push(frame);
            return closure.EntryPointByteCodeLocation;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int InternalExecCallClr(
            int argsCount,
            int instructionPtr,
            CallbackFunction callback,
            CallbackFunction handler,
            CallbackFunction Continuation,
            bool thisCall,
            CallStackItemFlags flags,
            CallStackItemFlags returnFlags,
            LuaValue unwindHandler,
            bool hasUnwindHandler,
            bool allowTailCallFrameReuse,
            bool discardResult
        )
        {
            CheckSandboxCallStackDepth();
            SourceRef callingSourceRef = GetCurrentSourceRef(instructionPtr - 1);
            ReleaseDeferredValueStackSlots();

            CallStackItem frame = RentCallFrame();
            frame.ClrFunction = callback;
            frame.ReturnAddress = instructionPtr;
            frame.CallingSourceRef = callingSourceRef;
            frame.BasePointer = -1;
            frame.ArgumentCount = argsCount;
            frame.ErrorHandler = handler;
            frame.Continuation = Continuation;
            frame.SetErrorHandlerBeforeUnwind(unwindHandler, hasUnwindHandler);
            frame.Flags = flags;
            frame.DiscardResult = discardResult;
            _executionStack.Push(frame);

            LuaValue ret = default;
            try
            {
                if (callback.HasArgumentViewNoContextCallback)
                {
                    InvokeNoContextArgumentViewCallback(callback, argsCount, thisCall, ref ret);
                }
                else
                {
                    ScriptExecutionContext context = new(this, callback, callingSourceRef);
                    if (callback.HasArgumentViewCallback)
                    {
                        callback.InvokeArgumentViewStack(
                            context,
                            _valueStack,
                            _valueStack.Count - argsCount,
                            argsCount,
                            isMethodCall: thisCall,
                            ref ret
                        );
                    }
                    else
                    {
                        InvokeLegacyCallbackFromStack(
                            callback,
                            context,
                            argsCount,
                            isMethodCall: thisCall,
                            ref ret
                        );
                    }
                }
            }
            catch when (_pendingResumeAbort != null)
            {
                // A Lua 5.5 self-close aborts to the resume boundary with a longjmp that
                // host code cannot intercept. If the callback caught the internal abort and
                // raised a different exception, the abort still wins.
                ThrowPendingResumeAbort();
                throw;
            }

            ThrowPendingResumeAbort();

            _valueStack.RemoveLastDeferred(argsCount + 1);
            frame.CallInputsConsumed = true;
            // The CLR frame still owns the protected handler after its call inputs are consumed.
            if (ret.Type == DataType.YieldRequest)
            {
                ValidateCallYield(ret);
            }

            bool frameCannotYield = (frame.Flags & CallStackItemFlags.CannotYield) != 0;
            if (
                frame.Continuation != null
                && ret.Type is not DataType.TailCallRequest and not DataType.YieldRequest
            )
            {
                return CompleteClrCallWithContinuation(
                    frame,
                    ret,
                    instructionPtr,
                    callingSourceRef,
                    allowTailCallFrameReuse,
                    returnFlags,
                    discardResult,
                    frameCannotYield
                );
            }

            if (ret.Type is not DataType.TailCallRequest and not DataType.YieldRequest)
            {
                // Complete the common CLR result here; continuation and tail-request
                // handling live in non-inlined helpers to keep this frame small.
                if (!discardResult)
                {
                    if ((returnFlags & CallStackItemFlags.SingleOperatorResult) != 0)
                    {
                        ret = AdjustCallResult(ret, returnFlags);
                    }

                    _valueStack.Push(ret);
                    ReturnCallFrame(_executionStack.Pop());
                    return instructionPtr;
                }

                if (
                    (returnFlags & CallStackItemFlags.SingleOperatorResult) == 0
                    && _valueStack.Count > 0
                    && _valueStack.Peek().Type
                        is not DataType.TailCallRequest
                            and not DataType.YieldRequest
                )
                {
                    ReturnCallFrame(_executionStack.Pop());
                    return instructionPtr;
                }
            }

            return CompleteClrCallSlow(
                frame,
                ret,
                instructionPtr,
                allowTailCallFrameReuse,
                returnFlags,
                discardResult,
                frameCannotYield
            );
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int CompleteClrCallWithContinuation(
            CallStackItem frame,
            LuaValue ret,
            int instructionPtr,
            SourceRef callingSourceRef,
            bool allowTailCallFrameReuse,
            CallStackItemFlags returnFlags,
            bool discardResult,
            bool frameCannotYield
        )
        {
            LuaValue frameUnwindHandler = frame.HasErrorHandlerBeforeUnwind
                ? frame.ErrorHandlerBeforeUnwind
                : LuaValue.Nil;
            bool frameHasUnwindHandler = frame.HasErrorHandlerBeforeUnwind;
            // A continuation may call back into Lua before it consumes the result.
            CopyBorrowedTupleIfNeeded(ref ret);
            CallbackFunction continuation = frame.Continuation;
            ScriptExecutionContext continuationContext = new(this, continuation, callingSourceRef);
            ReleaseDeferredValueStackSlots();
            ret = continuation.HasArgumentViewCallback
                ? continuation.InvokeArgumentViewFixed(in continuationContext, ret)
                : continuation.InvokeLegacyFixed(continuationContext, ret);
            if (ret.Type == DataType.TailCallRequest)
            {
                // The continuation already ran and returns a fully formed request;
                // only carry its error handler forward as a fallback.
                _valueStack.Push(ret);
                CallbackFunction continuationErrorHandler = frame.ErrorHandler;
                ReturnCallFrame(_executionStack.Pop());
                return InternalCheckForTailRequests(
                    instructionPtr,
                    allowTailCallFrameReuse,
                    returnFlags,
                    discardResult,
                    outerContinuation: null,
                    outerErrorHandler: continuationErrorHandler,
                    outerCannotYield: frameCannotYield,
                    outerUnwindHandler: frameUnwindHandler,
                    outerHasUnwindHandler: frameHasUnwindHandler
                );
            }

            ret = AdjustCallResult(ret, returnFlags);
            if (ret.Type == DataType.YieldRequest)
            {
                ValidateCallYield(ret);
            }

            if (
                !discardResult
                || ret.Type == DataType.YieldRequest
                || ret.Type == DataType.TailCallRequest
            )
            {
                _valueStack.Push(ret);
            }

            CallbackFunction frameContinuation = frame.Continuation;
            CallbackFunction frameErrorHandler = frame.ErrorHandler;
            ReturnCallFrame(_executionStack.Pop());

            return InternalCheckForTailRequests(
                instructionPtr,
                allowTailCallFrameReuse,
                returnFlags,
                discardResult,
                frameContinuation,
                frameErrorHandler,
                frameCannotYield,
                frameUnwindHandler,
                frameHasUnwindHandler
            );
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int CompleteClrCallSlow(
            CallStackItem frame,
            LuaValue ret,
            int instructionPtr,
            bool allowTailCallFrameReuse,
            CallStackItemFlags returnFlags,
            bool discardResult,
            bool frameCannotYield
        )
        {
            LuaValue frameUnwindHandler = frame.HasErrorHandlerBeforeUnwind
                ? frame.ErrorHandlerBeforeUnwind
                : LuaValue.Nil;
            bool frameHasUnwindHandler = frame.HasErrorHandlerBeforeUnwind;
            if (
                !discardResult
                || ret.Type == DataType.YieldRequest
                || ret.Type == DataType.TailCallRequest
            )
            {
                _valueStack.Push(ret);
            }

            CallbackFunction frameContinuation = frame.Continuation;
            CallbackFunction frameErrorHandler = frame.ErrorHandler;
            ReturnCallFrame(_executionStack.Pop());

            return InternalCheckForTailRequests(
                instructionPtr,
                allowTailCallFrameReuse,
                returnFlags,
                discardResult,
                frameContinuation,
                frameErrorHandler,
                frameCannotYield,
                frameUnwindHandler,
                frameHasUnwindHandler
            );
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int InternalExecCallNonFunction(
            int argsCount,
            int instructionPtr,
            LuaValue fn,
            CallbackFunction handler,
            CallbackFunction continuation,
            string debugText,
            LuaValue unwindHandler,
            bool hasUnwindHandler,
            bool allowTailCallFrameReuse,
            CallStackItemFlags returnFlags,
            bool discardResult,
            bool cannotYield
        )
        {
            bool canReuseTailCallFrame =
                allowTailCallFrameReuse
                && CanReuseFrameForKnownTailCallSite(
                    instructionPtr,
                    handler,
                    continuation,
                    hasUnwindHandler
                );
            if (!canReuseTailCallFrame)
            {
                CheckSandboxCallStackDepth();
            }

            // fallback to __call metamethod
            LuaValue m = GetMetamethod(fn, Metamethods.Call);

            if (m.IsNotNil() && CanCallMetamethod(m))
            {
                // Use pooled array for __call metamethod invocation
                using PooledResource<LuaValue[]> pooled = DynValueArrayPool.Get(
                    argsCount + 1,
                    out LuaValue[] tmp
                );

                for (int i = 0; i < argsCount + 1; i++)
                {
                    tmp[i] = _valueStack.Pop();
                }

                _valueStack.Push(m);

                for (int i = argsCount; i >= 0; i--)
                {
                    _valueStack.Push(tmp[i]);
                }

                CallStackItemFlags flags = returnFlags;
                if (cannotYield)
                {
                    flags |= CallStackItemFlags.CannotYield;
                }

                if (m.Type == DataType.Function)
                {
                    return InternalExecCallLua(
                        argsCount + 1,
                        instructionPtr,
                        m,
                        handler,
                        continuation,
                        flags,
                        unwindHandler,
                        hasUnwindHandler,
                        allowTailCallFrameReuse,
                        discardResult
                    );
                }

                if (m.Type == DataType.ClrFunction)
                {
                    return InternalExecCallClr(
                        argsCount + 1,
                        instructionPtr,
                        m.Callback,
                        handler,
                        continuation,
                        thisCall: false,
                        flags,
                        returnFlags,
                        unwindHandler,
                        hasUnwindHandler,
                        allowTailCallFrameReuse,
                        discardResult
                    );
                }

                return InternalExecCall(
                    argsCount + 1,
                    instructionPtr,
                    handler,
                    continuation,
                    false,
                    null,
                    unwindHandler: unwindHandler,
                    hasUnwindHandler: hasUnwindHandler,
                    allowTailCallFrameReuse: allowTailCallFrameReuse,
                    returnFlags: returnFlags,
                    discardResult: discardResult,
                    cannotYield: cannotYield
                );
            }

            throw ScriptRuntimeException.AttemptToCallNonFunc(fn.Type, debugText);
        }

        private bool CanReuseFrameForKnownTailCallSite(
            int instructionPtr,
            CallbackFunction handler,
            CallbackFunction continuation,
            bool hasUnwindHandler
        )
        {
            if (!IsTailCallReturnSite(instructionPtr))
            {
                return false;
            }

            CallStackItem currentFrame = _executionStack.Peek();
            return CanReuseFrameForLuaTailCall(
                currentFrame,
                handler,
                continuation,
                hasUnwindHandler
            );
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool IsTailCallReturnSite(int instructionPtr)
        {
            InstructionStore code = _code;
            if ((uint)instructionPtr >= (uint)code.Count)
            {
                return false;
            }

            ref readonly Instruction next = ref code.GetExecutableUnchecked(instructionPtr);
            return next.OpCode == OpCode.Ret && next.NumVal == 1;
        }

        private static bool CanReuseFrameForLuaTailCall(
            CallStackItem currentFrame,
            CallbackFunction handler,
            CallbackFunction continuation,
            bool hasUnwindHandler
        )
        {
            return currentFrame.ClrFunction == null
                && handler == null
                && continuation == null
                && !hasUnwindHandler
                && !HasPendingCloseHandlers(currentFrame);
        }

        private static bool HasPendingCloseHandlers(CallStackItem frame)
        {
            if (frame.ToBeClosedIndices != null && frame.ToBeClosedIndices.Count > 0)
            {
                return true;
            }

            if (frame.BlocksToClose == null)
            {
                return false;
            }

            foreach (List<SymbolRef> block in frame.BlocksToClose)
            {
                if (block != null && block.Count > 0)
                {
                    return true;
                }
            }

            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void InvokeLegacyCallbackFromStackSlow(
            CallbackFunction callback,
            int argsCount,
            SourceRef callingSourceRef,
            bool isMethodCall,
            ref LuaValue result
        )
        {
            ScriptExecutionContext context = new(this, callback, callingSourceRef);
            InvokeLegacyCallbackFromStack(callback, context, argsCount, isMethodCall, ref result);
        }

        private void InvokeLegacyCallbackFromStack(
            CallbackFunction callback,
            ScriptExecutionContext context,
            int argsCount,
            bool isMethodCall,
            ref LuaValue result
        )
        {
            if (argsCount > 0 && _valueStack.Peek(0).Type == DataType.Tuple)
            {
                IList<LuaValue> tupleExpandedArgs = CreateArgsListForFunctionCall(argsCount, 0);
                result = callback.InvokeLegacy(context, tupleExpandedArgs, isMethodCall);
                return;
            }

            switch (argsCount)
            {
                case 0:
                    result = callback.InvokeLegacyFixed(context, isMethodCall);
                    return;
                case 1:
                    result = callback.InvokeLegacyFixed(context, _valueStack.Peek(0), isMethodCall);
                    return;
                case 2:
                    result = callback.InvokeLegacyFixed(
                        context,
                        _valueStack.Peek(1),
                        _valueStack.Peek(0),
                        isMethodCall
                    );
                    return;
                case 3:
                    result = callback.InvokeLegacyFixed(
                        context,
                        _valueStack.Peek(2),
                        _valueStack.Peek(1),
                        _valueStack.Peek(0),
                        isMethodCall
                    );
                    return;
                case 4:
                    result = callback.InvokeLegacyFixed(
                        context,
                        _valueStack.Peek(3),
                        _valueStack.Peek(2),
                        _valueStack.Peek(1),
                        _valueStack.Peek(0),
                        isMethodCall
                    );
                    return;
                case 5:
                    result = callback.InvokeLegacyFixed(
                        context,
                        _valueStack.Peek(4),
                        _valueStack.Peek(3),
                        _valueStack.Peek(2),
                        _valueStack.Peek(1),
                        _valueStack.Peek(0),
                        isMethodCall
                    );
                    return;
                case 6:
                    result = callback.InvokeLegacyFixed(
                        context,
                        _valueStack.Peek(5),
                        _valueStack.Peek(4),
                        _valueStack.Peek(3),
                        _valueStack.Peek(2),
                        _valueStack.Peek(1),
                        _valueStack.Peek(0),
                        isMethodCall
                    );
                    return;
                case 7:
                    result = callback.InvokeLegacyFixed(
                        context,
                        _valueStack.Peek(6),
                        _valueStack.Peek(5),
                        _valueStack.Peek(4),
                        _valueStack.Peek(3),
                        _valueStack.Peek(2),
                        _valueStack.Peek(1),
                        _valueStack.Peek(0),
                        isMethodCall
                    );
                    return;
                default:
                    IList<LuaValue> args = CreateArgsListForFunctionCall(argsCount, 0);
                    result = callback.InvokeLegacy(context, args, isMethodCall);
                    return;
            }
        }

        private bool CanCallMetamethod(LuaValue metamethod)
        {
            return LuaVersionDefaults.Resolve(_script.Options.CompatibilityVersion)
                    >= LuaCompatibilityVersion.Lua54
                || metamethod.Type == DataType.Function
                || metamethod.Type == DataType.ClrFunction;
        }

        private TailCallFrameReuseState PerformTco(int instructionPtr, int argsCount)
        {
            System.Diagnostics.Debug.Assert(!HasPendingCloseHandlers(_executionStack.Peek()));

            // Use pooled array for tail call optimization
            using PooledResource<LuaValue[]> pooled = DynValueArrayPool.Get(
                argsCount + 1,
                out LuaValue[] args
            );

            // Remove all cur args and func ptr
            for (int i = 0; i <= argsCount; i++)
            {
                args[i] = _valueStack.Pop();
            }

            // perform a fake RET
            CallStackItem csi = PopToBasePointer();
            try
            {
                TailCallFrameReuseState reuseState = new(
                    csi.ReturnAddress,
                    csi.ErrorHandler,
                    csi.Continuation,
                    csi.ErrorHandlerBeforeUnwind,
                    csi.HasErrorHandlerBeforeUnwind,
                    csi.Flags & TailCallReuseFlags,
                    csi.DiscardResult
                );
                // PopToBasePointer already removed the function and argument slots.

                // Re-push all cur args and func ptr
                for (int i = argsCount; i >= 0; i--)
                {
                    _valueStack.Push(args[i]);
                }

                return reuseState;
            }
            finally
            {
                ReturnCallFrame(csi);
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool TryFastReturn(in Instruction i, out int returnPoint, CallStackItem csi)
        {
            returnPoint = 0;
            if (i.NumVal > 1)
            {
                return false;
            }

            if (
                (csi.Flags & (OperatorCallFlags | CallStackItemFlags.CannotYield)) != 0
                || csi.BlocksToClose != null
                || csi.Continuation != null
                || csi.ErrorHandler != null
                || csi.DiscardResult
            )
            {
                return false;
            }

            if (i.NumVal == 0)
            {
                return TryFastReturnVoid(csi, out returnPoint);
            }

            ref LuaValue returnValue = ref _valueStack.PeekReference();
            if (
                returnValue.Type
                is DataType.Tuple
                    or DataType.YieldRequest
                    or DataType.TailCallRequest
            )
            {
                return false;
            }

            int valueReturnPoint = csi.ReturnAddress;
            _executionStack.Pop();
            if (csi.BasePointer >= 0)
            {
                _valueStack.CropAtCountKeepingTop(csi.BasePointer);
            }

            ReturnCallFrame(csi);
            returnPoint = valueReturnPoint;
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool TryFastReturnVoid(CallStackItem csi, out int returnPoint)
        {
            int retpoint = csi.ReturnAddress;
            _executionStack.Pop();
            if (csi.BasePointer >= 0)
            {
                _valueStack.CropAtCount(csi.BasePointer);
            }

            ref LuaValue returnSlot = ref _valueStack.AppendReference();
            LuaValue.CopyVoidTo(ref returnSlot);
            ReturnCallFrame(csi);
            returnPoint = retpoint;
            return true;
        }

        private int ExecRet(in Instruction i, int instructionPtr, CallStackItem csi)
        {
            int retpoint = csi.ReturnAddress;

            LuaValue returnValue;

            if (i.NumVal == 0)
            {
                returnValue = LuaValue.Void;
            }
            else if (i.NumVal == 1)
            {
                returnValue = _valueStack.Pop();
                if (returnValue.Type == DataType.YieldRequest)
                {
                    ValidateCallYield(returnValue);
                }
            }
            else
            {
                throw new InternalErrorException("RET supports only 0 and 1 ret val scenarios");
            }

            // A returned tuple can outlive this frame (host return, close-handler reentry, or a
            // caller frame), so borrowed storage must be copied before any of those can happen.
            CopyBorrowedTupleIfNeeded(ref returnValue);

            if (csi.BlocksToClose != null)
            {
                CloseAllPendingBlocks(
                    csi,
                    LuaValue.Nil,
                    instructionPtr,
                    decorateCloseErrorsBeforeUnwind: true
                );
            }

            CallStackItem popped = PopToBasePointer();
            System.Diagnostics.Debug.Assert(object.ReferenceEquals(csi, popped));

            CallbackFunction continuation = csi.Continuation;
            CallbackFunction frameErrorHandler = csi.ErrorHandler;
            CallStackItemFlags returnFlags = csi.Flags & OperatorCallFlags;
            bool frameCannotYield = (csi.Flags & CallStackItemFlags.CannotYield) != 0;
            bool discardResult =
                csi.DiscardResult
                && continuation == null
                && returnValue.Type is not DataType.TailCallRequest and not DataType.YieldRequest;

            try
            {
                if (!discardResult)
                {
                    _valueStack.Push(returnValue);

                    if (returnValue.Type is DataType.TailCallRequest or DataType.YieldRequest)
                    {
                        retpoint = InternalCheckForTailRequests(
                            retpoint,
                            allowTailCallFrameReuse: false,
                            returnFlags,
                            discardResult: csi.DiscardResult,
                            outerCannotYield: frameCannotYield
                        );
                    }
                    else if (
                        continuation == null
                        && (returnFlags & CallStackItemFlags.SingleOperatorResult) != 0
                    )
                    {
                        _valueStack.Set(0, AdjustCallResult(returnValue, returnFlags));
                    }
                }
            }
            finally
            {
                ReturnCallFrame(csi);
            }

            if (continuation != null)
            {
                ScriptExecutionContext executionContext = new(this, continuation, i.SourceCodeRef);
                LuaValue continuationArgument = _valueStack.Pop();
                ReleaseDeferredValueStackSlots();
                // Argument-view continuations stay array-backed so TryGetSpan preserves
                // the public behavior of CallbackFunction.Invoke.
                LuaValue continuationReturn = continuation.HasArgumentViewCallback
#pragma warning disable NS1001 // Continuation resume materializes a one-value escaped argument until A5 removes this allocation.
                    ? continuation.Invoke(executionContext, new LuaValue[] { continuationArgument })
#pragma warning restore NS1001
                    : continuation.InvokeLegacyFixed(executionContext, continuationArgument);

                if (continuationReturn.Type == DataType.TailCallRequest)
                {
                    _valueStack.Push(continuationReturn);
                    retpoint = InternalCheckForTailRequests(
                        retpoint,
                        allowTailCallFrameReuse: false,
                        returnFlags,
                        discardResult: false,
                        outerErrorHandler: frameErrorHandler,
                        outerCannotYield: frameCannotYield
                    );
                }
                else
                {
                    if (continuationReturn.Type == DataType.YieldRequest)
                    {
                        if (frameCannotYield)
                        {
                            throw ScriptRuntimeException.CannotYield();
                        }

                        ValidateCallYield(continuationReturn);
                    }

                    _valueStack.Push(AdjustCallResult(continuationReturn, returnFlags));
                }
            }

            return retpoint;
        }

        private void ValidateCallYield(LuaValue result)
        {
            // Auto-yield saves the instruction pointer in the coroutine that requested it.
            if (result.YieldRequest.Forced)
            {
                throw new ScriptRuntimeException(
                    "cannot forward a forced coroutine yield through a Lua call"
                );
            }

            CheckLua51OperatorYieldBoundary();
            CheckClrCallYieldBoundary();
        }

        private int InternalCheckForTailRequests(
            int instructionPtr,
            bool allowTailCallFrameReuse,
            CallStackItemFlags returnFlags,
            bool discardResult = false,
            CallbackFunction outerContinuation = null,
            CallbackFunction outerErrorHandler = null,
            bool outerCannotYield = false,
            LuaValue outerUnwindHandler = default,
            bool outerHasUnwindHandler = false
        )
        {
            LuaValue tail = _valueStack.Peek(0);

            if (tail.Type == DataType.TailCallRequest)
            {
                _valueStack.Pop(); // discard tail call request

                TailCallData tcd = tail.TailCallData;
                if (
                    outerContinuation != null
                    || outerErrorHandler != null
                    || outerCannotYield
                    || outerHasUnwindHandler
                )
                {
                    // The dispatching CLR frame owned state that the returned request
                    // must carry forward.
                    bool cannotYield = tcd.CannotYield || outerCannotYield;
                    TailCallData composed = new()
                    {
                        Function = tcd.Function,
                        Args = tcd.Args,
                        CannotYield = cannotYield,
                        Continuation = ComposeContinuations(
                            tcd.Continuation,
                            outerContinuation,
                            cannotYield
                        ),
                        ErrorHandler = ComposeErrorHandlers(
                            tcd.ErrorHandler,
                            outerErrorHandler,
                            outerContinuation,
                            outerUnwindHandler,
                            outerHasUnwindHandler
                        ),
                    };
                    bool useOuterUnwind = tcd.ErrorHandler == null && outerHasUnwindHandler;
                    if (tcd.HasErrorHandlerBeforeUnwind || useOuterUnwind)
                    {
                        composed.ErrorHandlerBeforeUnwind = ComposePreUnwindHandlers(
                            tcd.ErrorHandlerBeforeUnwindValue,
                            tcd.HasErrorHandlerBeforeUnwind,
                            outerUnwindHandler,
                            useOuterUnwind
                        );
                    }

                    tcd = composed;
                }

                int valueStackBaseline = _valueStack.Count;
                int executionStackDepth = _executionStack.Count;
                _valueStack.Push(tcd.Function);

                ReadOnlySpan<LuaValue> tailArgs = tcd.ArgsSpan;
                for (int ii = 0; ii < tailArgs.Length; ii++)
                {
                    _valueStack.Push(tailArgs[ii]);
                }

                try
                {
                    return InternalExecCall(
                        tailArgs.Length,
                        instructionPtr,
                        tcd.ErrorHandler,
                        tcd.Continuation,
                        false,
                        null,
                        tcd.ErrorHandlerBeforeUnwindValue,
                        tcd.HasErrorHandlerBeforeUnwind,
                        allowTailCallFrameReuse,
                        returnFlags,
                        discardResult,
                        tcd.CannotYield
                    );
                }
                catch (ScriptRuntimeException exception)
                    when (tcd.ErrorHandler != null && _executionStack.Count == executionStackDepth)
                {
                    // A tail-call target can fail before any frame owns the request's error
                    // handler (for example a non-callable __tostring). Restore the value stack
                    // and route the failure through the protected call's handler here so pcall
                    // still catches it.
                    _valueStack.CropAtCount(valueStackBaseline);
                    _valueStack.ClearDeadRange();
                    return HandleTailCallDispatchError(
                        exception,
                        instructionPtr,
                        returnFlags,
                        discardResult,
                        tcd.ErrorHandler,
                        tcd.HasErrorHandlerBeforeUnwind,
                        tcd.ErrorHandlerBeforeUnwindValue
                    );
                }
            }
            else if (tail.Type == DataType.YieldRequest)
            {
                _resumeYieldWithSingleResult =
                    _canYield && (returnFlags & CallStackItemFlags.SingleOperatorResult) != 0;
                _discardResumeResult = discardResult;
                _savedInstructionPtr = instructionPtr;
                return YieldSpecialTrap;
            }

            if ((returnFlags & CallStackItemFlags.SingleOperatorResult) != 0)
            {
                _valueStack.Set(0, AdjustCallResult(tail, returnFlags));
            }

            return instructionPtr;
        }

        private int HandleTailCallDispatchError(
            ScriptRuntimeException exception,
            int instructionPtr,
            CallStackItemFlags returnFlags,
            bool discardResult,
            CallbackFunction errorHandler,
            bool hasErrorHandlerBeforeUnwind,
            LuaValue errorHandlerBeforeUnwind
        )
        {
            LuaCompatibilityVersion errorVersion = LuaVersionDefaults.Resolve(
                _script.CompatibilityVersion
            );
            SourceRef sourceRef = GetCurrentSourceRef(instructionPtr);
            if (hasErrorHandlerBeforeUnwind)
            {
                LuaValue leadingError = PerformMessageDecorationBeforeUnwind(
                    errorHandlerBeforeUnwind,
                    exception.GetErrorObject(),
                    sourceRef,
                    out string decoratedMessage
                );
                exception.SetErrorValue(leadingError);
                exception.DecoratedMessage = decoratedMessage;
                exception.ErrorHandlerBeforeUnwindDecorated = true;
            }

            using (
                PooledResource<LuaValue[]> pooled = DynValueArrayPool.Get(
                    1,
                    out LuaValue[] callbackArgs
                )
            )
            {
                callbackArgs[0] = exception.GetCaughtErrorObject(errorVersion);
                ReleaseDeferredValueStackSlots();
                LuaValue handled = errorHandler.Invoke(
                    new ScriptExecutionContext(this, errorHandler, sourceRef),
                    callbackArgs
                );
                if (
                    !discardResult
                    || handled.Type == DataType.YieldRequest
                    || handled.Type == DataType.TailCallRequest
                )
                {
                    _valueStack.Push(AdjustCallResult(handled, returnFlags));
                }
            }

            return instructionPtr;
        }

        private static CallbackFunction ComposeContinuations(
            CallbackFunction inner,
            CallbackFunction outer,
            bool cannotYield = false
        )
        {
            if (inner == null)
            {
                return outer;
            }

            if (outer == null)
            {
                return inner;
            }

            return new CallbackFunction(
                (context, args) =>
                {
                    LuaValue innerResult = InvokeContinuationArguments(context, inner, args);
                    if (innerResult.Type == DataType.YieldRequest)
                    {
                        throw ScriptRuntimeException.CannotYield();
                    }

                    if (innerResult.Type == DataType.TailCallRequest)
                    {
                        return LuaValue.NewTailCallReq(
                            ComposeTailRequest(
                                innerResult.TailCallData,
                                outerContinuation: outer,
                                outerErrorHandler: null,
                                cannotYield: cannotYield
                            )
                        );
                    }

                    return InvokeContinuationValue(context, outer, innerResult);
                },
                "continuation"
            );
        }

        private static TailCallData ComposeTailRequest(
            TailCallData tail,
            CallbackFunction outerContinuation,
            CallbackFunction outerErrorHandler,
            bool cannotYield
        )
        {
            bool composedCannotYield = tail.CannotYield || cannotYield;
            TailCallData composed = new()
            {
                Function = tail.Function,
                Args = tail.Args,
                CannotYield = composedCannotYield,
                Continuation = ComposeContinuations(
                    tail.Continuation,
                    outerContinuation,
                    composedCannotYield
                ),
                ErrorHandler = ComposeErrorHandlers(
                    tail.ErrorHandler,
                    outerErrorHandler,
                    outerContinuation
                ),
            };
            if (tail.HasErrorHandlerBeforeUnwind)
            {
                composed.ErrorHandlerBeforeUnwind = tail.ErrorHandlerBeforeUnwindValue;
            }

            return composed;
        }

        private static LuaValue ComposePreUnwindHandlers(
            LuaValue inner,
            bool hasInner,
            LuaValue outer,
            bool hasOuter
        )
        {
            if (!hasOuter)
            {
                return inner;
            }

            if (!hasInner)
            {
                return outer;
            }

            return LuaValue.NewCallback(
                (context, args) =>
                {
                    LuaValue currentError = context.Call(inner, args[0]);
                    return context.Call(outer, currentError);
                },
                "xpcall"
            );
        }

        private static CallbackFunction ComposeErrorHandlers(
            CallbackFunction inner,
            CallbackFunction outer,
            CallbackFunction outerContinuation,
            LuaValue outerUnwindHandler = default,
            bool hasOuterUnwindHandler = false
        )
        {
            if (inner == null)
            {
                return outer;
            }

            return new CallbackFunction(
                (context, args) =>
                {
                    try
                    {
                        LuaValue innerResult = InvokeContinuationValue(context, inner, args[0]);
                        if (innerResult.Type == DataType.YieldRequest)
                        {
                            throw ScriptRuntimeException.CannotYield();
                        }

                        if (innerResult.Type == DataType.TailCallRequest)
                        {
                            // Error handlers cannot yield; run recovery tails before
                            // the outer continuation sees their value.
                            innerResult = context.CompleteTailCall(innerResult);
                        }

                        return outerContinuation == null
                            ? innerResult
                            : InvokeContinuationValue(context, outerContinuation, innerResult);
                    }
                    catch (ScriptRuntimeException ex)
                    {
                        if (hasOuterUnwindHandler)
                        {
                            context.PerformMessageDecorationBeforeUnwind(outerUnwindHandler, ex);
                        }

                        if (outer == null)
                        {
                            throw;
                        }

                        LuaValue errorObject = ex.GetCaughtErrorObject(
                            context.Script.CompatibilityVersion
                        );
                        return InvokeContinuationValue(context, outer, errorObject);
                    }
                },
                "error-handler"
            );
        }

        private static LuaValue InvokeContinuationArguments(
            ScriptExecutionContext context,
            CallbackFunction callback,
            CallbackArguments args
        )
        {
            context.ReleaseDeferredValueStackSlots();
            LuaValue[] values = args.GetArray();
            LuaValue result = default;
            if (callback.HasArgumentViewCallback)
            {
                callback.InvokeArgumentViewStack(
                    context,
                    values,
                    0,
                    values.Length,
                    false,
                    ref result
                );
            }
            else
            {
                result = callback.InvokeLegacy(context, values, false);
            }

            return result;
        }

        private static LuaValue InvokeContinuationValue(
            ScriptExecutionContext context,
            CallbackFunction callback,
            LuaValue value
        )
        {
            context.ReleaseDeferredValueStackSlots();
            return callback.HasArgumentViewCallback
                ? callback.InvokeArgumentViewFixed(in context, value)
                : callback.InvokeLegacyFixed(context, value);
        }

        private static LuaValue AdjustCallResult(LuaValue result, CallStackItemFlags returnFlags)
        {
            if ((returnFlags & CallStackItemFlags.SingleOperatorResult) == 0)
            {
                return result;
            }

            LuaValue scalar = result.ToScalar();
            return scalar.IsVoid() ? LuaValue.Nil : scalar;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int ExecShortCircuitingOperator(in Instruction i, int instructionPtr)
        {
            bool expectedValToShortCircuit = i.OpCode == OpCode.JtOrPop;
            ref LuaValue peeked = ref _valueStack.PeekReference();
            if (peeked.Type is DataType.Tuple or DataType.Void)
            {
                return ExecShortCircuitingOperatorSlow(
                    i,
                    instructionPtr,
                    expectedValToShortCircuit
                );
            }

            if (LuaValue.CastToBool(in peeked) == expectedValToShortCircuit)
            {
                return i.NumVal;
            }

            _valueStack.RemoveLastDeferred(1);
            return instructionPtr;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecShortCircuitingOperatorSlow(
            in Instruction i,
            int instructionPtr,
            bool expectedValToShortCircuit
        )
        {
            LuaValue peeked = _valueStack.Pop();
            LuaValue op = peeked.ToScalar();

            // A multi-value left operand is the result and must be adjusted to one value
            // (Lua 5.4 §3.4.12). Compiling it unadjusted replaces the Scalar dispatch this
            // store performs; scalar operands already sit in the slot, so they skip it.
            if (LuaValue.CastToBool(in op) == expectedValToShortCircuit)
            {
                _valueStack.Push(op);
                return i.NumVal;
            }

            return instructionPtr;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int ExecBinaryLiteralAdd(in Instruction i, int instructionPtr)
        {
            ref LuaValue left = ref _valueStack.PeekReference();
            ref readonly LuaValue right = ref _code.GetValueReferenceAt(i.ValueIndex);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                if (left.IsInteger && right.IsInteger && !_script.Options.IsFloatOnlyArithmetic)
                {
                    left.OverwriteInteger(unchecked(left.IntegerPayload + right.IntegerPayload));
                }
                else
                {
                    left.OverwriteFloat(left.Number + right.Number);
                }

                return instructionPtr;
            }

            return ExecBinaryLiteralAddSlow(i.ValueIndex, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralAddSlow(int valueIndex, int instructionPtr)
        {
            _valueStack.Push(_code.GetValueAt(valueIndex));
            return ExecAddSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralSub(in Instruction i, int instructionPtr)
        {
            ref LuaValue left = ref _valueStack.PeekReference();
            ref readonly LuaValue right = ref _code.GetValueReferenceAt(i.ValueIndex);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                if (left.IsInteger && right.IsInteger && !_script.Options.IsFloatOnlyArithmetic)
                {
                    left.OverwriteInteger(unchecked(left.IntegerPayload - right.IntegerPayload));
                }
                else
                {
                    left.OverwriteFloat(left.Number - right.Number);
                }

                return instructionPtr;
            }

            return ExecBinaryLiteralSubSlow(i.ValueIndex, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralSubSlow(int valueIndex, int instructionPtr)
        {
            _valueStack.Push(_code.GetValueAt(valueIndex));
            return ExecSubSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralMul(in Instruction i, int instructionPtr)
        {
            ref LuaValue left = ref _valueStack.PeekReference();
            ref readonly LuaValue right = ref _code.GetValueReferenceAt(i.ValueIndex);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                if (left.IsInteger && right.IsInteger && !_script.Options.IsFloatOnlyArithmetic)
                {
                    left.OverwriteInteger(unchecked(left.IntegerPayload * right.IntegerPayload));
                }
                else
                {
                    left.OverwriteFloat(left.Number * right.Number);
                }

                return instructionPtr;
            }

            return ExecBinaryLiteralMulSlow(i.ValueIndex, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralMulSlow(int valueIndex, int instructionPtr)
        {
            _valueStack.Push(_code.GetValueAt(valueIndex));
            return ExecMulSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralDiv(in Instruction i, int instructionPtr)
        {
            ref LuaValue left = ref _valueStack.PeekReference();
            ref readonly LuaValue right = ref _code.GetValueReferenceAt(i.ValueIndex);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                left.OverwriteFloat(left.Number / right.Number);
                return instructionPtr;
            }

            return ExecBinaryLiteralDivSlow(i.ValueIndex, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralDivSlow(int valueIndex, int instructionPtr)
        {
            _valueStack.Push(_code.GetValueAt(valueIndex));
            return ExecDivSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralPower(in Instruction i, int instructionPtr)
        {
            ref LuaValue left = ref _valueStack.PeekReference();
            ref readonly LuaValue right = ref _code.GetValueReferenceAt(i.ValueIndex);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                left.OverwriteFloat(Math.Pow(left.Number, right.Number));
                return instructionPtr;
            }

            return ExecBinaryLiteralPowerSlow(i.ValueIndex, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralPowerSlow(int valueIndex, int instructionPtr)
        {
            _valueStack.Push(_code.GetValueAt(valueIndex));
            return ExecPowerSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralMod(in Instruction i, int instructionPtr)
        {
            ref LuaValue left = ref _valueStack.PeekReference();
            ref readonly LuaValue right = ref _code.GetValueReferenceAt(i.ValueIndex);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                if (left.IsInteger && right.IsInteger && !_script.Options.IsFloatOnlyArithmetic)
                {
                    long divisor = right.IntegerPayload;
                    if (divisor == 0)
                    {
                        _valueStack.RemoveLastDeferred(1);
                        throw LuaIntegerHelper.ModuloByZero();
                    }

                    left.OverwriteInteger(LuaIntegerHelper.Modulo(left.IntegerPayload, divisor));
                    return instructionPtr;
                }

                left.OverwriteFloat(
                    LuaNumber.ModuloDouble(
                        left.Number,
                        right.Number,
                        _script.Options.CompatibilityVersion
                    )
                );
                return instructionPtr;
            }

            return ExecBinaryLiteralModSlow(i.ValueIndex, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralModSlow(int valueIndex, int instructionPtr)
        {
            _valueStack.Push(_code.GetValueAt(valueIndex));
            return ExecModSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralFloorDiv(in Instruction i, int instructionPtr)
        {
            ref LuaValue left = ref _valueStack.PeekReference();
            ref readonly LuaValue right = ref _code.GetValueReferenceAt(i.ValueIndex);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                if (left.IsInteger && right.IsInteger && !_script.Options.IsFloatOnlyArithmetic)
                {
                    long divisor = right.IntegerPayload;
                    if (divisor == 0)
                    {
                        _valueStack.RemoveLastDeferred(1);
                        throw LuaIntegerHelper.FloorDivideByZero();
                    }

                    left.OverwriteInteger(
                        LuaIntegerHelper.FloorDivide(left.IntegerPayload, divisor)
                    );
                    return instructionPtr;
                }

                left.OverwriteFloat(LuaNumber.FloorDivideDouble(left.Number, right.Number));
                return instructionPtr;
            }

            return ExecBinaryLiteralFloorDivSlow(i.ValueIndex, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralFloorDivSlow(int valueIndex, int instructionPtr)
        {
            _valueStack.Push(_code.GetValueAt(valueIndex));
            return ExecFloorDivSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralEq(in Instruction i, int instructionPtr)
        {
            ref readonly LuaValue left = ref _valueStack.PeekReference();
            ref readonly LuaValue right = ref _code.GetValueReferenceAt(i.ValueIndex);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                bool equal;
                if (left.IsInteger && right.IsInteger)
                {
                    equal = !_script.Options.IsFloatOnlyArithmetic
                        ? left.IntegerPayload == right.IntegerPayload
                        : left.Number == right.Number;
                }
                else if (left.IsFloat && right.IsFloat)
                {
                    equal = left.Number == right.Number;
                }
                else if (_script.Options.IsFloatOnlyArithmetic)
                {
                    equal = left.Number == right.Number;
                }
                else
                {
                    equal = LuaNumber.Equal(left.LuaNumber, right.LuaNumber);
                }

                return StoreFusedComparisonResult(equal, instructionPtr, OpCode.ToBool);
            }

            return ExecBinaryLiteralEqSlow(in i, i.ValueIndex, instructionPtr);
        }

        // Plain-dispatch comparison handlers mirror the guarded handlers without repeating the
        // debugger/sandbox/auto-yield guards that RunPlainDispatchLoop already establishes at each
        // dispatch boundary. Only built-in result paths use these; metamethod paths stay guarded.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralEqPlain(in Instruction i, int instructionPtr)
        {
            ref readonly LuaValue left = ref _valueStack.PeekReference();
            ref readonly LuaValue right = ref _code.GetValueReferenceAt(i.ValueIndex);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                bool equal;
                if (left.IsInteger && right.IsInteger)
                {
                    equal = !_script.Options.IsFloatOnlyArithmetic
                        ? left.IntegerPayload == right.IntegerPayload
                        : left.Number == right.Number;
                }
                else if (left.IsFloat && right.IsFloat)
                {
                    equal = left.Number == right.Number;
                }
                else if (_script.Options.IsFloatOnlyArithmetic)
                {
                    equal = left.Number == right.Number;
                }
                else
                {
                    equal = LuaNumber.Equal(left.LuaNumber, right.LuaNumber);
                }

                return StoreFusedComparisonResultPlain(equal, instructionPtr, OpCode.ToBool);
            }

            return ExecBinaryLiteralEqSlow(in i, i.ValueIndex, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralEqSlow(in Instruction i, int valueIndex, int instructionPtr)
        {
            _valueStack.Push(_code.GetValueAt(valueIndex));
            return ExecEq(in i, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralLess(in Instruction i, int instructionPtr)
        {
            ref readonly LuaValue left = ref _valueStack.PeekReference();
            ref readonly LuaValue right = ref _code.GetValueReferenceAt(i.ValueIndex);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                bool less;
                if (left.IsInteger && right.IsInteger)
                {
                    if (!_script.Options.IsFloatOnlyArithmetic)
                    {
                        less = left.IntegerPayload < right.IntegerPayload;
                    }
                    else
                    {
                        less = left.Number < right.Number;
                    }
                }
                else if (left.IsFloat && right.IsFloat)
                {
                    less = left.Number < right.Number;
                }
                else if (_script.Options.IsFloatOnlyArithmetic)
                {
                    less = left.Number < right.Number;
                }
                else
                {
                    less = LuaNumber.LessThan(left.LuaNumber, right.LuaNumber);
                }

                return StoreFusedComparisonResult(less, instructionPtr, OpCode.ToBool);
            }

            return ExecBinaryLiteralLessSlow(in i, i.ValueIndex, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralLessSlow(in Instruction i, int valueIndex, int instructionPtr)
        {
            _valueStack.Push(_code.GetValueAt(valueIndex));
            return ExecLess(in i, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralLessPlain(in Instruction i, int instructionPtr)
        {
            ref readonly LuaValue left = ref _valueStack.PeekReference();
            ref readonly LuaValue right = ref _code.GetValueReferenceAt(i.ValueIndex);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                bool less;
                if (left.IsInteger && right.IsInteger)
                {
                    if (!_script.Options.IsFloatOnlyArithmetic)
                    {
                        less = left.IntegerPayload < right.IntegerPayload;
                    }
                    else
                    {
                        less = left.Number < right.Number;
                    }
                }
                else if (left.IsFloat && right.IsFloat)
                {
                    less = left.Number < right.Number;
                }
                else if (_script.Options.IsFloatOnlyArithmetic)
                {
                    less = left.Number < right.Number;
                }
                else
                {
                    less = LuaNumber.LessThan(left.LuaNumber, right.LuaNumber);
                }

                return StoreFusedComparisonResultPlain(less, instructionPtr, OpCode.ToBool);
            }

            return ExecBinaryLiteralLessSlow(in i, i.ValueIndex, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int StoreFusedComparisonResultPlain(
            bool result,
            int instructionPtr,
            OpCode coercion
        )
        {
            InstructionStore code = _code;
            Instruction[] flat = code.FlatExecutable;
            if (flat != null)
            {
                int count = code.Count;
                if ((uint)instructionPtr < (uint)count)
                {
                    ref Instruction first = ref MemoryMarshal.GetReference(flat.AsSpan());
                    ref Instruction current = ref Unsafe.Add(ref first, instructionPtr);
                    if (current.OpCode == coercion)
                    {
                        int afterCoercion = instructionPtr + 1;
                        if ((uint)afterCoercion < (uint)count)
                        {
                            ref readonly Instruction next = ref Unsafe.Add(ref current, 1);
                            if (next.OpCode == OpCode.Jf)
                            {
                                _valueStack.RemoveLastDeferred(1);
                                return result ? afterCoercion + 1 : next.NumVal;
                            }
                        }

                        LuaValue.CopyBooleanTo(ref _valueStack.PeekReference(), result);
                        return afterCoercion;
                    }
                }
            }
            else if (
                TryStoreFusedComparisonResultPaged(
                    result,
                    instructionPtr,
                    coercion,
                    out int pagedResult
                )
            )
            {
                return pagedResult;
            }

            if (coercion == OpCode.CNot)
            {
                LuaValue.CopyBooleanTo(ref _valueStack.PeekReference(), false);
                {
                    ref LuaValue pushedBoolean = ref _valueStack.AppendReference();
                    LuaValue.CopyBooleanTo(ref pushedBoolean, result);
                }
                return instructionPtr;
            }

            LuaValue.CopyBooleanTo(ref _valueStack.PeekReference(), result);
            return instructionPtr;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralLessEq(in Instruction i, int instructionPtr)
        {
            ref readonly LuaValue left = ref _valueStack.PeekReference();
            ref readonly LuaValue right = ref _code.GetValueReferenceAt(i.ValueIndex);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                bool lessOrEqual;
                if (left.IsInteger && right.IsInteger)
                {
                    if (!_script.Options.IsFloatOnlyArithmetic)
                    {
                        lessOrEqual = left.IntegerPayload <= right.IntegerPayload;
                    }
                    else
                    {
                        lessOrEqual = left.Number <= right.Number;
                    }
                }
                else if (left.IsFloat && right.IsFloat)
                {
                    lessOrEqual = left.Number <= right.Number;
                }
                else if (_script.Options.IsFloatOnlyArithmetic)
                {
                    lessOrEqual = left.Number <= right.Number;
                }
                else
                {
                    lessOrEqual = LuaNumber.LessThanOrEqual(left.LuaNumber, right.LuaNumber);
                }

                return StoreFusedComparisonResult(lessOrEqual, instructionPtr, OpCode.CNot);
            }

            return ExecBinaryLiteralLessEqSlow(in i, i.ValueIndex, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralLessEqPlain(in Instruction i, int instructionPtr)
        {
            ref readonly LuaValue left = ref _valueStack.PeekReference();
            ref readonly LuaValue right = ref _code.GetValueReferenceAt(i.ValueIndex);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                bool lessOrEqual;
                if (left.IsInteger && right.IsInteger)
                {
                    if (!_script.Options.IsFloatOnlyArithmetic)
                    {
                        lessOrEqual = left.IntegerPayload <= right.IntegerPayload;
                    }
                    else
                    {
                        lessOrEqual = left.Number <= right.Number;
                    }
                }
                else if (left.IsFloat && right.IsFloat)
                {
                    lessOrEqual = left.Number <= right.Number;
                }
                else if (_script.Options.IsFloatOnlyArithmetic)
                {
                    lessOrEqual = left.Number <= right.Number;
                }
                else
                {
                    lessOrEqual = LuaNumber.LessThanOrEqual(left.LuaNumber, right.LuaNumber);
                }

                return StoreFusedComparisonResultPlain(lessOrEqual, instructionPtr, OpCode.CNot);
            }

            return ExecBinaryLiteralLessEqSlow(in i, i.ValueIndex, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBinaryLiteralLessEqSlow(
            in Instruction i,
            int valueIndex,
            int instructionPtr
        )
        {
            _valueStack.Push(_code.GetValueAt(valueIndex));
            return ExecLessEq(in i, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int StoreFusedComparisonResult(bool result, int instructionPtr, OpCode coercion)
        {
            if (
                _debug.DebuggerAttached == null
                && !HasActiveSandboxInstructionBudget
                && !(AutoYieldCounter > 0 && _canYield && State != CoroutineState.Main)
            )
            {
                InstructionStore code = _code;
                Instruction[] flat = code.FlatExecutable;
                if (flat != null)
                {
                    int count = code.Count;
                    if (
                        (uint)instructionPtr < (uint)count
                        && flat[instructionPtr].OpCode == coercion
                    )
                    {
                        int afterCoercion = instructionPtr + 1;
                        if ((uint)afterCoercion < (uint)count)
                        {
                            ref readonly Instruction next = ref flat[afterCoercion];
                            if (next.OpCode == OpCode.Jf)
                            {
                                _valueStack.RemoveLastDeferred(1);
                                return result ? afterCoercion + 1 : next.NumVal;
                            }
                        }

                        LuaValue.CopyBooleanTo(ref _valueStack.PeekReference(), result);
                        return afterCoercion;
                    }
                }
                else if (
                    TryStoreFusedComparisonResultPaged(
                        result,
                        instructionPtr,
                        coercion,
                        out int pagedResult
                    )
                )
                {
                    return pagedResult;
                }
            }

            if (coercion == OpCode.CNot)
            {
                LuaValue.CopyBooleanTo(ref _valueStack.PeekReference(), false);
                {
                    ref LuaValue pushedBoolean = ref _valueStack.AppendReference();
                    LuaValue.CopyBooleanTo(ref pushedBoolean, result);
                }
                return instructionPtr;
            }

            LuaValue.CopyBooleanTo(ref _valueStack.PeekReference(), result);
            return instructionPtr;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool TryStoreFusedComparisonResultPaged(
            bool result,
            int instructionPtr,
            OpCode coercion,
            out int nextInstructionPtr
        )
        {
            InstructionStore code = _code;
            int count = code.Count;
            if (
                (uint)instructionPtr < (uint)count
                && code.GetExecutable(instructionPtr).OpCode == coercion
            )
            {
                int afterCoercion = instructionPtr + 1;
                if ((uint)afterCoercion < (uint)count)
                {
                    ref readonly Instruction next = ref code.GetExecutable(afterCoercion);
                    if (next.OpCode == OpCode.Jf)
                    {
                        _valueStack.RemoveLastDeferred(1);
                        nextInstructionPtr = result ? afterCoercion + 1 : next.NumVal;
                        return true;
                    }
                }

                LuaValue.CopyBooleanTo(ref _valueStack.PeekReference(), result);
                nextInstructionPtr = afterCoercion;
                return true;
            }

            nextInstructionPtr = 0;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int ExecAdd(in Instruction i, int instructionPtr)
        {
            ref LuaValue right = ref _valueStack.PeekReference(0);
            ref LuaValue left = ref _valueStack.PeekReference(1);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                if (left.IsInteger && right.IsInteger && !_script.Options.IsFloatOnlyArithmetic)
                {
                    left.OverwriteInteger(unchecked(left.IntegerPayload + right.IntegerPayload));
                }
                else
                {
                    left.OverwriteFloat(left.Number + right.Number);
                }

                _valueStack.RemoveLastDeferred(1);
                return instructionPtr;
            }

            return ExecAddSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecAddSlow(int instructionPtr)
        {
            LuaValue r = _valueStack.Pop().ToScalar();
            LuaValue l = _valueStack.Peek().ToScalar();
            LuaNumber? rn = CastToLuaNumberForArithmetic(r);
            LuaNumber? ln = CastToLuaNumberForArithmetic(l);

            if (ln.HasValue && rn.HasValue)
            {
                _valueStack.ReplaceTop(LuaValue.NewNumber(LuaNumber.Add(ln.Value, rn.Value)));
                return instructionPtr;
            }

            _valueStack.Pop();

            int ip = InternalInvokeBinaryMetaMethod(l, r, Metamethods.Add, instructionPtr);
            if (ip != -1)
            {
                return ip;
            }

            throw ScriptRuntimeException.ArithmeticOnNonNumber(l, r);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecSub(in Instruction i, int instructionPtr)
        {
            ref LuaValue right = ref _valueStack.PeekReference(0);
            ref LuaValue left = ref _valueStack.PeekReference(1);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                if (left.IsInteger && right.IsInteger && !_script.Options.IsFloatOnlyArithmetic)
                {
                    left.OverwriteInteger(unchecked(left.IntegerPayload - right.IntegerPayload));
                }
                else
                {
                    left.OverwriteFloat(left.Number - right.Number);
                }

                _valueStack.RemoveLastDeferred(1);
                return instructionPtr;
            }

            return ExecSubSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecSubSlow(int instructionPtr)
        {
            LuaValue r = _valueStack.Pop().ToScalar();
            LuaValue l = _valueStack.Peek().ToScalar();
            LuaNumber? rn = CastToLuaNumberForArithmetic(r);
            LuaNumber? ln = CastToLuaNumberForArithmetic(l);

            if (ln.HasValue && rn.HasValue)
            {
                _valueStack.ReplaceTop(LuaValue.NewNumber(LuaNumber.Subtract(ln.Value, rn.Value)));
                return instructionPtr;
            }

            _valueStack.Pop();

            int ip = InternalInvokeBinaryMetaMethod(l, r, Metamethods.Sub, instructionPtr);
            if (ip != -1)
            {
                return ip;
            }

            throw ScriptRuntimeException.ArithmeticOnNonNumber(l, r);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int ExecMul(in Instruction i, int instructionPtr)
        {
            ref LuaValue right = ref _valueStack.PeekReference(0);
            ref LuaValue left = ref _valueStack.PeekReference(1);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                if (left.IsInteger && right.IsInteger && !_script.Options.IsFloatOnlyArithmetic)
                {
                    left.OverwriteInteger(unchecked(left.IntegerPayload * right.IntegerPayload));
                }
                else
                {
                    left.OverwriteFloat(left.Number * right.Number);
                }

                _valueStack.RemoveLastDeferred(1);
                return instructionPtr;
            }

            return ExecMulSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecMulSlow(int instructionPtr)
        {
            LuaValue r = _valueStack.Pop().ToScalar();
            LuaValue l = _valueStack.Peek().ToScalar();
            LuaNumber? rn = CastToLuaNumberForArithmetic(r);
            LuaNumber? ln = CastToLuaNumberForArithmetic(l);

            if (ln.HasValue && rn.HasValue)
            {
                _valueStack.ReplaceTop(LuaValue.NewNumber(LuaNumber.Multiply(ln.Value, rn.Value)));
                return instructionPtr;
            }

            _valueStack.Pop();

            int ip = InternalInvokeBinaryMetaMethod(l, r, Metamethods.Mul, instructionPtr);
            if (ip != -1)
            {
                return ip;
            }

            throw ScriptRuntimeException.ArithmeticOnNonNumber(l, r);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecMod(in Instruction i, int instructionPtr)
        {
            ref LuaValue right = ref _valueStack.PeekReference(0);
            ref LuaValue left = ref _valueStack.PeekReference(1);

            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                if (right.IsInteger && left.IsInteger && !_script.Options.IsFloatOnlyArithmetic)
                {
                    long dividend = left.IntegerPayload;
                    long divisor = right.IntegerPayload;
                    if (divisor == 0)
                    {
                        // Integer modulo by zero throws while computing the result, so both operands
                        // must be consumed before the throw.
                        _valueStack.RemoveLastDeferred(2);
                        throw LuaIntegerHelper.ModuloByZero();
                    }

                    left.OverwriteInteger(LuaIntegerHelper.Modulo(dividend, divisor));
                    _valueStack.RemoveLastDeferred(1);
                    return instructionPtr;
                }

                left.OverwriteFloat(
                    LuaNumber.ModuloDouble(
                        left.Number,
                        right.Number,
                        _script.Options.CompatibilityVersion
                    )
                );
                _valueStack.RemoveLastDeferred(1);
                return instructionPtr;
            }

            return ExecModSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecModSlow(int instructionPtr)
        {
            LuaValue r = _valueStack.Pop().ToScalar();
            LuaValue l = _valueStack.Pop().ToScalar();
            LuaNumber? rn = CastToLuaNumberForArithmetic(r);
            LuaNumber? ln = CastToLuaNumberForArithmetic(l);

            if (ln.HasValue && rn.HasValue)
            {
                _valueStack.Push(
                    LuaValue.NewNumber(
                        LuaNumber.Modulo(ln.Value, rn.Value, _script.Options.CompatibilityVersion)
                    )
                );
                return instructionPtr;
            }

            int ip = InternalInvokeBinaryMetaMethod(l, r, Metamethods.Mod, instructionPtr);
            if (ip != -1)
            {
                return ip;
            }

            throw ScriptRuntimeException.ArithmeticOnNonNumber(l, r);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecDiv(in Instruction i, int instructionPtr)
        {
            ref LuaValue right = ref _valueStack.PeekReference(0);
            ref LuaValue left = ref _valueStack.PeekReference(1);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                // Regular division always returns float per Lua spec.
                left.OverwriteFloat(left.Number / right.Number);
                _valueStack.RemoveLastDeferred(1);
                return instructionPtr;
            }

            return ExecDivSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecDivSlow(int instructionPtr)
        {
            LuaValue r = _valueStack.Pop().ToScalar();
            LuaValue l = _valueStack.Peek().ToScalar();
            LuaNumber? rn = CastToLuaNumberForArithmetic(r);
            LuaNumber? ln = CastToLuaNumberForArithmetic(l);

            if (ln.HasValue && rn.HasValue)
            {
                // Regular division always returns float per Lua spec
                _valueStack.ReplaceTop(LuaValue.NewNumber(LuaNumber.Divide(ln.Value, rn.Value)));
                return instructionPtr;
            }

            _valueStack.Pop();

            int ip = InternalInvokeBinaryMetaMethod(l, r, Metamethods.Div, instructionPtr);
            if (ip != -1)
            {
                return ip;
            }

            throw ScriptRuntimeException.ArithmeticOnNonNumber(l, r);
        }

        private int ExecFloorDiv(in Instruction i, int instructionPtr)
        {
            ref LuaValue right = ref _valueStack.PeekReference(0);
            ref LuaValue left = ref _valueStack.PeekReference(1);

            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                if (right.IsInteger && left.IsInteger && !_script.Options.IsFloatOnlyArithmetic)
                {
                    long dividend = left.IntegerPayload;
                    long divisor = right.IntegerPayload;
                    if (divisor == 0)
                    {
                        // Integer floor division by zero throws while computing the result, so both
                        // operands must be consumed before the throw.
                        _valueStack.RemoveLastDeferred(2);
                        throw LuaIntegerHelper.FloorDivideByZero();
                    }

                    left.OverwriteInteger(LuaIntegerHelper.FloorDivide(dividend, divisor));
                    _valueStack.RemoveLastDeferred(1);
                    return instructionPtr;
                }

                left.OverwriteFloat(LuaNumber.FloorDivideDouble(left.Number, right.Number));
                _valueStack.RemoveLastDeferred(1);
                return instructionPtr;
            }

            return ExecFloorDivSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecFloorDivSlow(int instructionPtr)
        {
            LuaValue r = _valueStack.Pop().ToScalar();
            LuaValue l = _valueStack.Pop().ToScalar();
            LuaNumber? rn = CastToLuaNumberForArithmetic(r);
            LuaNumber? ln = CastToLuaNumberForArithmetic(l);

            if (ln.HasValue && rn.HasValue)
            {
                // LuaNumber.FloorDivide handles Lua 5.3+ semantics:
                // - Integer // integer with div-by-zero throws error
                // - Float // float with div-by-zero returns inf/-inf
                _valueStack.Push(LuaValue.NewNumber(LuaNumber.FloorDivide(ln.Value, rn.Value)));
                return instructionPtr;
            }

            int ip = InternalInvokeBinaryMetaMethod(l, r, Metamethods.IDiv, instructionPtr);
            if (ip != -1)
            {
                return ip;
            }

            throw ScriptRuntimeException.ArithmeticOnNonNumber(l, r);
        }

        private int ExecPower(in Instruction i, int instructionPtr)
        {
            ref LuaValue right = ref _valueStack.PeekReference(0);
            ref LuaValue left = ref _valueStack.PeekReference(1);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                // Power always returns float per Lua spec.
                left.OverwriteFloat(Math.Pow(left.Number, right.Number));
                _valueStack.RemoveLastDeferred(1);
                return instructionPtr;
            }

            return ExecPowerSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecPowerSlow(int instructionPtr)
        {
            LuaValue r = _valueStack.Pop().ToScalar();
            LuaValue l = _valueStack.Peek().ToScalar();
            LuaNumber? rn = CastToLuaNumberForArithmetic(r);
            LuaNumber? ln = CastToLuaNumberForArithmetic(l);

            if (ln.HasValue && rn.HasValue)
            {
                // Power always returns float per Lua spec
                _valueStack.ReplaceTop(LuaValue.NewNumber(LuaNumber.Power(ln.Value, rn.Value)));
                return instructionPtr;
            }

            _valueStack.Pop();

            int ip = InternalInvokeBinaryMetaMethod(l, r, Metamethods.Pow, instructionPtr);
            if (ip != -1)
            {
                return ip;
            }

            throw ScriptRuntimeException.ArithmeticOnNonNumber(l, r);
        }

        private enum BitwiseOperation : byte
        {
            And,
            Or,
            Xor,
            ShiftLeft,
            ShiftRight,
        }

        private int ExecBitAnd(in Instruction i, int instructionPtr)
        {
            return ExecBitwiseBinary(
                Metamethods.Band,
                static (x, y) => x & y,
                BitwiseOperation.And,
                instructionPtr
            );
        }

        private int ExecBitOr(in Instruction i, int instructionPtr)
        {
            return ExecBitwiseBinary(
                Metamethods.Bor,
                static (x, y) => x | y,
                BitwiseOperation.Or,
                instructionPtr
            );
        }

        private int ExecBitXor(in Instruction i, int instructionPtr)
        {
            return ExecBitwiseBinary(
                Metamethods.Bxor,
                static (x, y) => x ^ y,
                BitwiseOperation.Xor,
                instructionPtr
            );
        }

        private int ExecShiftLeft(in Instruction i, int instructionPtr)
        {
            return ExecBitwiseBinary(
                Metamethods.Shl,
                static (x, y) => LuaIntegerHelper.ShiftLeft(x, y),
                BitwiseOperation.ShiftLeft,
                instructionPtr
            );
        }

        private int ExecShiftRight(in Instruction i, int instructionPtr)
        {
            return ExecBitwiseBinary(
                Metamethods.Shr,
                static (x, y) => LuaIntegerHelper.ShiftRight(x, y),
                BitwiseOperation.ShiftRight,
                instructionPtr
            );
        }

        private int ExecBitNot(in Instruction i, int instructionPtr)
        {
            ref LuaValue value = ref _valueStack.PeekReference();
            if (TryGetBitwiseInteger(in value, out long operand))
            {
                _valueStack.ReplaceTop(LuaValue.NewInteger(~operand));
                return instructionPtr;
            }

            return ExecBitNotSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBitNotSlow(int instructionPtr)
        {
            LuaValue value = _valueStack.Pop().ToScalar();
            LuaNumber? number = GetBitwiseNumber(in value);
            if (number.HasValue && LuaIntegerHelper.TryGetInteger(number.Value, out long operand))
            {
                _valueStack.Push(LuaValue.NewInteger(~operand));
                return instructionPtr;
            }

            int ip = InternalInvokeUnaryMetaMethod(value, value, Metamethods.Bnot, instructionPtr);
            if (ip != -1)
            {
                return ip;
            }

            throw CreateBitwiseError(value, number.HasValue);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int ExecBitwiseBinary(
            string metamethodName,
            Func<long, long, long> operation,
            BitwiseOperation kind,
            int instructionPtr
        )
        {
            ref LuaValue right = ref _valueStack.PeekReference(0);
            ref LuaValue left = ref _valueStack.PeekReference(1);
            if (
                TryGetBitwiseInteger(in left, out long leftOperand)
                && TryGetBitwiseInteger(in right, out long rightOperand)
            )
            {
                long result;
                switch (kind)
                {
                    case BitwiseOperation.And:
                        result = leftOperand & rightOperand;
                        break;
                    case BitwiseOperation.Or:
                        result = leftOperand | rightOperand;
                        break;
                    case BitwiseOperation.Xor:
                        result = leftOperand ^ rightOperand;
                        break;
                    case BitwiseOperation.ShiftLeft:
                        result = LuaIntegerHelper.ShiftLeft(leftOperand, rightOperand);
                        break;
                    default:
                        result = LuaIntegerHelper.ShiftRight(leftOperand, rightOperand);
                        break;
                }

                left = LuaValue.NewInteger(result);
                _valueStack.RemoveLastDeferred(1);
                return instructionPtr;
            }

            return ExecBitwiseBinarySlow(metamethodName, operation, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecBitwiseBinarySlow(
            string metamethodName,
            Func<long, long, long> operation,
            int instructionPtr
        )
        {
            LuaValue right = _valueStack.Pop().ToScalar();
            LuaValue left = _valueStack.Pop().ToScalar();
            LuaNumber? leftNumber = GetBitwiseNumber(in left);
            LuaNumber? rightNumber = GetBitwiseNumber(in right);
            if (
                leftNumber.HasValue
                && rightNumber.HasValue
                && LuaIntegerHelper.TryGetInteger(leftNumber.Value, out long leftOperand)
                && LuaIntegerHelper.TryGetInteger(rightNumber.Value, out long rightOperand)
            )
            {
                _valueStack.Push(LuaValue.NewInteger(operation(leftOperand, rightOperand)));
                return instructionPtr;
            }

            left = left.IsVoid() ? LuaValue.Nil : left;
            right = right.IsVoid() ? LuaValue.Nil : right;
            int ip = InternalInvokeBinaryMetaMethod(left, right, metamethodName, instructionPtr);
            if (ip != -1)
            {
                return ip;
            }

            throw CreateBitwiseError(
                leftNumber.HasValue ? right : left,
                leftNumber.HasValue && rightNumber.HasValue
            );
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool TryGetBitwiseInteger(in LuaValue value, out long operand)
        {
            if (value.Type == DataType.Number)
            {
                return LuaIntegerHelper.TryGetInteger(value.LuaNumber, out operand);
            }

            // Only Lua 5.3 coerces strings in the bitwise opcodes.
            if (
                value.Type == DataType.String
                && _script.CompatibilityVersion == LuaCompatibilityVersion.Lua53
            )
            {
                LuaNumber? parsed = ParseBitwiseNumeral(value.String);
                if (parsed.HasValue)
                {
                    return LuaIntegerHelper.TryGetInteger(parsed.Value, out operand);
                }
            }

            operand = 0;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private LuaNumber? GetBitwiseNumber(in LuaValue value)
        {
            if (value.Type == DataType.Number)
            {
                return value.LuaNumber;
            }

            // Only Lua 5.3 coerces strings in the bitwise opcodes.
            return
                value.Type == DataType.String
                && _script.CompatibilityVersion == LuaCompatibilityVersion.Lua53
                ? ParseBitwiseNumeral(value.String)
                : null;
        }

        private static LuaNumber? ParseBitwiseNumeral(string numeral)
        {
            // Lua's C-locale numeral parser does not trim Unicode whitespace.
            foreach (char character in numeral.AsSpan())
            {
                if (character > 0x7F)
                {
                    return null;
                }
            }

            return LuaNumber.TryParse(numeral, LuaCompatibilityVersion.Lua53, out LuaNumber number)
                ? number
                : null;
        }

        private static ScriptRuntimeException CreateBitwiseError(
            LuaValue value,
            bool allOperandsNumeric
        )
        {
            return allOperandsNumeric
                ? new ScriptRuntimeException("number has no integer representation")
                : ScriptRuntimeException.BitwiseOnInvalidType(
                    GetDiagnosticTypeName(value, useMetatableNames: true)
                );
        }

        private int ExecNeg(in Instruction i, int instructionPtr)
        {
            ref LuaValue operand = ref _valueStack.PeekReference(0);
            if (operand.Type == DataType.Number)
            {
                LuaNumber result = NegateNumberForVersion(operand.LuaNumber);

                operand.OverwriteNumber(result);
                return instructionPtr;
            }

            return ExecNegSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecNegSlow(int instructionPtr)
        {
            LuaValue r = _valueStack.Pop().ToScalar();
            LuaNumber? rn = CastToLuaNumberForArithmetic(r);

            if (rn.HasValue)
            {
                LuaNumber result = NegateNumberForVersion(rn.Value);

                _valueStack.Push(LuaValue.NewNumber(result));
                return instructionPtr;
            }

            int ip = InternalInvokeUnaryMetaMethod(r, r, Metamethods.Unm, instructionPtr);
            if (ip != -1)
            {
                return ip;
            }

            throw ScriptRuntimeException.ArithmeticOnNonNumber(r);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private LuaNumber NegateNumberForVersion(LuaNumber value)
        {
            return LuaNumber.Negate(
                value.ForArithmeticProfile(_script.Options.CompatibilityVersion)
            );
        }

        private int ExecEq(in Instruction i, int instructionPtr)
        {
            ref LuaValue right = ref _valueStack.PeekReference(0);
            ref LuaValue left = ref _valueStack.PeekReference(1);
            DataType leftType = left.Type;
            DataType rightType = right.Type;
            if (
                leftType is DataType.Tuple or DataType.Void
                || rightType is DataType.Tuple or DataType.Void
            )
            {
                return ExecEqSlow(instructionPtr);
            }

            if (leftType == DataType.Number && rightType == DataType.Number)
            {
                bool equal;
                if (left.IsInteger && right.IsInteger)
                {
                    equal = !_script.Options.IsFloatOnlyArithmetic
                        ? left.IntegerPayload == right.IntegerPayload
                        : left.Number == right.Number;
                }
                else if (left.IsFloat && right.IsFloat)
                {
                    equal = left.Number == right.Number;
                }
                else if (_script.Options.IsFloatOnlyArithmetic)
                {
                    equal = left.Number == right.Number;
                }
                else
                {
                    equal = LuaNumber.Equal(left.LuaNumber, right.LuaNumber);
                }

                return StoreComparisonResult(equal, instructionPtr, OpCode.ToBool);
            }

            // Raw identity is conclusive before __eq. Compare the referenced Lua payload, never
            // the LuaValue wrapper: LuaValue is an inline value and has no wrapper identity.
            if (right.HasSameReferenceIdentity(left))
            {
                return StoreComparisonResult(true, instructionPtr, OpCode.ToBool);
            }

            if (leftType == rightType)
            {
                if (leftType == DataType.String)
                {
                    return StoreComparisonResult(
                        left.String == right.String,
                        instructionPtr,
                        OpCode.ToBool
                    );
                }

                if (leftType == DataType.Boolean)
                {
                    return StoreComparisonResult(
                        left.Boolean == right.Boolean,
                        instructionPtr,
                        OpCode.ToBool
                    );
                }

                if (leftType == DataType.Nil)
                {
                    return StoreComparisonResult(true, instructionPtr, OpCode.ToBool);
                }
            }

            if (
                leftType != rightType
                && leftType != DataType.UserData
                && rightType != DataType.UserData
            )
            {
                return StoreComparisonResult(
                    (leftType == DataType.Nil && rightType == DataType.Void)
                        || (leftType == DataType.Void && rightType == DataType.Nil),
                    instructionPtr,
                    OpCode.ToBool
                );
            }

            return ExecEqSlow(instructionPtr);
        }

        private int ExecEqPlain(in Instruction i, int instructionPtr)
        {
            ref LuaValue right = ref _valueStack.PeekReference(0);
            ref LuaValue left = ref _valueStack.PeekReference(1);
            DataType leftType = left.Type;
            DataType rightType = right.Type;
            if (
                leftType is DataType.Tuple or DataType.Void
                || rightType is DataType.Tuple or DataType.Void
            )
            {
                return ExecEqSlow(instructionPtr);
            }

            if (leftType == DataType.Number && rightType == DataType.Number)
            {
                bool equal;
                if (left.IsInteger && right.IsInteger)
                {
                    equal = !_script.Options.IsFloatOnlyArithmetic
                        ? left.IntegerPayload == right.IntegerPayload
                        : left.Number == right.Number;
                }
                else if (left.IsFloat && right.IsFloat)
                {
                    equal = left.Number == right.Number;
                }
                else if (_script.Options.IsFloatOnlyArithmetic)
                {
                    equal = left.Number == right.Number;
                }
                else
                {
                    equal = LuaNumber.Equal(left.LuaNumber, right.LuaNumber);
                }

                return StoreComparisonResultPlain(equal, instructionPtr, OpCode.ToBool);
            }

            // Raw identity is conclusive before __eq. Compare the referenced Lua payload, never
            // the LuaValue wrapper: LuaValue is an inline value and has no wrapper identity.
            if (right.HasSameReferenceIdentity(left))
            {
                return StoreComparisonResultPlain(true, instructionPtr, OpCode.ToBool);
            }

            if (leftType == rightType)
            {
                if (leftType == DataType.String)
                {
                    return StoreComparisonResultPlain(
                        left.String == right.String,
                        instructionPtr,
                        OpCode.ToBool
                    );
                }

                if (leftType == DataType.Boolean)
                {
                    return StoreComparisonResultPlain(
                        left.Boolean == right.Boolean,
                        instructionPtr,
                        OpCode.ToBool
                    );
                }

                if (leftType == DataType.Nil)
                {
                    return StoreComparisonResultPlain(true, instructionPtr, OpCode.ToBool);
                }
            }

            if (
                leftType != rightType
                && leftType != DataType.UserData
                && rightType != DataType.UserData
            )
            {
                return StoreComparisonResultPlain(
                    (leftType == DataType.Nil && rightType == DataType.Void)
                        || (leftType == DataType.Void && rightType == DataType.Nil),
                    instructionPtr,
                    OpCode.ToBool
                );
            }

            return ExecEqSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecEqSlow(int instructionPtr)
        {
            LuaValue r = _valueStack.Pop().ToScalar();
            LuaValue l = _valueStack.Pop().ToScalar();
            if (r.HasSameReferenceIdentity(l))
            {
                return PushComparisonResult(true, instructionPtr, OpCode.ToBool);
            }

            if (l.Type == DataType.UserData || r.Type == DataType.UserData)
            {
                if (IsLuaObjectValue(l) || IsLuaObjectValue(r))
                {
                    // Generated bindings follow Lua: __eq runs only for two userdata that are not
                    // raw-equal, and Lua 5.1 and 5.2 also require a shared handler, for which the
                    // descriptor stands in as the metatable.
                    if (l.Type == r.Type)
                    {
                        if (r.Equals(l, _script.CompatibilityVersion))
                        {
                            return PushComparisonResult(true, instructionPtr, OpCode.ToBool);
                        }

                        if (
                            _script.CompatibilityVersion
                                is not (
                                    LuaCompatibilityVersion.Lua51
                                    or LuaCompatibilityVersion.Lua52
                                )
                            || ReferenceEquals(l.UserData.Descriptor, r.UserData.Descriptor)
                        )
                        {
                            int ip = InternalInvokeBinaryMetaMethod(
                                l,
                                r,
                                Metamethods.Eq,
                                instructionPtr
                            );
                            if (ip != -1)
                            {
                                return ip;
                            }
                        }
                    }
                }
                else
                {
                    // Userdata descriptors also compare CLR operands of other Lua types.
                    int ip = InternalInvokeBinaryMetaMethod(l, r, Metamethods.Eq, instructionPtr);
                    if (ip != -1)
                    {
                        return ip;
                    }
                }
            }

            // then if types are different, ret false
            if (r.Type != l.Type)
            {
                return PushComparisonResult(
                    (l.Type == DataType.Nil && r.Type == DataType.Void)
                        || (l.Type == DataType.Void && r.Type == DataType.Nil),
                    instructionPtr,
                    OpCode.ToBool
                );
            }

            // then attempt metatables for tables
            if (
                (l.Type == DataType.Table)
                && (GetMetatable(l) != null)
                && (GetMetatable(l) == GetMetatable(r))
            )
            {
                int ip = InternalInvokeBinaryMetaMethod(l, r, Metamethods.Eq, instructionPtr);
                if (ip != -1)
                {
                    return ip;
                }
            }

            // else perform standard comparison
            return PushComparisonResult(
                r.Equals(l, _script.CompatibilityVersion),
                instructionPtr,
                OpCode.ToBool
            );
        }

        private int ExecLess(in Instruction i, int instructionPtr)
        {
            ref LuaValue right = ref _valueStack.PeekReference(0);
            ref LuaValue left = ref _valueStack.PeekReference(1);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                bool less;
                if (left.IsInteger && right.IsInteger)
                {
                    if (!_script.Options.IsFloatOnlyArithmetic)
                    {
                        less = left.IntegerPayload < right.IntegerPayload;
                    }
                    else
                    {
                        less = left.Number < right.Number;
                    }
                }
                else if (left.IsFloat && right.IsFloat)
                {
                    less = left.Number < right.Number;
                }
                else if (_script.Options.IsFloatOnlyArithmetic)
                {
                    less = left.Number < right.Number;
                }
                else
                {
                    less = LuaNumber.LessThan(left.LuaNumber, right.LuaNumber);
                }

                return StoreComparisonResult(less, instructionPtr, OpCode.ToBool);
            }

            if (left.Type == DataType.String && right.Type == DataType.String)
            {
                return StoreComparisonResult(
                    LuaStringOrdering.Compare(left.String, right.String) < 0,
                    instructionPtr,
                    OpCode.ToBool
                );
            }

            return ExecLessSlow(instructionPtr);
        }

        private int ExecLessPlain(in Instruction i, int instructionPtr)
        {
            ref LuaValue right = ref _valueStack.PeekReference(0);
            ref LuaValue left = ref _valueStack.PeekReference(1);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                bool less;
                if (left.IsInteger && right.IsInteger)
                {
                    if (!_script.Options.IsFloatOnlyArithmetic)
                    {
                        less = left.IntegerPayload < right.IntegerPayload;
                    }
                    else
                    {
                        less = left.Number < right.Number;
                    }
                }
                else if (left.IsFloat && right.IsFloat)
                {
                    less = left.Number < right.Number;
                }
                else if (_script.Options.IsFloatOnlyArithmetic)
                {
                    less = left.Number < right.Number;
                }
                else
                {
                    less = LuaNumber.LessThan(left.LuaNumber, right.LuaNumber);
                }

                return StoreComparisonResultPlain(less, instructionPtr, OpCode.ToBool);
            }

            if (left.Type == DataType.String && right.Type == DataType.String)
            {
                return StoreComparisonResultPlain(
                    LuaStringOrdering.Compare(left.String, right.String) < 0,
                    instructionPtr,
                    OpCode.ToBool
                );
            }

            return ExecLessSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecLessSlow(int instructionPtr)
        {
            LuaValue right = _valueStack.Pop().ToScalar();
            LuaValue left = _valueStack.Pop().ToScalar();
            if (
                TryCompareBuiltInLessThan(
                    in left,
                    in right,
                    _script.Options.IsFloatOnlyArithmetic,
                    out bool less
                )
            )
            {
                return PushComparisonResult(less, instructionPtr, OpCode.ToBool);
            }

            return ExecOrderingMetamethod(left, right, instructionPtr, inclusive: false);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static bool TryCompareBuiltInLessThan(
            in LuaValue left,
            in LuaValue right,
            bool floatOnlyProfile,
            out bool less
        )
        {
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                if (!floatOnlyProfile && left.IsInteger && right.IsInteger)
                {
                    less = left.IntegerPayload < right.IntegerPayload;
                    return true;
                }

                less = floatOnlyProfile
                    ? left.Number < right.Number
                    : LuaNumber.LessThan(left.LuaNumber, right.LuaNumber);
                return true;
            }

            if (left.Type == DataType.String && right.Type == DataType.String)
            {
                less = LuaStringOrdering.Compare(left.String, right.String) < 0;
                return true;
            }

            less = false;
            return false;
        }

        private int ExecLessEq(in Instruction i, int instructionPtr)
        {
            ref LuaValue right = ref _valueStack.PeekReference(0);
            ref LuaValue left = ref _valueStack.PeekReference(1);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                bool lessOrEqual;
                if (left.IsInteger && right.IsInteger)
                {
                    if (!_script.Options.IsFloatOnlyArithmetic)
                    {
                        lessOrEqual = left.IntegerPayload <= right.IntegerPayload;
                    }
                    else
                    {
                        lessOrEqual = left.Number <= right.Number;
                    }
                }
                else if (left.IsFloat && right.IsFloat)
                {
                    lessOrEqual = left.Number <= right.Number;
                }
                else if (_script.Options.IsFloatOnlyArithmetic)
                {
                    lessOrEqual = left.Number <= right.Number;
                }
                else
                {
                    lessOrEqual = LuaNumber.LessThanOrEqual(left.LuaNumber, right.LuaNumber);
                }

                return StoreComparisonResult(lessOrEqual, instructionPtr, OpCode.CNot);
            }

            if (left.Type == DataType.String && right.Type == DataType.String)
            {
                return StoreComparisonResult(
                    LuaStringOrdering.Compare(left.String, right.String) <= 0,
                    instructionPtr,
                    OpCode.CNot
                );
            }

            return ExecLessEqSlow(instructionPtr);
        }

        private int ExecLessEqPlain(in Instruction i, int instructionPtr)
        {
            ref LuaValue right = ref _valueStack.PeekReference(0);
            ref LuaValue left = ref _valueStack.PeekReference(1);
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                bool lessOrEqual;
                if (left.IsInteger && right.IsInteger)
                {
                    if (!_script.Options.IsFloatOnlyArithmetic)
                    {
                        lessOrEqual = left.IntegerPayload <= right.IntegerPayload;
                    }
                    else
                    {
                        lessOrEqual = left.Number <= right.Number;
                    }
                }
                else if (left.IsFloat && right.IsFloat)
                {
                    lessOrEqual = left.Number <= right.Number;
                }
                else if (_script.Options.IsFloatOnlyArithmetic)
                {
                    lessOrEqual = left.Number <= right.Number;
                }
                else
                {
                    lessOrEqual = LuaNumber.LessThanOrEqual(left.LuaNumber, right.LuaNumber);
                }

                return StoreComparisonResultPlain(lessOrEqual, instructionPtr, OpCode.CNot);
            }

            if (left.Type == DataType.String && right.Type == DataType.String)
            {
                return StoreComparisonResultPlain(
                    LuaStringOrdering.Compare(left.String, right.String) <= 0,
                    instructionPtr,
                    OpCode.CNot
                );
            }

            return ExecLessEqSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecLessEqSlow(int instructionPtr)
        {
            LuaValue right = _valueStack.Pop().ToScalar();
            LuaValue left = _valueStack.Pop().ToScalar();
            if (
                TryCompareBuiltInLessThanOrEqual(
                    in left,
                    in right,
                    _script.Options.IsFloatOnlyArithmetic,
                    out bool lessOrEqual
                )
            )
            {
                return PushComparisonResult(lessOrEqual, instructionPtr, OpCode.CNot);
            }

            return ExecOrderingMetamethod(left, right, instructionPtr, inclusive: true);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool TryCompareBuiltInLessThanOrEqual(
            in LuaValue left,
            in LuaValue right,
            bool floatOnlyProfile,
            out bool lessOrEqual
        )
        {
            if (left.Type == DataType.Number && right.Type == DataType.Number)
            {
                if (!floatOnlyProfile && left.IsInteger && right.IsInteger)
                {
                    lessOrEqual = left.IntegerPayload <= right.IntegerPayload;
                }
                else
                {
                    lessOrEqual = floatOnlyProfile
                        ? left.Number <= right.Number
                        : LuaNumber.LessThanOrEqual(left.LuaNumber, right.LuaNumber);
                }

                return true;
            }

            if (left.Type == DataType.String && right.Type == DataType.String)
            {
                lessOrEqual = LuaStringOrdering.Compare(left.String, right.String) <= 0;
                return true;
            }

            lessOrEqual = false;
            return false;
        }

        /// <summary>
        /// Applies a built-in comparison result to the two operands still at the top of the
        /// stack, optionally folding the compiler-emitted coercion instruction.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int StoreComparisonResult(bool result, int instructionPtr, OpCode coercion)
        {
            if (
                _debug.DebuggerAttached == null
                && !HasActiveSandboxInstructionBudget
                && !(AutoYieldCounter > 0 && _canYield && State != CoroutineState.Main)
                && HasComparisonCoercion(instructionPtr, coercion)
            )
            {
                LuaValue.CopyBooleanTo(ref _valueStack.PeekReference(1), result);
                _valueStack.RemoveLastDeferred(1);
                return instructionPtr + 1;
            }

            if (coercion == OpCode.CNot)
            {
                // CNot pops the false marker and leaves the built-in result unnegated.
                LuaValue.CopyBooleanTo(ref _valueStack.PeekReference(1), false);
                LuaValue.CopyBooleanTo(ref _valueStack.PeekReference(0), result);
                return instructionPtr;
            }

            LuaValue.CopyBooleanTo(ref _valueStack.PeekReference(1), result);
            _valueStack.RemoveLastDeferred(1);
            return instructionPtr;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int StoreComparisonResultPlain(bool result, int instructionPtr, OpCode coercion)
        {
            if (HasComparisonCoercion(instructionPtr, coercion))
            {
                LuaValue.CopyBooleanTo(ref _valueStack.PeekReference(1), result);
                _valueStack.RemoveLastDeferred(1);
                return instructionPtr + 1;
            }

            if (coercion == OpCode.CNot)
            {
                // CNot pops the false marker and leaves the built-in result unnegated.
                LuaValue.CopyBooleanTo(ref _valueStack.PeekReference(1), false);
                LuaValue.CopyBooleanTo(ref _valueStack.PeekReference(0), result);
                return instructionPtr;
            }

            LuaValue.CopyBooleanTo(ref _valueStack.PeekReference(1), result);
            _valueStack.RemoveLastDeferred(1);
            return instructionPtr;
        }

        /// <summary>
        /// Pushes the result of a comparison decided without a metamethod.
        /// </summary>
        /// <remarks>
        /// <see cref="ByteCode.EmitOperator"/> follows <c>==</c> and <c>&lt;</c> with
        /// <see cref="OpCode.ToBool"/> and <c>&lt;=</c> with <see cref="OpCode.CNot"/>. Only a
        /// metamethod result needs that coercion (truthiness, or the negated reversed
        /// <c>__lt</c> fallback), so a built-in result applies it here and resumes after the
        /// coercion instead of dispatching it. A debugger keeps the coercion as its own
        /// instruction so bytecode stepping still visits it.
        /// </remarks>
        /// <param name="result">The comparison result.</param>
        /// <param name="instructionPtr">The address after the comparison instruction.</param>
        /// <param name="coercion">The coercion opcode the compiler emitted after the comparison.</param>
        /// <returns>The address execution continues at.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int PushComparisonResult(bool result, int instructionPtr, OpCode coercion)
        {
            if (
                _debug.DebuggerAttached == null
                && !HasActiveSandboxInstructionBudget
                && !(AutoYieldCounter > 0 && _canYield && State != CoroutineState.Main)
                && HasComparisonCoercion(instructionPtr, coercion)
            )
            {
                {
                    ref LuaValue pushedBoolean = ref _valueStack.AppendReference();
                    LuaValue.CopyBooleanTo(ref pushedBoolean, result);
                }
                return instructionPtr + 1;
            }

            if (coercion == OpCode.CNot)
            {
                // CNot pops this marker and leaves the built-in result unnegated.
                {
                    ref LuaValue pushedFalse = ref _valueStack.AppendReference();
                    LuaValue.CopyBooleanTo(ref pushedFalse, false);
                }
            }

            {
                ref LuaValue pushedBoolean = ref _valueStack.AppendReference();
                LuaValue.CopyBooleanTo(ref pushedBoolean, result);
            }
            return instructionPtr;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private bool HasComparisonCoercion(int instructionPtr, OpCode coercion)
        {
            InstructionStore code = _code;
            Instruction[] flat = code.FlatExecutable;
            if (flat != null)
            {
                return (uint)instructionPtr < (uint)code.Count
                    && flat[instructionPtr].OpCode == coercion;
            }

            return HasComparisonCoercionPaged(instructionPtr, coercion);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private bool HasComparisonCoercionPaged(int instructionPtr, OpCode coercion)
        {
            InstructionStore code = _code;
            return (uint)instructionPtr < (uint)code.Count
                && code.GetExecutable(instructionPtr).OpCode == coercion;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecOrderingMetamethod(
            LuaValue left,
            LuaValue right,
            int instructionPtr,
            bool inclusive
        )
        {
            // A no-result expression contributes one nil operand to an ordering hook.
            left = left.IsVoid() ? LuaValue.Nil : left;
            right = right.IsVoid() ? LuaValue.Nil : right;
            string eventName = inclusive ? Metamethods.Le : Metamethods.Lt;
            if (TryGetOrderingMetamethod(left, right, eventName, out LuaValue metamethod))
            {
                if (inclusive)
                {
                    {
                        ref LuaValue pushedFalse = ref _valueStack.AppendReference();
                        LuaValue.CopyBooleanTo(ref pushedFalse, false);
                    }
                }
            }
            else if (
                inclusive
                && _script.CompatibilityVersion != LuaCompatibilityVersion.Lua55
                && TryGetOrderingMetamethod(right, left, Metamethods.Lt, out metamethod)
            )
            {
                // Lua 5.1–5.4 try __lt with reversed arguments and negate the result.
                _valueStack.Push(LuaValue.True);
                (left, right) = (right, left);
            }
            else
            {
                throw CreateOrderingError(left, right);
            }

            return ScheduleBinaryMetamethod(left, right, metamethod, instructionPtr);
        }

        private int ExecLen(in Instruction i, int instructionPtr)
        {
            ref LuaValue operand = ref _valueStack.PeekReference();
            DataType type = operand.Type;
            if (type == DataType.String)
            {
                _valueStack.ReplaceTop(LuaValue.FromNumber(operand.String.Length));
                return instructionPtr;
            }

            if (
                type == DataType.Table
                && (
                    _script.Options.CompatibilityVersion == LuaCompatibilityVersion.Lua51
                    || operand.TableUnchecked.MetaTable == null
                )
            )
            {
                _valueStack.ReplaceTop(LuaValue.FromNumber(operand.TableUnchecked.Length));
                return instructionPtr;
            }

            return ExecLenSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecLenSlow(int instructionPtr)
        {
            LuaValue operand = _valueStack.Pop().ToScalar();
            if (operand.Type == DataType.String)
            {
                _valueStack.Push(LuaValue.FromNumber(operand.String.Length));
                return instructionPtr;
            }

            bool isTable = operand.Type == DataType.Table;
            bool isLua51 = _script.Options.CompatibilityVersion == LuaCompatibilityVersion.Lua51;

            // Lua 5.1 always uses the raw table length and passes nil to other length hooks.
            if (!isLua51 || !isTable)
            {
                int ip = InternalInvokeUnaryMetaMethod(
                    operand,
                    isLua51 ? LuaValue.Nil : operand,
                    Metamethods.Len,
                    instructionPtr
                );
                if (ip != -1)
                {
                    return ip;
                }
            }

            if (!isTable)
            {
                throw ScriptRuntimeException.LenOnInvalidType(operand);
            }

            _valueStack.Push(LuaValue.FromNumber(operand.TableUnchecked.Length));
            return instructionPtr;
        }

        /// <summary>
        /// Upper bound on the adjacent <see cref="OpCode.Concat"/> instructions folded into one
        /// string build. The initial pair plus these extra steps covers at most 34 operands. A
        /// longer right-associative chain is built in blocks, which still avoids the per-pair
        /// intermediate strings without letting one instruction scan an unbounded instruction run
        /// while validating a mixed chain.
        /// </summary>
        private const int MaxFusedConcatSteps = 32;

        private static bool IsConcatScalar(DataType type)
        {
            return type == DataType.String || type == DataType.Number;
        }

        private int ExecConcat(in Instruction i, int instructionPtr)
        {
            // A right-associative concatenation chain compiles to adjacent Concat instructions
            // over contiguous stack operands: `a .. b .. c` leaves [a, b, c, Concat, Concat].
            // When every operand of the run is a string or number, reference Lua concatenates
            // the whole chain in one buffer without intermediate strings; fold those pairs here
            // so the VM does the same. A pair that can reach __concat keeps the pairwise path;
            // scalar sub-runs of the same chain can still fuse. A debugger keeps every Concat as
            // its own instruction so bytecode stepping still visits them, matching the
            // comparison-coercion elision in PushComparisonResult. Instruction budgets and
            // AutoYieldCounter read the loop's per-instruction counter, so they also keep the
            // pairwise instructions to preserve their exact accounting.
            if (
                _debug.DebuggerAttached == null
                && !HasActiveSandboxInstructionBudget
                && !(AutoYieldCounter > 0 && _canYield && State != CoroutineState.Main)
                && IsConcatScalar(_valueStack.PeekReference(0).Type)
                && IsConcatScalar(_valueStack.PeekReference(1).Type)
            )
            {
                int stackCount = _valueStack.Count;
                int extraSteps = 0;
                InstructionStore code = _code;
                while (
                    extraSteps < MaxFusedConcatSteps
                    && instructionPtr + extraSteps < code.Count
                    && extraSteps + 2 < stackCount
                    && code.GetExecutable(instructionPtr + extraSteps).OpCode == OpCode.Concat
                    && IsConcatScalar(_valueStack.PeekReference(extraSteps + 2).Type)
                )
                {
                    extraSteps++;
                }

                return ConcatScalarRun(extraSteps, instructionPtr);
            }

            ref LuaValue right = ref _valueStack.PeekReference(0);
            ref LuaValue left = ref _valueStack.PeekReference(1);
            if (IsConcatScalar(left.Type) && IsConcatScalar(right.Type))
            {
                // Use version-aware CastToString for correct number formatting
                // Lua 5.1/5.2: integer-like floats format as "42"
                // Lua 5.3+: integer-like floats format as "42.0"
                LuaCompatibilityVersion version = _script.Options.CompatibilityVersion;
                string rs =
                    right.Type == DataType.String ? right.String : right.CastToString(version);
                string ls = left.Type == DataType.String ? left.String : left.CastToString(version);
                _valueStack.Set(1, LuaValue.NewConcatenatedString(ls, rs));
                _valueStack.RemoveLastDeferred(1);
                return instructionPtr;
            }

            return ExecConcatSlow(instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecConcatSlow(int instructionPtr)
        {
            LuaValue right = _valueStack.Pop().ToScalar();
            LuaValue left = _valueStack.Pop().ToScalar();

            LuaCompatibilityVersion version = _script.Options.CompatibilityVersion;
            string rs = right.CastToString(version);
            string ls = left.CastToString(version);

            if (rs != null && ls != null)
            {
                _valueStack.Push(LuaValue.NewConcatenatedString(ls, rs));
                return instructionPtr;
            }

            int ip = InternalInvokeBinaryMetaMethod(
                left,
                right,
                Metamethods.Concat,
                instructionPtr
            );
            if (ip != -1)
            {
                return ip;
            }

            throw ScriptRuntimeException.ConcatOnNonString(left, right);
        }

        /// <summary>
        /// Builds all operands of a validated string/number concatenation run in one string and
        /// skips the folded pair instructions.
        /// </summary>
        private int ConcatScalarRun(int extraSteps, int instructionPtr)
        {
            int operandCount = extraSteps + 2;
            LuaCompatibilityVersion version = _script.Options.CompatibilityVersion;

            LuaValue result;
            if (operandCount == 2)
            {
                result = LuaValue.NewConcatenatedString(
                    ConcatOperandString(1, version),
                    ConcatOperandString(0, version)
                );
            }
            else if (operandCount == 3)
            {
                result = LuaValue.NewString(
                    string.Concat(
                        ConcatOperandString(2, version),
                        ConcatOperandString(1, version),
                        ConcatOperandString(0, version)
                    )
                );
            }
            else if (operandCount == 4)
            {
                result = LuaValue.NewString(
                    string.Concat(
                        ConcatOperandString(3, version),
                        ConcatOperandString(2, version),
                        ConcatOperandString(1, version),
                        ConcatOperandString(0, version)
                    )
                );
            }
            else
            {
                using Utf16ValueStringBuilder builder = ZStringBuilder.Create();
                for (int offset = operandCount - 1; offset >= 0; offset--)
                {
                    builder.Append(ConcatOperandString(offset, version));
                }

                result = LuaValue.NewString(builder.ToString());
            }

            _valueStack.RemoveLastDeferred(operandCount);
            _valueStack.Push(result);
            return instructionPtr + extraSteps;
        }

        private string ConcatOperandString(int offset, LuaCompatibilityVersion version)
        {
            ref readonly LuaValue value = ref _valueStack.PeekReference(offset);
            return value.Type == DataType.String ? value.String : value.CastToString(version);
        }

        /// <summary>
        /// Loads a captured upvalue directly into the value stack slot. The copy writes through a
        /// reference without materializing a temporary LuaValue in the dispatch loop frame.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void ExecLoadUpvalue(in Instruction i, CallStackItem frame)
        {
            frame
                .ClosureScope.GetSlot(i.Symbol.IndexValue)
                .CopyValueTo(ref _valueStack.AppendReference());
        }

        /// <summary>
        /// Creates a constructor table without materializing the struct return in the dispatch
        /// loop frame, where a PGO-inlined temporary could retain the new table across later
        /// host callbacks.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ExecNewTable(in Instruction i)
        {
            _valueStack.Push(i.NumVal == 0 ? LuaValue.NewTable(_script) : LuaValue.NewPrimeTable());
        }

        private void ExecTblInitI(in Instruction i)
        {
            int pendingCount = i.NumVal2;
            if (pendingCount > 1)
            {
                // stack: tbl - oldest .. newest
                ref LuaValue batchTable = ref _valueStack.PeekReference(pendingCount);
                if (batchTable.Type != DataType.Table)
                {
                    throw new InternalErrorException(
                        "Unexpected type in table ctor : {0}",
                        batchTable
                    );
                }

                bool lastPosition = i.NumVal != 0;
                for (int offset = pendingCount - 1; offset >= 0; offset--)
                {
                    batchTable.TableUnchecked.InitNextArrayKeys(
                        _valueStack.PeekReference(offset),
                        lastPosition && offset == 0
                    );
                }

                _valueStack.RemoveLastDeferred(pendingCount);
                return;
            }

            // stack: tbl - val
            ref LuaValue val = ref _valueStack.PeekReference(0);
            ref LuaValue tbl = ref _valueStack.PeekReference(1);
            if (tbl.Type != DataType.Table)
            {
                _valueStack.RemoveLastDeferred(1);
                throw new InternalErrorException("Unexpected type in table ctor : {0}", tbl);
            }

            tbl.TableUnchecked.InitNextArrayKeys(val, i.NumVal != 0);
            _valueStack.RemoveLastDeferred(1);
        }

        private void ExecTblInitN(in Instruction i)
        {
            // stack: tbl - pending positional values - key - val
            ref LuaValue val = ref _valueStack.PeekReference(0);
            ref LuaValue key = ref _valueStack.PeekReference(1);
            ref LuaValue tbl = ref _valueStack.PeekReference(i.NumVal + 2);
            if (tbl.Type != DataType.Table)
            {
                _valueStack.RemoveLastDeferred(2);
                throw new InternalErrorException("Unexpected type in table ctor : {0}", tbl);
            }

            tbl.TableUnchecked.InitNextKey(key, val);
            _valueStack.RemoveLastDeferred(2);
        }

        private int ExecIndexSetBasic(in Instruction i, int instructionPtr)
        {
            // stack: vals.. - base - index
            ref readonly LuaValue originalIdx = ref _valueStack.PeekReference();
            ref readonly LuaValue obj = ref _valueStack.PeekReference(1);
            if (obj.Type == DataType.Table && originalIdx.IsInteger)
            {
                long integerKey = originalIdx.IntegerPayload;
                if (integerKey >= 1 && integerKey <= int.MaxValue)
                {
                    if (i.NumVal2 == 0)
                    {
                        ref readonly LuaValue value = ref _valueStack.PeekReference(i.NumVal + 2);
                        if (value.Type is not (DataType.Tuple or DataType.Void))
                        {
                            Table table = obj.TableUnchecked;
                            if (table.TrySetExistingIntegerValue((int)integerKey, in value))
                            {
                                _valueStack.RemoveLastDeferred(2);
                                return instructionPtr;
                            }

                            if (table.MetaTable == null)
                            {
                                table.SetIntegerValue((int)integerKey, in value);
                                _valueStack.RemoveLastDeferred(2);
                                return instructionPtr;
                            }

                            return ExecIndexSetBasicSlow(
                                in i,
                                instructionPtr,
                                stringKeyHash: -1,
                                skipTableLookup: true
                            );
                        }
                    }
                }
            }

            return ExecIndexSetBasicFallback(in i, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexSetBasicFallback(in Instruction i, int instructionPtr)
        {
            // stack: vals.. - base - index
            LuaValue originalIdx = _valueStack.Peek();
            LuaValue idx = originalIdx.ToScalar();
            LuaValue obj = _valueStack.Peek(1).ToScalar();

            if (obj.Type == DataType.Table)
            {
                LuaValue value = SelectResult(_valueStack.Peek(i.NumVal + 2), i.NumVal2);
                bool probed = true;
                bool updated;
                if (idx.IsInteger)
                {
                    long integerKey = idx.IntegerPayload;
                    if (integerKey >= 1 && integerKey <= int.MaxValue)
                    {
                        updated = obj.TableUnchecked.TrySetExistingIntegerValue(
                            (int)integerKey,
                            in value
                        );
                    }
                    else
                    {
                        updated = false;
                        probed = false;
                    }
                }
                else
                {
                    updated = obj.TableUnchecked.TrySetExistingValue(idx, value, -1);
                }

                if (updated)
                {
                    _valueStack.RemoveLastDeferred(2);
                    return instructionPtr;
                }

                return ExecIndexSetBasicSlow(
                    in i,
                    instructionPtr,
                    stringKeyHash: -1,
                    skipTableLookup: probed
                );
            }

            return ExecIndexSetBasicSlow(
                in i,
                instructionPtr,
                stringKeyHash: -1,
                skipTableLookup: false
            );
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexSetBasicNamed(in Instruction i, int instructionPtr)
        {
            // stack: vals.. - base
            ref readonly LuaValue originalIdx = ref _code.GetValueReferenceAt(i.ValueIndex);
            LuaValue obj = _valueStack.Peek().ToScalar();

            if (obj.Type == DataType.Table)
            {
                Table table = obj.TableUnchecked;
                LuaValue value = SelectResult(_valueStack.Peek(i.NumVal + 1), i.NumVal2);
                if (originalIdx.Type == DataType.String)
                {
                    string key = originalIdx.String;
                    int instructionIndex = instructionPtr - 1;
                    NamedIndexCache cache = _namedIndexCache;
                    if (
                        cache != null
                        && cache.TryGetNode(
                            instructionIndex,
                            i.ValueIndex,
                            table,
                            out int cachedNode
                        )
                        && table.TrySetExistingStringNode(cachedNode, key, in value)
                    )
                    {
                        _valueStack.RemoveLastDeferred();
                        return instructionPtr;
                    }

                    int stringKeyHash = TableStorage.ComputeStringHash(key);
                    if (
                        table.TrySetExistingStringHashedNode(
                            key,
                            stringKeyHash,
                            in value,
                            out int nodeIndex
                        )
                    )
                    {
                        StoreNamedIndexCache(instructionIndex, i.ValueIndex, table, nodeIndex);
                        _valueStack.RemoveLastDeferred();
                        return instructionPtr;
                    }

                    return ExecIndexSetBasicSlow(
                        in i,
                        instructionPtr,
                        stringKeyHash,
                        skipTableLookup: true
                    );
                }

                if (table.TrySetExistingValue(originalIdx.ToScalar(), value, -1))
                {
                    _valueStack.RemoveLastDeferred();
                    return instructionPtr;
                }

                return ExecIndexSetBasicSlow(
                    in i,
                    instructionPtr,
                    stringKeyHash: -1,
                    skipTableLookup: true
                );
            }

            int stringKeyHash2 =
                originalIdx.Type == DataType.String
                    ? TableStorage.ComputeStringHash(originalIdx.String)
                    : -1;
            return ExecIndexSetBasicSlow(
                in i,
                instructionPtr,
                stringKeyHash2,
                skipTableLookup: false
            );
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexSetBasicSlow(
            in Instruction i,
            int instructionPtr,
            int stringKeyHash,
            bool skipTableLookup
        )
        {
            LuaValue originalIdx = i.HasValue ? _code.GetValueAt(i.ValueIndex) : _valueStack.Pop();
            LuaValue idx = originalIdx.ToScalar();
            LuaValue obj = _valueStack.Pop().ToScalar();
            LuaValue value = GetStoreValue(i);
            return ExecIndexSetSlow(
                in i,
                originalIdx,
                idx,
                obj,
                value,
                stringKeyHash,
                isNameIndex: false,
                isMultiIndex: false,
                skipTableLookup,
                instructionPtr
            );
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexSetLocalIndex(
            in Instruction i,
            int instructionPtr,
            CallStackItem frame
        )
        {
            ValueSlot[] scope = frame.LocalScope;
            ref readonly LuaValue baseValue = ref ValueSlot.GetValueReference(
                ref scope[i.Symbol.IndexValue]
            );
            ref readonly LuaValue indexValue = ref ValueSlot.GetValueReference(
                ref scope[i.NumVal - 1]
            );
            if (baseValue.Type == DataType.Table && indexValue.IsInteger)
            {
                long integerKey = indexValue.IntegerPayload;
                if (integerKey >= 1 && integerKey <= int.MaxValue)
                {
                    ref readonly LuaValue value = ref _valueStack.PeekReference();
                    if (value.Type is not (DataType.Tuple or DataType.Void))
                    {
                        Table table = baseValue.TableUnchecked;
                        if (table.TrySetExistingIntegerValue((int)integerKey, in value))
                        {
                            return instructionPtr;
                        }

                        if (table.MetaTable == null)
                        {
                            table.SetIntegerValue((int)integerKey, in value);
                            return instructionPtr;
                        }

                        return ExecIndexSetLocalIndexSlow(
                            in i,
                            instructionPtr,
                            baseValue,
                            indexValue,
                            skipTableLookup: true
                        );
                    }
                }
            }

            return ExecIndexSetLocalIndexSlow(
                in i,
                instructionPtr,
                baseValue,
                indexValue,
                skipTableLookup: false
            );
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexSetLocalIndexSlow(
            in Instruction i,
            int instructionPtr,
            LuaValue baseValue,
            LuaValue indexValue,
            bool skipTableLookup
        )
        {
            LuaValue value = SelectResult(_valueStack.Peek(), 0);
            LuaValue baseScalar = baseValue.ToScalar();
            LuaValue idx = indexValue.ToScalar();
            int stringKeyHash =
                idx.Type == DataType.String ? TableStorage.ComputeStringHash(idx.String) : -1;
            return ExecIndexSetSlow(
                in i,
                indexValue,
                idx,
                baseScalar,
                value,
                stringKeyHash,
                isNameIndex: false,
                isMultiIndex: false,
                skipTableLookup,
                instructionPtr
            );
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexSetLocalNamed(
            in Instruction i,
            int instructionPtr,
            CallStackItem frame
        )
        {
            ref readonly LuaValue baseValue = ref ValueSlot.GetValueReference(
                ref frame.LocalScope[i.Symbol.IndexValue]
            );
            if (baseValue.Type == DataType.Table && i.NumVal2 == 0)
            {
                ref readonly LuaValue stackValue = ref _valueStack.PeekReference(i.NumVal);
                if (stackValue.Type is not (DataType.Tuple or DataType.Void))
                {
                    Table table = baseValue.TableUnchecked;
                    string key = _code.GetValueReferenceAt(i.ValueIndex).String;
                    int instructionIndex = instructionPtr - 1;
                    NamedIndexCache cache = _namedIndexCache;
                    if (
                        cache != null
                        && cache.TryGetNode(
                            instructionIndex,
                            i.ValueIndex,
                            table,
                            out int cachedNode
                        )
                        && table.TrySetExistingStringNode(cachedNode, key, in stackValue)
                    )
                    {
                        return instructionPtr;
                    }
                }
            }

            return ExecIndexSetLocalNamedSlow(in i, instructionPtr, baseValue);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexSetLocalNamedSlow(
            in Instruction i,
            int instructionPtr,
            LuaValue baseValue
        )
        {
            baseValue.CopyTo(ref _valueStack.AppendReference());
            return ExecIndexSetNamed(in i, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexSetNamed(in Instruction i, int instructionPtr)
        {
            // stack: vals.. - base
            ref readonly LuaValue originalIdx = ref _code.GetValueReferenceAt(i.ValueIndex);
            ref LuaValue baseSlot = ref _valueStack.PeekReference();
            if (
                baseSlot.Type == DataType.Table
                && originalIdx.Type == DataType.String
                && i.NumVal2 == 0
            )
            {
                ref readonly LuaValue stackValue = ref _valueStack.PeekReference(i.NumVal + 1);
                if (stackValue.Type != DataType.Tuple && stackValue.Type != DataType.Void)
                {
                    Table table = baseSlot.TableUnchecked;
                    string key = originalIdx.String;
                    int instructionIndex = instructionPtr - 1;
                    NamedIndexCache cache = _namedIndexCache;
                    if (
                        cache != null
                        && cache.TryGetNode(
                            instructionIndex,
                            i.ValueIndex,
                            table,
                            out int cachedNode
                        )
                        && table.TrySetExistingStringNode(cachedNode, key, in stackValue)
                    )
                    {
                        _valueStack.RemoveLastDeferred(1);
                        return instructionPtr;
                    }

                    int stringKeyHash = TableStorage.ComputeStringHash(key);
                    if (
                        table.TrySetExistingStringHashedNode(
                            key,
                            stringKeyHash,
                            in stackValue,
                            out int nodeIndex
                        )
                    )
                    {
                        StoreNamedIndexCache(instructionIndex, i.ValueIndex, table, nodeIndex);
                        _valueStack.RemoveLastDeferred(1);
                        return instructionPtr;
                    }
                }
            }

            return ExecIndexSetNamedGeneral(in i, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexSetNamedGeneral(in Instruction i, int instructionPtr)
        {
            // stack: vals.. - base
            ref readonly LuaValue originalIdx = ref _code.GetValueReferenceAt(i.ValueIndex);
            LuaValue obj = _valueStack.Pop().ToScalar();
            LuaValue value = GetStoreValue(i);

            if (originalIdx.Type == DataType.String)
            {
                string key = originalIdx.String;
                if (obj.Type == DataType.Table)
                {
                    Table table = obj.TableUnchecked;
                    int instructionIndex = instructionPtr - 1;
                    NamedIndexCache cache = _namedIndexCache;
                    if (
                        cache != null
                        && cache.TryGetNode(
                            instructionIndex,
                            i.ValueIndex,
                            table,
                            out int cachedNode
                        )
                        && table.TrySetExistingStringNode(cachedNode, key, in value)
                    )
                    {
                        return instructionPtr;
                    }

                    int stringKeyHash = TableStorage.ComputeStringHash(key);
                    if (
                        table.TrySetExistingStringHashedNode(
                            key,
                            stringKeyHash,
                            in value,
                            out int nodeIndex
                        )
                    )
                    {
                        StoreNamedIndexCache(instructionIndex, i.ValueIndex, table, nodeIndex);
                        return instructionPtr;
                    }

                    return ExecIndexSetSlow(
                        in i,
                        originalIdx,
                        originalIdx,
                        obj,
                        value,
                        stringKeyHash,
                        isNameIndex: true,
                        isMultiIndex: false,
                        skipTableLookup: true,
                        instructionPtr
                    );
                }

                int nonTableHash = TableStorage.ComputeStringHash(key);
                return ExecIndexSetSlow(
                    in i,
                    originalIdx,
                    originalIdx,
                    obj,
                    value,
                    nonTableHash,
                    isNameIndex: true,
                    isMultiIndex: false,
                    skipTableLookup: false,
                    instructionPtr
                );
            }

            LuaValue idx = originalIdx.ToScalar();
            if (
                obj.Type == DataType.Table
                && obj.TableUnchecked.TrySetExistingValue(idx, value, -1)
            )
            {
                return instructionPtr;
            }

            return ExecIndexSetSlow(
                in i,
                originalIdx,
                idx,
                obj,
                value,
                stringKeyHash: -1,
                isNameIndex: true,
                isMultiIndex: false,
                skipTableLookup: obj.Type == DataType.Table,
                instructionPtr
            );
        }

        private int ExecIndexSet(in Instruction i, int instructionPtr)
        {
            // stack: vals.. - base - index
            bool isNameIndex = i.OpCode == OpCode.IndexSetN;
            bool isMultiIndex = (i.OpCode == OpCode.IndexSetL);

            LuaValue originalIdx = i.HasValue ? _code.GetValueAt(i.ValueIndex) : _valueStack.Pop();
            LuaValue idx = originalIdx.ToScalar();
            LuaValue obj = _valueStack.Pop().ToScalar();
            LuaValue value = GetStoreValue(i);
            int stringKeyHash =
                i.HasValue && originalIdx.Type == DataType.String
                    ? TableStorage.ComputeStringHash(originalIdx.String)
                    : -1;

            if (
                !isMultiIndex
                && obj.Type == DataType.Table
                && obj.TableUnchecked.TrySetExistingValue(idx, value, stringKeyHash)
            )
            {
                return instructionPtr;
            }

            return ExecIndexSetSlow(
                in i,
                originalIdx,
                idx,
                obj,
                value,
                stringKeyHash,
                isNameIndex,
                isMultiIndex,
                skipTableLookup: !isMultiIndex && obj.Type == DataType.Table,
                instructionPtr
            );
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexSetSlow(
            in Instruction i,
            LuaValue originalIdx,
            LuaValue idx,
            LuaValue obj,
            LuaValue value,
            int stringKeyHash,
            bool isNameIndex,
            bool isMultiIndex,
            bool skipTableLookup,
            int instructionPtr
        )
        {
            int nestedMetaOps = 100; // sanity check, to avoid potential infinite loop here
            LuaValue h = default;

            while (nestedMetaOps > 0)
            {
                --nestedMetaOps;

                if (obj.Type == DataType.Table)
                {
                    if (skipTableLookup)
                    {
                        skipTableLookup = false;
                    }
                    else if (
                        !isMultiIndex
                        && obj.TableUnchecked.TrySetExistingValue(idx, value, stringKeyHash)
                    )
                    {
                        return instructionPtr;
                    }

                    h = GetMetamethodRaw(obj, Metamethods.NewIndex);

                    if (h.IsNil)
                    {
                        if (isMultiIndex)
                        {
                            throw new ScriptRuntimeException(
                                "cannot multi-index a table. userdata expected"
                            );
                        }

                        obj.TableUnchecked.SetValue(idx, value);
                        return instructionPtr;
                    }
                }
                else if (obj.Type == DataType.UserData)
                {
                    UserData ud = obj.UserData;

                    ReleaseDeferredValueStackSlots();
                    if (
                        !ud.Descriptor.SetIndex(
                            GetScript(),
                            ud.Object,
                            originalIdx,
                            value,
                            isNameIndex
                        )
                    )
                    {
                        throw ScriptRuntimeException.UserDataMissingField(
                            ud.Descriptor.Name,
                            idx.String
                        );
                    }

                    return instructionPtr;
                }
                else
                {
                    h = GetMetamethodRaw(obj, Metamethods.NewIndex);

                    if (h.IsNil)
                    {
                        string varDesc = _script.Options.LuaCompatibleErrors ? i.Name : null;
                        throw ScriptRuntimeException.IndexType(obj, varDesc);
                    }
                }

                if (h.Type == DataType.Function || h.Type == DataType.ClrFunction)
                {
                    if (isMultiIndex)
                    {
                        throw new ScriptRuntimeException(
                            "cannot multi-index through metamethods. userdata expected"
                        );
                    }

                    _valueStack.Push(h);
                    _valueStack.Push(obj);
                    _valueStack.Push(idx);
                    _valueStack.Push(value);
                    return InternalExecCall(
                        3,
                        instructionPtr,
                        returnFlags: MetamethodYieldBoundary,
                        discardResult: true
                    );
                }
                else
                {
                    obj = h;
                    h = LuaValue.Nil;
                }
            }
            throw ScriptRuntimeException.LoopInNewIndex();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private int ExecIndexLocal(in Instruction i, int instructionPtr, CallStackItem frame)
        {
            ValueSlot[] scope = frame.LocalScope;
            ref readonly LuaValue baseValue = ref ValueSlot.GetValueReference(
                ref scope[i.Symbol.IndexValue]
            );
            ref readonly LuaValue indexValue = ref ValueSlot.GetValueReference(
                ref scope[i.NumVal - 1]
            );
            if (baseValue.Type == DataType.Table && indexValue.IsInteger)
            {
                long integerKey = indexValue.IntegerPayload;
                if (integerKey >= 1 && integerKey <= int.MaxValue)
                {
                    ref LuaValue destination = ref _valueStack.AppendReference();
                    if (
                        baseValue.TableUnchecked.TryRawCopyNonNilPositiveIntTo(
                            (int)integerKey,
                            ref destination
                        )
                    )
                    {
                        return instructionPtr;
                    }

                    _valueStack.RemoveLastDeferred(1);
                }
            }

            return ExecIndexLocalSlow(in i, instructionPtr, baseValue, indexValue);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexLocalSlow(
            in Instruction i,
            int instructionPtr,
            LuaValue baseValue,
            LuaValue indexValue
        )
        {
            baseValue.CopyTo(ref _valueStack.AppendReference());
            indexValue.CopyTo(ref _valueStack.AppendReference());
            return ExecIndexBasicSlow(in i, instructionPtr, skipTableLookup: false);
        }

        private int ExecIndexBasic(in Instruction i, int instructionPtr)
        {
            // stack: base - index
            ref readonly LuaValue stackIdx = ref _valueStack.PeekReference();
            ref LuaValue baseSlot = ref _valueStack.PeekReference(1);
            if (baseSlot.Type == DataType.Table && stackIdx.IsInteger)
            {
                long integerKey = stackIdx.IntegerPayload;
                if (integerKey >= 1 && integerKey <= int.MaxValue)
                {
                    if (
                        baseSlot.TableUnchecked.TryRawCopyNonNilPositiveIntTo(
                            (int)integerKey,
                            ref baseSlot
                        )
                    )
                    {
                        _valueStack.RemoveLastDeferred(1);
                        return instructionPtr;
                    }

                    return ExecIndexBasicSlow(in i, instructionPtr, skipTableLookup: true);
                }
            }

            return ExecIndexBasicFallback(in i, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexBasicFallback(in Instruction i, int instructionPtr)
        {
            // stack: base - index
            LuaValue stackIdx = _valueStack.Peek().ToScalar();
            LuaValue baseObj = _valueStack.Peek(1).ToScalar();
            if (baseObj.Type == DataType.Table)
            {
                LuaValue v = default;
                if (stackIdx.IsInteger)
                {
                    long integerKey = stackIdx.IntegerPayload;
                    if (integerKey >= 1 && integerKey <= int.MaxValue)
                    {
                        baseObj.TableUnchecked.TryRawGet((int)integerKey, out v);
                    }
                    else
                    {
                        v = baseObj.TableUnchecked.GetValue(stackIdx);
                    }
                }
                else
                {
                    v = baseObj.TableUnchecked.GetValue(stackIdx);
                }

                if (!v.IsNil)
                {
                    _valueStack.Set(1, v);
                    _valueStack.RemoveLastDeferred(1);
                    return instructionPtr;
                }

                return ExecIndexBasicSlow(in i, instructionPtr, skipTableLookup: true);
            }

            return ExecIndexBasicSlow(in i, instructionPtr, skipTableLookup: false);
        }

        /// <summary>
        /// Stores a named-index cache hit. The cache object, entry array, and weak-reference
        /// holders allocate on this cold miss path; steady-state cache hits stay allocation-free.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void StoreNamedIndexCache(
            int instructionIndex,
            int valueIndex,
            Table table,
            int nodeIndex
        )
        {
            if (nodeIndex < 0)
            {
                return;
            }

            NamedIndexCache cache = _namedIndexCache;
            if (cache == null)
            {
                cache = new NamedIndexCache();
                _namedIndexCache = cache;
            }

            cache.Store(instructionIndex, valueIndex, table, nodeIndex);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexBasicNamed(in Instruction i, int instructionPtr)
        {
            // stack: base
            ref LuaValue baseSlot = ref _valueStack.PeekReference();
            if (baseSlot.Type == DataType.Table)
            {
                Table table = baseSlot.TableUnchecked;
                int instructionIndex = instructionPtr - 1;
                NamedIndexCache cache = _namedIndexCache;
                if (
                    cache != null
                    && cache.TryGet(instructionIndex, i.ValueIndex, table, out LuaValue cached)
                )
                {
                    cached.CopyTo(ref baseSlot);
                    return instructionPtr;
                }

                ref readonly LuaValue idx = ref _code.GetValueReferenceAt(i.ValueIndex);
                int stringKeyHash = i.NumVal2;
                if (stringKeyHash >= 0 && idx.Type == DataType.String)
                {
                    if (
                        table.TryRawGetNonNilStringHashedNode(
                            idx.String,
                            stringKeyHash,
                            ref baseSlot,
                            out int nodeIndex
                        )
                    )
                    {
                        StoreNamedIndexCache(instructionIndex, i.ValueIndex, table, nodeIndex);
                        return instructionPtr;
                    }

                    return ExecIndexBasicNamedMiss(in i, instructionPtr, table, in idx);
                }
            }

            return ExecIndexBasicNamedFallback(in i, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexBasicNamedMiss(
            in Instruction i,
            int instructionPtr,
            Table table,
            in LuaValue idx
        )
        {
            LuaValue v = table.GetValue(idx);
            if (!v.IsNil)
            {
                _valueStack.ReplaceTop(v);
                return instructionPtr;
            }

            return ExecIndexBasicSlow(in i, instructionPtr, skipTableLookup: true);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexBasicNamedFallback(in Instruction i, int instructionPtr)
        {
            LuaValue obj = _valueStack.Peek().ToScalar();
            if (obj.Type == DataType.Table)
            {
                LuaValue idx = _code.GetValueAt(i.ValueIndex).ToScalar();
                LuaValue v = default;
                int stringKeyHash = i.NumVal2;
                if (stringKeyHash >= 0 && idx.Type == DataType.String)
                {
                    if (!obj.TableUnchecked.TryRawGetStringHashed(idx.String, stringKeyHash, out v))
                    {
                        v = obj.TableUnchecked.GetValue(idx);
                    }
                }
                else
                {
                    v = obj.TableUnchecked.GetValue(idx);
                }

                if (!v.IsNil)
                {
                    _valueStack.ReplaceTop(v);
                    return instructionPtr;
                }

                return ExecIndexBasicSlow(in i, instructionPtr, skipTableLookup: true);
            }

            return ExecIndexBasicSlow(in i, instructionPtr, skipTableLookup: false);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexBasicSlow(in Instruction i, int instructionPtr, bool skipTableLookup)
        {
            LuaValue originalIdx = i.HasValue ? _code.GetValueAt(i.ValueIndex) : _valueStack.Pop();
            LuaValue idx = originalIdx.ToScalar();
            LuaValue obj = _valueStack.Pop().ToScalar();
            int stringKeyHash = i.HasValue ? i.NumVal2 : -1;
            return ExecIndexSlow(
                in i,
                originalIdx,
                idx,
                obj,
                stringKeyHash,
                isNameIndex: false,
                isMultiIndex: false,
                skipTableLookup,
                instructionPtr
            );
        }

        private int ExecIndex(in Instruction i, int instructionPtr)
        {
            // stack: base - index
            bool isNameIndex = i.OpCode == OpCode.IndexN;
            bool isMultiIndex = (i.OpCode == OpCode.IndexL);

            LuaValue originalIdx = i.HasValue ? _code.GetValueAt(i.ValueIndex) : _valueStack.Pop();
            LuaValue idx = originalIdx.ToScalar();
            LuaValue obj = _valueStack.Pop().ToScalar();
            int stringKeyHash = i.HasValue ? i.NumVal2 : -1;

            if (!isMultiIndex && obj.Type == DataType.Table)
            {
                LuaValue v = default;
                if (i.HasValue && stringKeyHash >= 0 && idx.Type == DataType.String)
                {
                    if (!obj.TableUnchecked.TryRawGetStringHashed(idx.String, stringKeyHash, out v))
                    {
                        v = obj.TableUnchecked.GetValue(idx);
                    }
                }
                else if (idx.IsInteger)
                {
                    long integerIndex = idx.IntegerPayload;
                    if (integerIndex >= 1 && integerIndex <= int.MaxValue)
                    {
                        obj.TableUnchecked.TryRawCopyNonNilPositiveIntTo((int)integerIndex, ref v);
                    }
                    else
                    {
                        v = obj.TableUnchecked.GetValue(idx);
                    }
                }
                else
                {
                    v = obj.TableUnchecked.GetValue(idx);
                }

                if (!v.IsNil)
                {
                    _valueStack.Push(v);
                    return instructionPtr;
                }
            }

            return ExecIndexSlow(
                in i,
                originalIdx,
                idx,
                obj,
                stringKeyHash,
                isNameIndex,
                isMultiIndex,
                skipTableLookup: !isMultiIndex && obj.Type == DataType.Table,
                instructionPtr
            );
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexLocalNamed(in Instruction i, int instructionPtr, CallStackItem frame)
        {
            ref readonly LuaValue baseValue = ref ValueSlot.GetValueReference(
                ref frame.LocalScope[i.Symbol.IndexValue]
            );
            if (baseValue.Type == DataType.Table)
            {
                Table table = baseValue.TableUnchecked;
                int instructionIndex = instructionPtr - 1;
                NamedIndexCache cache = _namedIndexCache;
                if (
                    cache != null
                    && cache.TryGet(instructionIndex, i.ValueIndex, table, out LuaValue cached)
                )
                {
                    cached.CopyTo(ref _valueStack.AppendReference());
                    return instructionPtr;
                }
            }

            return ExecIndexLocalNamedSlow(in i, instructionPtr, baseValue);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexLocalNamedSlow(
            in Instruction i,
            int instructionPtr,
            LuaValue baseValue
        )
        {
            baseValue.CopyTo(ref _valueStack.AppendReference());
            return ExecIndexNamed(in i, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexNamed(in Instruction i, int instructionPtr)
        {
            // stack: base
            ref LuaValue baseSlot = ref _valueStack.PeekReference();
            if (baseSlot.Type == DataType.Table)
            {
                Table table = baseSlot.TableUnchecked;
                int instructionIndex = instructionPtr - 1;
                NamedIndexCache cache = _namedIndexCache;
                if (
                    cache != null
                    && cache.TryGet(instructionIndex, i.ValueIndex, table, out LuaValue cached)
                )
                {
                    cached.CopyTo(ref baseSlot);
                    return instructionPtr;
                }

                ref readonly LuaValue idx = ref _code.GetValueReferenceAt(i.ValueIndex);
                int stringKeyHash = i.NumVal2;
                if (stringKeyHash >= 0 && idx.Type == DataType.String)
                {
                    if (
                        table.TryRawGetNonNilStringHashedNode(
                            idx.String,
                            stringKeyHash,
                            ref baseSlot,
                            out int nodeIndex
                        )
                    )
                    {
                        StoreNamedIndexCache(instructionIndex, i.ValueIndex, table, nodeIndex);
                        return instructionPtr;
                    }

                    return ExecIndexNamedMiss(in i, instructionPtr, table, in idx);
                }
            }

            return ExecIndexNamedFallback(in i, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexNamedMiss(
            in Instruction i,
            int instructionPtr,
            Table table,
            in LuaValue idx
        )
        {
            LuaValue v = table.GetValue(idx);
            if (!v.IsNil)
            {
                _valueStack.ReplaceTop(v);
                return instructionPtr;
            }

            return ExecIndexNamedFallback(in i, instructionPtr);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexNamedFallback(in Instruction i, int instructionPtr)
        {
            LuaValue originalIdx = _code.GetValueAt(i.ValueIndex);
            LuaValue idx = originalIdx.ToScalar();
            LuaValue obj = _valueStack.Pop().ToScalar();
            int stringKeyHash = i.NumVal2;

            if (obj.Type == DataType.Table)
            {
                LuaValue v = default;
                if (stringKeyHash >= 0 && idx.Type == DataType.String)
                {
                    if (!obj.TableUnchecked.TryRawGetStringHashed(idx.String, stringKeyHash, out v))
                    {
                        v = obj.TableUnchecked.GetValue(idx);
                    }
                }
                else
                {
                    v = obj.TableUnchecked.GetValue(idx);
                }

                if (!v.IsNil)
                {
                    _valueStack.Push(v);
                    return instructionPtr;
                }

                return ExecIndexSlow(
                    in i,
                    originalIdx,
                    idx,
                    obj,
                    stringKeyHash,
                    isNameIndex: true,
                    isMultiIndex: false,
                    skipTableLookup: true,
                    instructionPtr
                );
            }

            return ExecIndexSlow(
                in i,
                originalIdx,
                idx,
                obj,
                stringKeyHash,
                isNameIndex: true,
                isMultiIndex: false,
                skipTableLookup: false,
                instructionPtr
            );
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private int ExecIndexSlow(
            in Instruction i,
            LuaValue originalIdx,
            LuaValue idx,
            LuaValue obj,
            int stringKeyHash,
            bool isNameIndex,
            bool isMultiIndex,
            bool skipTableLookup,
            int instructionPtr
        )
        {
            int nestedMetaOps = 100; // sanity check, to avoid potential infinite loop here
            LuaValue h = default;

            while (nestedMetaOps > 0)
            {
                --nestedMetaOps;

                if (obj.Type == DataType.Table)
                {
                    if (skipTableLookup)
                    {
                        skipTableLookup = false;
                    }
                    else if (!isMultiIndex)
                    {
                        LuaValue v = default;
                        if (i.HasValue && stringKeyHash >= 0 && idx.Type == DataType.String)
                        {
                            if (
                                !obj.TableUnchecked.TryRawGetStringHashed(
                                    idx.String,
                                    stringKeyHash,
                                    out v
                                )
                            )
                            {
                                v = obj.TableUnchecked.GetValue(idx);
                            }
                        }
                        else
                        {
                            v = obj.TableUnchecked.GetValue(idx);
                        }

                        if (!v.IsNil)
                        {
                            _valueStack.Push(v);
                            return instructionPtr;
                        }
                    }

                    h = GetMetamethodRaw(obj, Metamethods.Index);

                    if (h.IsNil)
                    {
                        if (isMultiIndex)
                        {
                            throw new ScriptRuntimeException(
                                "cannot multi-index a table. userdata expected"
                            );
                        }

                        _valueStack.Push(LuaValue.Nil);
                        return instructionPtr;
                    }
                }
                else if (obj.Type == DataType.UserData)
                {
                    UserData ud = obj.UserData;

                    LuaValue v = default;
                    if (
                        !UserDataAccess.TryIndex(
                            ud.Descriptor,
                            GetScript(),
                            ud.Object,
                            originalIdx,
                            isNameIndex,
                            out v
                        )
                    )
                    {
                        throw ScriptRuntimeException.UserDataMissingField(
                            ud.Descriptor.Name,
                            idx.String
                        );
                    }

                    _valueStack.Push(v);
                    return instructionPtr;
                }
                else
                {
                    h = GetMetamethodRaw(obj, Metamethods.Index);

                    if (h.IsNil)
                    {
                        string varDesc = _script.Options.LuaCompatibleErrors ? i.Name : null;
                        throw ScriptRuntimeException.IndexType(obj, varDesc);
                    }
                }

                if (h.Type == DataType.Function || h.Type == DataType.ClrFunction)
                {
                    if (isMultiIndex)
                    {
                        throw new ScriptRuntimeException(
                            "cannot multi-index through metamethods. userdata expected"
                        );
                    }

                    _valueStack.Push(h);
                    _valueStack.Push(obj);
                    _valueStack.Push(idx);
                    return InternalExecCall(
                        2,
                        instructionPtr,
                        returnFlags: CallStackItemFlags.SingleOperatorResult
                            | MetamethodYieldBoundary
                    );
                }
                else
                {
                    obj = h;
                    h = LuaValue.Nil;
                }
            }

            throw ScriptRuntimeException.LoopInIndex();
        }

        /// <summary>
        /// Checks whether the current call stack depth exceeds the sandbox limit.
        /// Throws <see cref="SandboxViolationException"/> if the limit is exceeded and
        /// the callback does not allow continuation.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void CheckSandboxCallStackDepth()
        {
            SandboxOptions sandbox = _script.Options.Sandbox;
            if (sandbox.HasCallStackDepthLimit)
            {
                CheckSandboxCallStackDepthSlow(sandbox);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void CheckSandboxCallStackDepthSlow(SandboxOptions sandbox)
        {
            int currentDepth = _executionStack.Count;
            int maxDepth = sandbox.MaxCallStackDepth;

            if (currentDepth >= maxDepth)
            {
                Func<Script, int, bool> callback = sandbox.OnRecursionLimitExceeded;
                ReleaseDeferredValueStackSlots();
                if (callback == null || !callback(_script, currentDepth))
                {
                    throw new SandboxViolationException(
                        SandboxViolationType.RecursionLimitExceeded,
                        maxDepth,
                        currentDepth
                    );
                }
            }
        }

        /// <summary>
        /// Rents a call frame after verifying the execution stack is below its configured ceiling.
        /// Checking before renting means an overflow throws with nothing rented, so the pooled frame is never
        /// leaked on the (pcall-catchable) overflow path. The subsequent push then cannot exceed the ceiling.
        /// </summary>
        /// <remarks>
        /// Only the thread executing this processor rents and returns frames, and it holds the
        /// spare-frame cache for its whole outermost entry (see <see cref="EnterProcessor"/>),
        /// so the cache needs no per-call atomics or locks.
        /// </remarks>
        /// <returns>A call frame the caller must push and eventually return.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private CallStackItem RentCallFrame()
        {
            int maxCapacity = _executionStack.MaxCapacity;
            if (maxCapacity > 0 && _executionStack.Count >= maxCapacity)
            {
                throw ScriptRuntimeException.StackOverflow();
            }

            int count = _retainedCallFrameCount;
            if (count > 0)
            {
                CallStackItem[] retained = _retainedCallFrames;
                count--;

                // Shrink the visible range before clearing the slot: an interrupted rent then
                // hides one frame instead of exposing a null one.
                _retainedCallFrameCount = count;
                CallStackItem frame = retained[count];
                retained[count] = null;
                return frame;
            }

            return CallStackItemPool.Rent();
        }

        /// <summary>
        /// Returns a call frame to this processor's bounded spare-frame cache. The main processor
        /// keeps frames cached across top-level host calls so repeated calls reuse them without
        /// touching the shared pool; coroutine processors drain at their dead boundary, and a trim
        /// request drains the cache. Cache bytes remain visible through processor memory statistics.
        /// </summary>
        /// <remarks>
        /// Inlined into the ordinary return sites: the frame-cache hit path is a handful of
        /// branches and stores, and the call overhead was measurable on call-heavy workloads.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void ReturnCallFrame(CallStackItem frame)
        {
            ReturnCallFrame(frame, resetCallbackOnly: false);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void ReturnClrFastCallFrame(CallStackItem frame)
        {
            ReturnCallFrame(frame, resetCallbackOnly: true);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void ReturnCallFrame(CallStackItem frame, bool resetCallbackOnly)
        {
            if (frame == null)
            {
                return;
            }

            if (Volatile.Read(ref _callFrameCacheTrimRequested) != 0)
            {
                ReturnCallFrameWithTrim(frame, resetCallbackOnly);
                return;
            }

            CallStackItem[] retained = _retainedCallFrames;
            if (retained != null && _retainedCallFrameCount < retained.Length)
            {
                ResetCallFrameForReturn(frame, resetCallbackOnly);
                StoreRetainedCallFrame(frame);
                return;
            }

            ResetCallFrameForReturn(frame, resetCallbackOnly);
            CallStackItemPool.ReturnAlreadyReset(frame);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ReturnCallFrameWithTrim(CallStackItem frame, bool resetCallbackOnly)
        {
            DrainHeldCallFrameCache();
            ResetCallFrameForReturn(frame, resetCallbackOnly);
            CallStackItemPool.ReturnAlreadyReset(frame);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ResetCallFrameForReturn(CallStackItem frame, bool resetCallbackOnly)
        {
            if (resetCallbackOnly)
            {
                frame.ResetCallbackFrame();
            }
            else
            {
                frame.Reset();
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void StoreRetainedCallFrame(CallStackItem frame)
        {
            CallStackItem[] retained = _retainedCallFrames;
            int count = _retainedCallFrameCount;
            retained[count] = frame;
            _retainedCallFrameCount = count + 1;
        }

        /// <summary>
        /// Acquires exclusive ownership of a dead processor's cache and stacks for coroutine
        /// recycling. Recycling is rejected while the cache is held by an active execution entry
        /// or trim, including from another thread, so an execution-end callback that waits for a
        /// dispatched recycle cannot deadlock and a concurrent finalization cannot race teardown.
        /// </summary>
        private void AcquireCallFrameCacheForRecycle()
        {
            long desired = ExecutionStateExecuting | EncodeExecutionOwner(GetThreadId());
            long previous = Interlocked.CompareExchange(
                ref _executionState,
                desired,
                ExecutionStateIdle
            );

            if (previous != ExecutionStateIdle)
            {
                throw new InvalidOperationException(
                    "coroutine is still finishing execution and cannot be recycled yet"
                );
            }
        }

        /// <summary>
        /// Releases the recycle ownership acquired by <see cref="AcquireCallFrameCacheForRecycle"/>
        /// and honors a trim request that arrived while recycling.
        /// </summary>
        private void ReleaseCallFrameCacheForRecycle()
        {
            Interlocked.Exchange(ref _executionState, ExecutionStateIdle);
            if (Volatile.Read(ref _callFrameCacheTrimRequested) != 0)
            {
                TrimRetainedCallFrames();
            }
        }

        /// <summary>
        /// Releases the spare-frame cache and thread ownership when the outermost entry leaves,
        /// then honors a trim that another thread requested while this processor was executing.
        /// </summary>
        private void ReleaseCallFrameCache()
        {
            // The full fence pairs with the one in TrimRetainedCallFrames: either the trimmer
            // observes the idle cache and drains it, or this read observes its request.
            Interlocked.Exchange(ref _executionState, ExecutionStateIdle);
            if (Volatile.Read(ref _callFrameCacheTrimRequested) != 0)
            {
                TrimRetainedCallFrames();
            }
        }

        /// <summary>
        /// Returns every spare frame to the shared pool. The caller must hold the cache.
        /// </summary>
        private void DrainHeldCallFrameCache()
        {
            Volatile.Write(ref _callFrameCacheTrimRequested, 0);
            CallStackItem[] retained = _retainedCallFrames;
            int count = _retainedCallFrameCount;
            _retainedCallFrameCount = 0;
            for (int i = 0; i < count; i++)
            {
                CallStackItem frame = retained[i];
                retained[i] = null;
                CallStackItemPool.ReturnAlreadyReset(frame);
            }
        }

        /// <summary>
        /// Drops every spare frame held by this processor back to the shared pool. Safe from any
        /// thread: an idle processor is drained immediately, the executing thread drains its own
        /// cache directly (for example from a host callback), and a processor executing on another
        /// thread drains at its next frame return or when its outermost entry leaves.
        /// </summary>
        internal void TrimRetainedCallFrames()
        {
            long state = Volatile.Read(ref _executionState);
            if (
                (state & ExecutionCacheStateMask) == ExecutionStateExecuting
                && DecodeExecutionOwner(state) == GetThreadId()
            )
            {
                DrainHeldCallFrameCache();
                return;
            }

            while (true)
            {
                bool claimed = false;
                try
                {
                    // Claim inside a finally so a thread abort (Unity Mono) cannot land between a
                    // successful claim and the release below and leave every later entry waiting.
                    try { }
                    finally
                    {
                        claimed =
                            Interlocked.CompareExchange(
                                ref _executionState,
                                ExecutionStateTrimming,
                                ExecutionStateIdle
                            ) == ExecutionStateIdle;
                    }

                    if (claimed)
                    {
                        DrainHeldCallFrameCache();
                        return;
                    }
                }
                finally
                {
                    if (claimed)
                    {
                        Volatile.Write(ref _executionState, ExecutionStateIdle);
                    }
                }

                // Another thread holds the cache. Leave a request for it; the full fence pairs
                // with ReleaseCallFrameCache so a holder that just went idle is not missed.
                Interlocked.Exchange(ref _callFrameCacheTrimRequested, 1);
                if (Volatile.Read(ref _executionState) != ExecutionStateIdle)
                {
                    return;
                }
            }
        }

        /// <summary>
        /// Moves this dead processor's spare-frame cache to a processor that recycles its stacks.
        /// </summary>
        private void DetachCallFrameCache(out CallStackItem[] retained, out int count)
        {
            long previous = ExecutionStateTrimming;
            try
            {
                SpinWait spinner = default;
                while (true)
                {
                    // Claim inside a finally so a thread abort cannot strand the cache claimed.
                    try { }
                    finally
                    {
                        previous = Interlocked.CompareExchange(
                            ref _executionState,
                            ExecutionStateTrimming,
                            ExecutionStateIdle
                        );
                    }

                    if (previous != ExecutionStateTrimming)
                    {
                        break;
                    }

                    // A trimmer holds the idle cache only for one drain.
                    spinner.SpinOnce();
                }

                // Executing means the recycle runs inside this processor's own (finishing) entry
                // on its thread, which already holds the cache.
                retained = _retainedCallFrames;
                count = 0;
                int handedOff = _retainedCallFrameCount;
                _retainedCallFrames = null;
                _retainedCallFrameCount = 0;

                // Dead coroutine caches are already drained at the dead boundary, so displaced
                // frames go straight back to the shared pool instead of being handed to the
                // replacement processor. Doing this while the idle cache stays claimed also
                // honors a concurrent trim request instead of leaving frames outside its view.
                if (handedOff > 0 && retained != null)
                {
                    for (int i = 0; i < handedOff; i++)
                    {
                        CallStackItem frame = retained[i];
                        retained[i] = null;
                        CallStackItemPool.ReturnAlreadyReset(frame);
                    }
                }

                Interlocked.Exchange(ref _callFrameCacheTrimRequested, 0);
            }
            finally
            {
                if (previous == ExecutionStateIdle)
                {
                    Volatile.Write(ref _executionState, ExecutionStateIdle);
                }
            }
        }

        /// <summary>
        /// Gets the number of spare frames currently retained by this processor.
        /// </summary>
        internal int RetainedCallFrameCountForTests
        {
            get { return Volatile.Read(ref _retainedCallFrameCount); }
        }

        /// <summary>
        /// Gets whether a trim from another thread is waiting for the executing thread to drain.
        /// </summary>
        internal bool CallFrameTrimRequestedForTests
        {
            get { return Volatile.Read(ref _callFrameCacheTrimRequested) != 0; }
        }

        /// <summary>
        /// Converts a LuaValue to a LuaNumber for arithmetic operations.
        /// In Lua 5.4+, strings are NOT automatically coerced to numbers by the arithmetic operators;
        /// instead, coercion happens via the string metatable's arithmetic metamethods.
        /// In Lua 5.1-5.3, strings are automatically coerced to numbers.
        /// </summary>
        /// <param name="value">The value to convert.</param>
        /// <returns>
        /// The LuaNumber if conversion is possible without violating version semantics;
        /// null if the value cannot be used as a number in arithmetic.
        /// </returns>
        private LuaNumber? CastToLuaNumberForArithmetic(LuaValue value)
        {
            LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                _script.CompatibilityVersion
            );
            if (value.Type == DataType.String && version >= LuaCompatibilityVersion.Lua54)
            {
                // Lua 5.4+ delegates string conversion to the arithmetic metamethod.
                return null;
            }

            return value.CastToLuaNumber(version, forArithmetic: true);
        }
    }
}
