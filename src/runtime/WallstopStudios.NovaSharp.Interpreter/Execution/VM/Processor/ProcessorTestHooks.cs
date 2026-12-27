namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
    using System.Collections.Generic;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Debugging;

    /// <content>
    /// Exposes internal processor state for unit tests.
    /// </content>
    internal sealed partial class Processor
    {
        /// <summary>
        /// Gets the parent processor instance (test helper).
        /// </summary>
        internal Processor ParentProcessorForTests
        {
            get { return _parent; }
        }

        /// <summary>
        /// Exposes the deferred entry closure for lifecycle assertions.
        /// </summary>
        internal Closure InitialClosureForTests
        {
            get { return _initialClosure; }
        }

        /// <summary>
        /// Exposes the value stack for assertions.
        /// </summary>
        internal FastStack<LuaValue> GetValueStackForTests()
        {
            return _valueStack;
        }

        /// <summary>
        /// Exposes the execution stack for assertions.
        /// </summary>
        internal FastStack<CallStackItem> GetExecutionStackForTests()
        {
            return _executionStack;
        }

        /// <summary>
        /// Exposes the coroutine stack for assertions.
        /// </summary>
        internal List<Processor> GetCoroutineStackForTests()
        {
            return _coroutinesStack;
        }

        /// <summary>
        /// Replaces the coroutine stack with a test-provided instance.
        /// </summary>
        internal void ReplaceCoroutineStackForTests(List<Processor> stack)
        {
            if (stack == null)
            {
                throw new ArgumentNullException(nameof(stack));
            }

            _coroutinesStack = stack;
        }

        /// <summary>
        /// Overrides thread ownership metadata to simulate nested entries.
        /// </summary>
        internal void SetThreadOwnershipStateForTests(int owningThreadId, int executionNesting)
        {
            long ownerToken = EncodeExecutionOwner(owningThreadId);
            _executionState =
                ownerToken == 0 || executionNesting <= 0
                    ? ExecutionStateIdle
                    : ExecutionStateExecuting | ownerToken;
            _executionNesting = executionNesting;
            _callFrameCacheHolds = executionNesting;
        }

        /// <summary>
        /// Runs the trimming-wait claim helper against an idle state and reports whether the
        /// successful compare-exchange returned the claimed state to the caller.
        /// </summary>
        internal bool ClaimStateFromIdleForTests(int owningThreadId)
        {
            long desired = ExecutionStateExecuting | EncodeExecutionOwner(owningThreadId);
            long claimed = ClaimExecutionStateWhileTrimming(desired);
            return claimed == desired && _executionState == desired;
        }

        /// <summary>
        /// Calls <see cref="EnterProcessor"/> without changing production state (test-only).
        /// </summary>
        internal bool EnterProcessorForTests()
        {
            bool entered = false;
            EnterProcessor(ref entered);
            return entered;
        }

        /// <summary>
        /// Calls <see cref="LeaveProcessor"/> without changing production state (test-only).
        /// </summary>
        internal void LeaveProcessorForTests()
        {
            LeaveProcessor();
        }

        /// <summary>
        /// Creates a child processor via the private constructor to facilitate unit tests.
        /// </summary>
        internal static Processor CreateChildProcessorForTests(Processor parentProcessor)
        {
            if (parentProcessor == null)
            {
                throw new ArgumentNullException(nameof(parentProcessor));
            }

            return new Processor(parentProcessor);
        }

        /// <summary>
        /// Creates a recycled processor via the private constructor for testing pooling.
        /// </summary>
        internal static Processor CreateRecycledProcessorForTests(
            Processor parentProcessor,
            Processor recycleProcessor
        )
        {
            if (parentProcessor == null)
            {
                throw new ArgumentNullException(nameof(parentProcessor));
            }

            if (recycleProcessor == null)
            {
                throw new ArgumentNullException(nameof(recycleProcessor));
            }

            return new Processor(parentProcessor, recycleProcessor);
        }

        /// <summary>
        /// Sets the <see cref="CanYield"/> flag and returns the previous value.
        /// </summary>
        internal bool SwapCanYieldForTests(bool canYield)
        {
            bool original = _canYield;
            _canYield = canYield;
            return original;
        }

        /// <summary>
        /// Wraps <see cref="StackTopToArray"/> so tests can inspect the stack.
        /// </summary>
        internal LuaValue[] StackTopToArrayForTests(int items, bool pop)
        {
            return StackTopToArray(items, pop);
        }

        /// <summary>
        /// Wraps <see cref="StackTopToArrayReverse"/> so tests can inspect the stack.
        /// </summary>
        internal LuaValue[] StackTopToArrayReverseForTests(int items, bool pop)
        {
            return StackTopToArrayReverse(items, pop);
        }

        /// <summary>
        /// Invokes debugger-thread refresh logic and returns the resulting watch list.
        /// </summary>
        internal List<WatchItem> RefreshDebuggerThreadsForTests()
        {
            return RefreshDebuggerThreads(default);
        }

        /// <summary>
        /// Invokes <see cref="PopExecStackAndCheckVStack"/> for assertions.
        /// </summary>
        internal int PopExecStackAndCheckVStackForTests(int expectedGuard)
        {
            return PopExecStackAndCheckVStack(expectedGuard);
        }

        /// <summary>
        /// Executes the CNOT opcode implementation for tests.
        /// </summary>
        internal void ExecCNotForTests(Instruction instruction)
        {
            ExecCNot(instruction);
        }

        /// <summary>
        /// Executes the ARGS opcode implementation for tests.
        /// </summary>
        internal void ExecArgsForTests(Instruction instruction)
        {
            ExecArgs(in instruction, _executionStack.Peek());
        }

        /// <summary>
        /// Executes the BEGINFN opcode implementation for tests.
        /// </summary>
        internal void ExecBeginFnForTests(Instruction instruction)
        {
            ExecBeginFn(instruction, instructionPtr: -1, _executionStack.Peek());
        }

        /// <summary>
        /// Runs the to-be-closed cleanup logic against a custom frame (test helper).
        /// </summary>
        internal void CloseSymbolsSubsetForTests(
            CallStackItem frame,
            SymbolRef[] symbols,
            LuaValue errorValue
        )
        {
            CloseSymbolsSubset(frame, symbols, errorValue, instructionPtr: -1);
        }

        /// <summary>
        /// Invokes <see cref="ClearBlockData"/> to help tests verify block unwinding.
        /// </summary>
        internal void ClearBlockDataForTests(Instruction instruction)
        {
            ClearBlockData(instruction);
        }

        /// <summary>
        /// Invokes <see cref="CleanBlockData"/> to help tests verify backward-<c>goto</c> cleanup.
        /// </summary>
        internal void CleanBlockDataForTests(Instruction instruction)
        {
            CleanBlockData(instruction);
        }

        /// <summary>
        /// Wraps <see cref="ProcessorScope.GetGlobalSymbol"/> for tests.
        /// </summary>
        internal static LuaValue GetGlobalSymbolForTests(LuaValue env, string name)
        {
            return GetGlobalSymbol(env, name);
        }

        /// <summary>
        /// Wraps <see cref="ProcessorScope.SetGlobalSymbol"/> for tests.
        /// </summary>
        internal static void SetGlobalSymbolForTests(LuaValue env, string name, LuaValue value)
        {
            SetGlobalSymbol(env, name, value);
        }

        /// <summary>
        /// Wraps the tuple-adjustment helper for tests.
        /// </summary>
        internal static LuaValue[] InternalAdjustTupleForTests(IList<LuaValue> values)
        {
            return InternalAdjustTuple(values);
        }

        /// <summary>
        /// Executes the ITERPREP opcode implementation for tests.
        /// </summary>
        internal void ExecIterPrepForTests(Instruction instruction)
        {
            ExecIterPrep(instruction);
        }

        /// <summary>
        /// Executes the RET opcode implementation for tests.
        /// </summary>
        internal void ExecRetForTests(Instruction instruction)
        {
            ExecRet(instruction, instructionPtr: -1, _executionStack.Peek());
        }

        /// <summary>
        /// Executes the BITNOT opcode implementation for tests.
        /// </summary>
        internal void ExecBitNotForTests(Instruction instruction, int instructionPtr)
        {
            ExecBitNot(instruction, instructionPtr);
        }

        /// <summary>
        /// Executes the BITAND opcode implementation for tests.
        /// </summary>
        internal void ExecBitAndForTests(Instruction instruction, int instructionPtr)
        {
            ExecBitAnd(instruction, instructionPtr);
        }

        /// <summary>
        /// Executes the FLOORDIV opcode implementation for tests.
        /// </summary>
        internal void ExecFloorDivForTests(Instruction instruction, int instructionPtr)
        {
            ExecFloorDiv(instruction, instructionPtr);
        }

        /// <summary>
        /// Executes the MOD opcode implementation for tests.
        /// </summary>
        internal void ExecModForTests(Instruction instruction, int instructionPtr)
        {
            ExecMod(instruction, instructionPtr);
        }

        /// <summary>
        /// Executes the TBLINITI opcode implementation for tests.
        /// </summary>
        internal void ExecTblInitIForTests(Instruction instruction)
        {
            ExecTblInitI(instruction);
        }

        /// <summary>
        /// Executes the TBLINITN opcode implementation for tests.
        /// </summary>
        internal void ExecTblInitNForTests(Instruction instruction)
        {
            ExecTblInitN(instruction);
        }

        /// <summary>
        /// Executes the INDEXSET opcode implementation for tests.
        /// </summary>
        internal void ExecIndexSetForTests(Instruction instruction, int instructionPtr)
        {
            ExecIndexSet(instruction, instructionPtr);
        }

        /// <summary>
        /// Creates a standalone instruction carrying a literal operand for processor unit tests.
        /// </summary>
        internal Instruction CreateInstructionWithValueForTests(
            OpCode opCode,
            LuaValue value,
            int numVal = 0,
            int numVal2 = 0
        )
        {
            ref Instruction instruction = ref _rootChunk.Code.Append(SourceRef.GetClrLocation());
            instruction.OpCode = opCode;
            instruction.NumVal = numVal;
            instruction.NumVal2 = numVal2;
            instruction.ValueIndex = _rootChunk.Code.AddValue(value);

            if (
                value.Type == DataType.String
                && opCode is OpCode.Index or OpCode.IndexN or OpCode.IndexL
            )
            {
                instruction.NumVal2 = TableStorage.ComputeStringHash(value.String);
            }

            return instruction;
        }

        /// <summary>
        /// Executes the INDEX opcode implementation for tests.
        /// </summary>
        internal void ExecIndexForTests(Instruction instruction, int instructionPtr)
        {
            ExecIndex(instruction, instructionPtr);
        }
    }
}
