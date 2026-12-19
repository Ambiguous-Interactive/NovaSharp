namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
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
        private const int CallFrameCacheIdle = 0;
        private const int CallFrameCacheExecuting = 1;
        private const int CallFrameCacheTrimming = 2;

        // Spare frames are touched only by the holder of _callFrameCacheState: the thread
        // executing this processor (claimed once per outermost entry) or a trimmer that claimed
        // an idle processor. Rent and return are therefore plain array operations.
        private CallStackItem[] _retainedCallFrames;
        private int _retainedCallFrameCount;
        private int _callFrameCacheState;
        private int _callFrameCacheOwnerThreadId = -1;
        private int _callFrameCacheTrimRequested;
        private List<Processor> _coroutinesStack;

        private Table _globalTable;
        private readonly Script _script;
        private readonly Processor _parent;
        private CoroutineState _state;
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

        [StructLayout(LayoutKind.Sequential)]
        private struct CallArguments2
        {
            internal LuaValue _arg0;
            internal LuaValue _arg1;

            internal CallArguments2(LuaValue arg0, LuaValue arg1)
            {
                _arg0 = arg0;
                _arg1 = arg1;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CallArguments3
        {
            internal LuaValue _arg0;
            internal LuaValue _arg1;
            internal LuaValue _arg2;

            internal CallArguments3(LuaValue arg0, LuaValue arg1, LuaValue arg2)
            {
                _arg0 = arg0;
                _arg1 = arg1;
                _arg2 = arg2;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CallArguments4
        {
            internal LuaValue _arg0;
            internal LuaValue _arg1;
            internal LuaValue _arg2;
            internal LuaValue _arg3;

            internal CallArguments4(LuaValue arg0, LuaValue arg1, LuaValue arg2, LuaValue arg3)
            {
                _arg0 = arg0;
                _arg1 = arg1;
                _arg2 = arg2;
                _arg3 = arg3;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CallArguments5
        {
            internal LuaValue _arg0;
            internal LuaValue _arg1;
            internal LuaValue _arg2;
            internal LuaValue _arg3;
            internal LuaValue _arg4;

            internal CallArguments5(
                LuaValue arg0,
                LuaValue arg1,
                LuaValue arg2,
                LuaValue arg3,
                LuaValue arg4
            )
            {
                _arg0 = arg0;
                _arg1 = arg1;
                _arg2 = arg2;
                _arg3 = arg3;
                _arg4 = arg4;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CallArguments6
        {
            internal LuaValue _arg0;
            internal LuaValue _arg1;
            internal LuaValue _arg2;
            internal LuaValue _arg3;
            internal LuaValue _arg4;
            internal LuaValue _arg5;

            internal CallArguments6(
                LuaValue arg0,
                LuaValue arg1,
                LuaValue arg2,
                LuaValue arg3,
                LuaValue arg4,
                LuaValue arg5
            )
            {
                _arg0 = arg0;
                _arg1 = arg1;
                _arg2 = arg2;
                _arg3 = arg3;
                _arg4 = arg4;
                _arg5 = arg5;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CallArguments7
        {
            internal LuaValue _arg0;
            internal LuaValue _arg1;
            internal LuaValue _arg2;
            internal LuaValue _arg3;
            internal LuaValue _arg4;
            internal LuaValue _arg5;
            internal LuaValue _arg6;

            internal CallArguments7(
                LuaValue arg0,
                LuaValue arg1,
                LuaValue arg2,
                LuaValue arg3,
                LuaValue arg4,
                LuaValue arg5,
                LuaValue arg6
            )
            {
                _arg0 = arg0;
                _arg1 = arg1;
                _arg2 = arg2;
                _arg3 = arg3;
                _arg4 = arg4;
                _arg5 = arg5;
                _arg6 = arg6;
            }
        }

        private readonly ref struct ClrCallArguments
        {
            private readonly LuaValue[] _array;
            private readonly ReadOnlySpan<LuaValue> _span;
            private readonly LuaValue _arg0;
            private readonly LuaValue _arg1;
            private readonly LuaValue _arg2;
            private readonly LuaValue _arg3;
            private readonly LuaValue _arg4;
            private readonly LuaValue _arg5;
            private readonly LuaValue _arg6;
            private readonly int _count;
            private readonly bool _hasSpan;

            internal ClrCallArguments(LuaValue[] args)
            {
                _array = args;
                _span = default;
                _arg0 = default;
                _arg1 = default;
                _arg2 = default;
                _arg3 = default;
                _arg4 = default;
                _arg5 = default;
                _arg6 = default;
                _count = args != null ? args.Length : 0;
                _hasSpan = false;
            }

            internal ClrCallArguments(ReadOnlySpan<LuaValue> args)
            {
                _array = null;
                _span = args;
                _arg0 = default;
                _arg1 = default;
                _arg2 = default;
                _arg3 = default;
                _arg4 = default;
                _arg5 = default;
                _arg6 = default;
                _count = args.Length;
                _hasSpan = true;
            }

            internal ClrCallArguments(LuaValue arg)
            {
                _array = null;
                _span = default;
                _arg0 = arg;
                _arg1 = default;
                _arg2 = default;
                _arg3 = default;
                _arg4 = default;
                _arg5 = default;
                _arg6 = default;
                _count = 1;
                _hasSpan = false;
            }

            internal ClrCallArguments(LuaValue arg1, LuaValue arg2)
            {
                _array = null;
                _span = default;
                _arg0 = arg1;
                _arg1 = arg2;
                _arg2 = default;
                _arg3 = default;
                _arg4 = default;
                _arg5 = default;
                _arg6 = default;
                _count = 2;
                _hasSpan = false;
            }

            internal ClrCallArguments(LuaValue arg1, LuaValue arg2, LuaValue arg3)
            {
                _array = null;
                _span = default;
                _arg0 = arg1;
                _arg1 = arg2;
                _arg2 = arg3;
                _arg3 = default;
                _arg4 = default;
                _arg5 = default;
                _arg6 = default;
                _count = 3;
                _hasSpan = false;
            }

            internal ClrCallArguments(LuaValue arg1, LuaValue arg2, LuaValue arg3, LuaValue arg4)
            {
                _array = null;
                _span = default;
                _arg0 = arg1;
                _arg1 = arg2;
                _arg2 = arg3;
                _arg3 = arg4;
                _arg4 = default;
                _arg5 = default;
                _arg6 = default;
                _count = 4;
                _hasSpan = false;
            }

            internal ClrCallArguments(
                LuaValue arg1,
                LuaValue arg2,
                LuaValue arg3,
                LuaValue arg4,
                LuaValue arg5
            )
            {
                _array = null;
                _span = default;
                _arg0 = arg1;
                _arg1 = arg2;
                _arg2 = arg3;
                _arg3 = arg4;
                _arg4 = arg5;
                _arg5 = default;
                _arg6 = default;
                _count = 5;
                _hasSpan = false;
            }

            internal ClrCallArguments(
                LuaValue arg1,
                LuaValue arg2,
                LuaValue arg3,
                LuaValue arg4,
                LuaValue arg5,
                LuaValue arg6
            )
            {
                _array = null;
                _span = default;
                _arg0 = arg1;
                _arg1 = arg2;
                _arg2 = arg3;
                _arg3 = arg4;
                _arg4 = arg5;
                _arg5 = arg6;
                _arg6 = default;
                _count = 6;
                _hasSpan = false;
            }

            internal ClrCallArguments(
                LuaValue arg1,
                LuaValue arg2,
                LuaValue arg3,
                LuaValue arg4,
                LuaValue arg5,
                LuaValue arg6,
                LuaValue arg7
            )
            {
                _array = null;
                _span = default;
                _arg0 = arg1;
                _arg1 = arg2;
                _arg2 = arg3;
                _arg3 = arg4;
                _arg4 = arg5;
                _arg5 = arg6;
                _arg6 = arg7;
                _count = 7;
                _hasSpan = false;
            }

            internal int Count
            {
                get { return _count; }
            }

            internal LuaValue this[int index]
            {
                get
                {
                    LuaValue value;
                    if (_hasSpan)
                    {
                        value = _span[index];
                    }
                    else if (_array != null)
                    {
                        value = _array[index];
                    }
                    else
                    {
                        value = index switch
                        {
                            0 => _arg0,
                            1 => _arg1,
                            2 => _arg2,
                            3 => _arg3,
                            4 => _arg4,
                            5 => _arg5,
                            6 => _arg6,
                            _ => throw new ArgumentOutOfRangeException(nameof(index)),
                        };
                    }

                    return value;
                }
            }

            /// <summary>
            /// Creates the coroutine resume tuple, reusing array-backed caller arguments when available.
            /// </summary>
            internal LuaValue ToTuple()
            {
                if (_array != null)
                {
                    return LuaValue.NewTuple(_array);
                }

                if (_hasSpan)
                {
                    return CreateTupleFromSpan(_span);
                }

                switch (_count)
                {
                    case 0:
                        return LuaValue.EmptyTuple;
                    case 1:
                        return LuaValue.NewTuple(this[0]);
                    case 2:
                        return LuaValue.NewTuple(this[0], this[1]);
                    case 3:
                        return LuaValue.NewTuple(this[0], this[1], this[2]);
                    case 4:
                        return LuaValue.NewTuple(this[0], this[1], this[2], this[3]);
                    case 5:
                        return LuaValue.NewTuple(this[0], this[1], this[2], this[3], this[4]);
                    case 6:
#pragma warning disable NS1001 // Escaped tuple materialization remains allowed for coroutine resume and vararg tuple cases.
                        LuaValue[] fixedValues =
                        {
#pragma warning restore NS1001
                            this[0],
                            this[1],
                            this[2],
                            this[3],
                            this[4],
                            this[5],
                        };
                        return LuaValue.NewTuple(fixedValues);
                    case 7:
#pragma warning disable NS1001 // Escaped tuple materialization remains allowed for coroutine resume and vararg tuple cases.
                        LuaValue[] fixedSevenValues =
                        {
#pragma warning restore NS1001
                            this[0],
                            this[1],
                            this[2],
                            this[3],
                            this[4],
                            this[5],
                            this[6],
                        };
                        return LuaValue.NewTuple(fixedSevenValues);
                    default:
#pragma warning disable NS1001 // Escaped tuple materialization remains allowed for coroutine resume and vararg tuple cases.
                        LuaValue[] values = new LuaValue[_count];
#pragma warning restore NS1001
                        for (int i = 0; i < _count; i++)
                        {
                            values[i] = this[i];
                        }

                        return LuaValue.NewTuple(values);
                }
            }

            private static LuaValue CreateTupleFromSpan(ReadOnlySpan<LuaValue> values)
            {
                switch (values.Length)
                {
                    case 0:
                        return LuaValue.EmptyTuple;
                    case 1:
                        return LuaValue.NewTuple(values[0]);
                    case 2:
                        return LuaValue.NewTuple(values[0], values[1]);
                    case 3:
                        return LuaValue.NewTuple(values[0], values[1], values[2]);
                    case 4:
                        return LuaValue.NewTuple(values[0], values[1], values[2], values[3]);
                    case 5:
                        return LuaValue.NewTuple(
                            values[0],
                            values[1],
                            values[2],
                            values[3],
                            values[4]
                        );
                }

#pragma warning disable NS1001 // Escaped tuple materialization remains allowed for caller-owned spans with more than five values.
                LuaValue[] copiedValues = new LuaValue[values.Length];
#pragma warning restore NS1001
                values.CopyTo(copiedValues);

                return LuaValue.NewTuple(copiedValues);
            }
        }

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
        public LuaValue Call(LuaValue function, LuaValue[] args)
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

        internal Processor ActiveProcessor
        {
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

            bool isOutermostEntry = SynchronousEntryDepth == 0;
            EnterSynchronousEntry();
            bool entered = false;
            try
            {
                EnterProcessor(ref entered);
                ThrowPendingResumeAbort();

                IDisposable stopwatch = _script.PerformanceStats.StartStopwatch(
                    Diagnostics.PerformanceCounter.Execution
                );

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
                    return CopyBorrowedTupleIfNeeded(ProcessingLoop(entryPointAddress));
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
            catch (InterpreterException ex) when (isOutermostEntry)
            {
                ex.AppendCompatibilityContext(_script);
                throw;
            }
            finally
            {
                try
                {
                    if (entered)
                    {
                        LeaveProcessor();
                    }
                }
                finally
                {
                    LeaveSynchronousEntry();
                }
            }
        }

        /// <summary>
        /// Invokes the specified function with caller-owned contiguous arguments.
        /// </summary>
        /// <param name="function">Function to invoke.</param>
        /// <param name="args">Arguments to pass.</param>
        /// <returns>The return tuple.</returns>
        public LuaValue Call(LuaValue function, ReadOnlySpan<LuaValue> args)
        {
            return CallCore(function, args);
        }

        /// <summary>
        /// Invokes the specified function with one argument.
        /// </summary>
        public LuaValue Call(LuaValue function, LuaValue arg)
        {
            return CallCore(function, MemoryMarshal.CreateReadOnlySpan(ref arg, 1));
        }

        /// <summary>
        /// Invokes the specified function with two arguments.
        /// </summary>
        public LuaValue Call(LuaValue function, LuaValue arg1, LuaValue arg2)
        {
            CallArguments2 args = new(arg1, arg2);
            return CallCore(function, MemoryMarshal.CreateReadOnlySpan(ref args._arg0, 2));
        }

        /// <summary>
        /// Invokes the specified function with three arguments.
        /// </summary>
        public LuaValue Call(LuaValue function, LuaValue arg1, LuaValue arg2, LuaValue arg3)
        {
            CallArguments3 args = new(arg1, arg2, arg3);
            return CallCore(function, MemoryMarshal.CreateReadOnlySpan(ref args._arg0, 3));
        }

        /// <summary>
        /// Invokes the specified function with four arguments.
        /// </summary>
        public LuaValue Call(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4
        )
        {
            CallArguments4 args = new(arg1, arg2, arg3, arg4);
            return CallCore(function, MemoryMarshal.CreateReadOnlySpan(ref args._arg0, 4));
        }

        /// <summary>
        /// Invokes the specified function with five arguments.
        /// </summary>
        public LuaValue Call(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5
        )
        {
            CallArguments5 args = new(arg1, arg2, arg3, arg4, arg5);
            return CallCore(function, MemoryMarshal.CreateReadOnlySpan(ref args._arg0, 5));
        }

        /// <summary>
        /// Invokes the specified function with six arguments.
        /// </summary>
        public LuaValue Call(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6
        )
        {
            CallArguments6 args = new(arg1, arg2, arg3, arg4, arg5, arg6);
            return CallCore(function, MemoryMarshal.CreateReadOnlySpan(ref args._arg0, 6));
        }

        /// <summary>
        /// Invokes the specified function with seven arguments.
        /// </summary>
        public LuaValue Call(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6,
            LuaValue arg7
        )
        {
            CallArguments7 args = new(arg1, arg2, arg3, arg4, arg5, arg6, arg7);
            return CallCore(function, MemoryMarshal.CreateReadOnlySpan(ref args._arg0, 7));
        }

        internal LuaValue CallLibraryFunction(
            LuaValue function,
            LuaValue first,
            LuaValue second,
            LuaValue third,
            LuaValue fourth,
            int count
        )
        {
            CallArguments4 args = new(first, second, third, fourth);
            ReadOnlySpan<LuaValue> span = MemoryMarshal.CreateReadOnlySpan(ref args._arg0, count);
            using (ActiveProcessor.EnterLibraryCallBoundary())
            {
                return CallCore(function, span, reuseInstructionBudget: true);
            }
        }

        /// <summary>
        /// Enters a synchronous CLR-to-Lua boundary, enforcing the reference-compatible
        /// C-stack ceiling so deep callback re-entry raises a catchable Lua error instead of
        /// exhausting the host stack.
        /// </summary>
        private static void EnterSynchronousEntry()
        {
            int limit = ErrorHandlerSlotInUse
                ? MaxSynchronousEntryDepth + ErrorHandlerCallbackReserve
                : MaxSynchronousEntryDepth;
            if (SynchronousEntryDepth >= limit)
            {
                throw ScriptRuntimeException.CStackOverflow();
            }

            SynchronousEntryDepth++;
        }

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

        private LuaValue CallCore(
            LuaValue function,
            ReadOnlySpan<LuaValue> args,
            SourceRef callingSource = null,
            bool reuseInstructionBudget = false
        )
        {
            Processor active = ActiveProcessor;
            if (active != this)
            {
                return active.CallCore(function, args, callingSource, reuseInstructionBudget);
            }

            bool isOutermostEntry = SynchronousEntryDepth == 0;
            EnterSynchronousEntry();
            bool entered = false;
            try
            {
                EnterProcessor(ref entered);
                ThrowPendingResumeAbort();

                IDisposable stopwatch = _script.PerformanceStats.StartStopwatch(
                    Diagnostics.PerformanceCounter.Execution
                );

                bool previousCanYield = _canYield;
                _canYield = false;

                try
                {
                    int entrypoint = PushClrToScriptStackFrame(
                        CallStackItemFlagsPresets.CallEntryPoint,
                        function,
                        args
                    );
                    if (callingSource != null)
                    {
                        _executionStack.Peek().CallingSourceRef = callingSource;
                    }
                    return CopyBorrowedTupleIfNeeded(
                        ProcessingLoop(entrypoint, reuseInstructionBudget)
                    );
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
                    && !reuseInstructionBudget
                )
            {
                _pendingResumeAbort = selfCloseException;
                throw;
            }
            catch (InterpreterException ex) when (isOutermostEntry)
            {
                ex.AppendCompatibilityContext(_script);
                throw;
            }
            finally
            {
                try
                {
                    if (entered)
                    {
                        LeaveProcessor();
                    }
                }
                finally
                {
                    LeaveSynchronousEntry();
                }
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
            LuaValue function,
            ReadOnlySpan<LuaValue> args
        )
        {
            return PushClrToScriptStackFrameCore(Flags, hasFunction: true, function, args);
        }

        /// <summary>
        /// Pushes a CLR-to-script frame when the function is already at the top of the value stack.
        /// </summary>
        private int PushClrToScriptStackFrame(CallStackItemFlags Flags, ReadOnlySpan<LuaValue> args)
        {
            return PushClrToScriptStackFrameCore(Flags, hasFunction: false, LuaValue.Nil, args);
        }

        private int PushClrToScriptStackFrameCore(
            CallStackItemFlags Flags,
            bool hasFunction,
            LuaValue function,
            ReadOnlySpan<LuaValue> args
        )
        {
            // This entry setup runs outside the instruction loop's unwind, so a stack overflow thrown here
            // must leave the value stack pristine: a CLR pcall/xpcall target can catch the error, after which
            // orphaned slots would be popped in place of real call args and corrupt later execution.
            // RentCallFrame() checks the execution-stack ceiling before renting, so nothing is ever rented on
            // the overflow path; only the value slots pushed below need rolling back.
            int valueStackBaseline = _valueStack.Count;
            try
            {
                if (!hasFunction)
                {
                    function = _valueStack.Peek();
                }
                else
                {
                    _valueStack.Push(function); // func val
                }

                int argCount = PushAdjustedArguments(args);

                CallStackItem frame = RentCallFrame();
                frame.BasePointer = _valueStack.Count - argCount - 1;
                frame.ArgumentCount = argCount;
                frame.DebugEntryPoint = function.Function.EntryPointByteCodeLocation;
                frame.ReturnAddress = -1;
                frame.ClosureScope = function.Function.ClosureContext;
                frame.Function = function;
                frame.CallingSourceRef = SourceRef.GetClrLocation();
                frame.Flags = Flags | ConsumeCallEntryOrigin();
                _executionStack.Push(frame);

                return function.Function.EntryPointByteCodeLocation;
            }
            catch (ScriptRuntimeException)
            {
                _valueStack.CropAtCount(valueStackBaseline);
                _valueStack.ClearDeadRange();
                throw;
            }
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

        private int PushClrToScriptStackFrame(CallStackItemFlags Flags, in ClrCallArguments args)
        {
            int valueStackBaseline = _valueStack.Count;
            try
            {
                LuaValue function = _valueStack.Peek();
                int argCount = PushAdjustedArguments(args);

                CallStackItem frame = RentCallFrame();
                frame.BasePointer = _valueStack.Count - argCount - 1;
                frame.ArgumentCount = argCount;
                frame.DebugEntryPoint = function.Function.EntryPointByteCodeLocation;
                frame.ReturnAddress = -1;
                frame.ClosureScope = function.Function.ClosureContext;
                frame.Function = function;
                frame.CallingSourceRef = SourceRef.GetClrLocation();
                frame.Flags = Flags | ConsumeCallEntryOrigin();
                _executionStack.Push(frame);

                return function.Function.EntryPointByteCodeLocation;
            }
            catch (ScriptRuntimeException)
            {
                _valueStack.CropAtCount(valueStackBaseline);
                _valueStack.ClearDeadRange();
                throw;
            }
        }

        private int PushAdjustedArguments(in ClrCallArguments args)
        {
            int count = args.Count;
            if (count == 0)
            {
                return 0;
            }

            for (int i = 0; i < count - 1; i++)
            {
                _valueStack.Push(args[i].ToScalar());
            }

            return PushAdjustedTrailingValue(args[count - 1], count - 1);
        }

        private int PushAdjustedArguments(ReadOnlySpan<LuaValue> args)
        {
            int count = args.Length;
            if (count == 0)
            {
                return 0;
            }

            for (int i = 0; i < count - 1; i++)
            {
                _valueStack.Push(args[i].ToScalar());
            }

            return PushAdjustedTrailingValue(args[count - 1], count - 1);
        }

        private int PushAdjustedTrailingValue(LuaValue value, int pushedCount)
        {
            if (value.Type == DataType.Void)
            {
                return pushedCount;
            }

            if (value.Type != DataType.Tuple)
            {
                _valueStack.Push(value.ToScalar());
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

            return PushAdjustedTrailingValue(tuple[tupleLength - 1], pushedCount);
        }

        private int _owningThreadId = -1;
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
        private void LeaveProcessor()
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
                if (outermostLeave && _parent == null)
                {
                    // The VM crops dead temporaries on every call return without clearing them.
                    // Release the whole dead region once per outermost execution so references
                    // cannot outlive the host call.
                    _valueStack.ClearDeadRange();
                    if (_valueStack.Count == 0)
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

                // A host debugger can re-enter from SignalExecutionEnded after _executionNesting
                // reached zero, so the cache and thread ownership follow their own entry count
                // and are released only by the last leave.
                _callFrameCacheHolds -= 1;
                if (_callFrameCacheHolds == 0)
                {
                    ReleaseCallFrameCache();
                    Volatile.Write(ref _owningThreadId, -1);
                }
            }
        }

        /// <summary>
        /// Gets whether the calling thread may access this processor's stacks. Unguarded host
        /// entry paths use this best-effort check to avoid writing a processor another thread owns.
        /// </summary>
        internal bool IsOwnedByCurrentThread()
        {
            int owner = Volatile.Read(ref _owningThreadId);
            return owner != -1 && owner == GetThreadId();
        }

        /// <summary>
        /// Gets the managed thread identifier, returning 1 when the runtime does not expose thread IDs.
        /// </summary>
        private static int GetThreadId()
        {
#if ENABLE_DOTNET || NETFX_CORE
            return 1;
#else
            return Environment.CurrentManagedThreadId;
#endif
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
            int previousOwner = -1;

            try { }
            finally
            {
                if (_script.Options.CheckThreadAccess)
                {
                    // Atomically claim ownership from the unowned state (-1 -> threadId).
                    previousOwner = Interlocked.CompareExchange(ref _owningThreadId, threadId, -1);
                }
                else
                {
                    _owningThreadId = threadId;
                }

                if (previousOwner == -1 || previousOwner == threadId)
                {
                    if (_callFrameCacheHolds == 0)
                    {
                        AcquireCallFrameCache();
                    }

                    _callFrameCacheHolds += 1;
                    _executionNesting += 1;
                    if (_parent != null)
                    {
                        _parent._coroutinesStack.Add(this);
                    }

                    entered = true;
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
