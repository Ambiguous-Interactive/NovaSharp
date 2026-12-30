#define EmitDebug_OPS

namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Runtime.CompilerServices;
    using global::NovaSharp;
    using Cysharp.Text;
    using Debugging;
    using Execution.Scopes;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;

    /// <summary>
    /// Provides the fluent API the parser uses to emit NovaSharp VM instructions for a compiled script.
    /// </summary>
    /// <remarks>
    /// Each method appends an <see cref="Instruction"/> configured for the Lua construct being compiled.
    /// The resulting buffer is consumed by <see cref="Processor"/> during execution.
    /// </remarks>
    internal class ByteCode : RefIdObject
    {
        /// <summary>
        /// Gets the ordered instruction storage produced for the chunk.
        /// </summary>
        public InstructionStore Code { get; } = new();

        /// <summary>
        /// Gets the script that owns this bytecode buffer.
        /// </summary>
        public Script Script { get; private set; }
        private readonly List<SourceRef> _sourceRefStack = new();
        private SourceRef _currentSourceRef;

        /// <summary>
        /// Tracks active loop constructs while emitting so <c>break</c> statements can resolve jump sites.
        /// </summary>
        internal LoopTracker LoopTracker { get; } = new();

        /// <summary>
        /// Initializes the bytecode builder for the given script.
        /// </summary>
        /// <param name="script">Script that hosts the emitted code.</param>
        public ByteCode(Script script)
        {
            Script = script;
        }

        /// <summary>
        /// Enters the specified source reference, returning a guard that automatically pops the reference.
        /// </summary>
        /// <param name="sref">Source being compiled.</param>
        /// <returns>A disposable guard.</returns>
        public SourceCodeStackGuard EnterSource(SourceRef sref)
        {
            return new SourceCodeStackGuard(sref, this);
        }

        /// <summary>
        /// Restores the previous source reference when a compile-time source scope exits.
        /// </summary>
        public readonly struct SourceCodeStackGuard : IDisposable
        {
            private readonly ByteCode _bc;

            /// <summary>
            /// Initializes the guard and pushes the supplied source reference on the stack.
            /// </summary>
            public SourceCodeStackGuard(SourceRef sref, ByteCode bc)
            {
                _bc = bc;
                _bc.PushSourceRef(sref);
            }

            /// <summary>
            /// Pops the source reference recorded by the guard.
            /// </summary>
            public void Dispose()
            {
                _bc.PopSourceRef();
            }
        }

        /// <summary>
        /// Pushes a source reference so the next instructions inherit its file/line info.
        /// </summary>
        public void PushSourceRef(SourceRef sref)
        {
            _sourceRefStack.Add(sref);
            _currentSourceRef = sref;
        }

        /// <summary>
        /// Pops the most recent source reference, restoring the previous one (if any).
        /// </summary>
        public void PopSourceRef()
        {
            _sourceRefStack.RemoveAt(_sourceRefStack.Count - 1);
            _currentSourceRef = (_sourceRefStack.Count > 0) ? _sourceRefStack[^1] : null;
        }

#if (!PCL) && ((!UNITY_5) || UNITY_STANDALONE) && (!(NETFX_CORE))
        /// <summary>
        /// Dumps the current instruction stream to disk for debugging purposes.
        /// </summary>
        /// <param name="file">Destination file path.</param>
        public void Dump(string file)
        {
            using Utf16ValueStringBuilder sb = ZStringBuilder.Create();

            for (int i = 0; i < Code.Count; i++)
            {
                if (Code[i].OpCode == OpCode.Debug)
                {
                    sb.Append("    ");
                    sb.Append(GetInstructionText(i));
                    sb.Append('\n');
                }
                else
                {
                    sb.Append(i.ToString("X8", CultureInfo.InvariantCulture));
                    sb.Append("  ");
                    sb.Append(GetInstructionText(i));
                    sb.Append('\n');
                }
            }

            File.WriteAllText(file, sb.ToString());
        }
#endif

        /// <summary>
        /// Gets the instruction index where the next emission will land. Useful for jump patching.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetJumpPointForNextInstruction()
        {
            return Code.Count;
        }

        /// <summary>
        /// Gets the index of the last emitted instruction.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetJumpPointForLastInstruction()
        {
            return Code.Count - 1;
        }

        /// <summary>
        /// Gets the most recently appended instruction.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public InstructionRef GetLastInstruction()
        {
            return new InstructionRef(this, Code.Count - 1);
        }

        /// <summary>
        /// Gets a copy of the instruction at the specified index.
        /// </summary>
        internal Instruction GetInstruction(int index)
        {
            if ((uint)index >= (uint)Code.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return Code[index];
        }

        /// <summary>
        /// Sets the primary numeric operand of the instruction at the specified index.
        /// </summary>
        internal void SetNumVal(int index, int value)
        {
            Code.GetReference(index).NumVal = value;
        }

        /// <summary>
        /// Sets the secondary numeric operand of the instruction at the specified index.
        /// </summary>
        internal void SetNumVal2(int index, int value)
        {
            Code.GetReference(index).NumVal2 = value;
        }

        /// <summary>
        /// Sets the symbol list operand of the instruction at the specified index.
        /// </summary>
        internal void SetSymbolList(int index, SymbolRef[] value)
        {
            Code.GetReference(index).SymbolList = value;
        }

        /// <summary>
        /// Sets the source reference of the instruction at the specified index.
        /// </summary>
        internal void SetSourceCodeRef(int index, SourceRef value)
        {
            Code.GetReference(index).SourceCodeRef = value;
        }

        /// <summary>
        /// Gets the literal operand carried by the instruction at the specified index.
        /// </summary>
        internal LuaValue GetInstructionValue(int index)
        {
            return Code.GetValue(index);
        }

        /// <summary>
        /// Gets the precomputed string hash for the instruction's literal operand, or <c>-1</c>.
        /// </summary>
        internal int GetInstructionStringKeyHash(int index)
        {
            Instruction instruction = GetInstruction(index);

            if (!instruction.HasValue || !IsIndexingOpCode(instruction.OpCode))
            {
                return -1;
            }

            LuaValue value = Code.GetValue(index);

            if (value.Type != DataType.String)
            {
                return -1;
            }

            return IsReadIndexOpCode(instruction.OpCode)
                ? instruction.NumVal2
                : TableStorage.ComputeStringHash(value.String);
        }

        private static bool IsReadIndexOpCode(OpCode opCode)
        {
            return opCode is OpCode.Index or OpCode.IndexN or OpCode.IndexL;
        }

        private static bool IsIndexingOpCode(OpCode opCode)
        {
            return opCode
                is OpCode.Index
                    or OpCode.IndexN
                    or OpCode.IndexL
                    or OpCode.IndexSet
                    or OpCode.IndexSetN
                    or OpCode.IndexSetL;
        }

        /// <summary>
        /// Renders an instruction, including its literal operand, for dumps and debuggers.
        /// </summary>
        internal string GetInstructionText(int index)
        {
            Instruction instruction = GetInstruction(index);
            return instruction.HasValue
                ? instruction.ToString(Code.GetValue(index))
                : instruction.ToString();
        }

        /// <summary>
        /// Writes the instruction at the specified index to the binary chunk format.
        /// </summary>
        internal void WriteInstructionBinary(
            BinaryWriter wr,
            int index,
            int baseAddress,
            Dictionary<SymbolRef, int> symbolMap
        )
        {
            Instruction instruction = GetInstruction(index);
            instruction.WriteBinary(wr, baseAddress, symbolMap, Code.GetValue(index));
        }

        /// <summary>
        /// Reads one instruction from the binary chunk format and appends it to this chunk.
        /// </summary>
        /// <returns>The index of the appended instruction.</returns>
        internal int ReadInstructionBinary(
            BinaryReader rd,
            int baseAddress,
            Table envTable,
            SymbolRef[] deserializedSymbols,
            SourceRef chunkRef
        )
        {
            Instruction instruction = Instruction.ReadBinary(
                chunkRef,
                rd,
                baseAddress,
                envTable,
                deserializedSymbols,
                out LuaValue value,
                out bool hasValue
            );
            return AppendDeserializedInstruction(in instruction, hasValue, value);
        }

        /// <summary>
        /// Appends an already parsed instruction and its literal operand to the executable stream.
        /// </summary>
        internal int AppendDeserializedInstruction(
            in Instruction instruction,
            bool hasValue,
            LuaValue value
        )
        {
            ref Instruction slot = ref Code.Append(instruction.SourceCodeRef);
            slot = instruction;

            if (hasValue)
            {
                slot.ValueIndex = Code.AddValue(value);

                if (IsReadIndexOpCode(instruction.OpCode) && value.Type == DataType.String)
                {
                    slot.NumVal2 = TableStorage.ComputeStringHash(value.String);
                }
            }

            return Code.Count - 1;
        }

        /// <summary>
        /// Appends an instruction and returns a stable handle for later patching.
        /// </summary>
        private InstructionRef AppendInstruction(
            OpCode opCode,
            int numVal = 0,
            int numVal2 = 0,
            string name = null,
            SymbolRef symbol = null,
            SymbolRef[] symbolList = null,
            LuaValue value = default,
            bool hasValue = false
        )
        {
            ref Instruction instruction = ref Code.Append(_currentSourceRef);
            instruction.OpCode = opCode;
            instruction.NumVal = numVal;
            instruction.NumVal2 = numVal2;
            instruction.Name = name;
            instruction.Symbol = symbol;
            instruction.SymbolList = symbolList;

            if (hasValue)
            {
                instruction.ValueIndex = Code.AddValue(value);

                if (IsReadIndexOpCode(opCode) && value.Type == DataType.String)
                {
                    instruction.NumVal2 = TableStorage.ComputeStringHash(value.String);
                }
            }

            return new InstructionRef(this, Code.Count - 1);
        }

        /// <summary>
        /// Emits a no-op instruction, typically used for breakpoints or placeholders.
        /// </summary>
        /// <param name="comment">Friendly name rendered in disassembly.</param>
        public InstructionRef EmitNop(string comment)
        {
            return AppendInstruction(OpCode.Nop, name: comment);
        }

        /// <summary>
        /// Emits the invalid opcode for guard paths that should never execute.
        /// </summary>
        /// <param name="type">Reason the code path is invalid.</param>
        public InstructionRef EmitInvalid(string type)
        {
            return AppendInstruction(OpCode.Invalid, name: type);
        }

        /// <summary>
        /// Emits a pop instruction that removes the specified number of values from the stack.
        /// </summary>
        /// <param name="num">Values to pop.</param>
        public InstructionRef EmitPop(int num = 1)
        {
            return AppendInstruction(OpCode.Pop, numVal: num);
        }

        /// <summary>
        /// Emits a function call with the specified argument count.
        /// </summary>
        /// <param name="argCount">Argument count passed to the callee.</param>
        /// <param name="debugName">Name describing the call site for debugging.</param>
        public void EmitCall(int argCount, string debugName)
        {
            AppendInstruction(OpCode.Call, numVal: argCount, name: debugName);
        }

        /// <summary>
        /// Emits a method call that preserves the implicit <c>self</c> receiver.
        /// </summary>
        /// <param name="argCount">Argument count, including the receiver.</param>
        /// <param name="debugName">Name describing the call site.</param>
        public void EmitThisCall(int argCount, string debugName)
        {
            AppendInstruction(OpCode.ThisCall, numVal: argCount, name: debugName);
        }

        /// <summary>
        /// Emits a literal value (number/string/table/function/etc.).
        /// </summary>
        public InstructionRef EmitLiteral(LuaValue value)
        {
            return AppendInstruction(OpCode.Literal, value: value, hasValue: true);
        }

        /// <summary>
        /// Emits a jump instruction with the provided opcode and target.
        /// </summary>
        /// <param name="jumpOpCode">The conditional/unconditional jump opcode.</param>
        /// <param name="idx">Jump destination index.</param>
        /// <param name="optPar">Optional parameter (e.g., tuple size).</param>
        public InstructionRef EmitJump(OpCode jumpOpCode, int idx, int optPar = 0)
        {
            return AppendInstruction(jumpOpCode, numVal: idx, numVal2: optPar);
        }

        /// <summary>
        /// Emits a tuple construction instruction that aggregates multiple stack values.
        /// </summary>
        /// <param name="cnt">Number of values in the tuple.</param>
        public InstructionRef EmitMkTuple(int cnt)
        {
            return AppendInstruction(OpCode.MkTuple, numVal: cnt);
        }

        /// <summary>
        /// Emits a unary/binary operator opcode and applies the Lua boolean semantics when needed.
        /// </summary>
        /// <param name="opcode">Operator opcode.</param>
        public InstructionRef EmitOperator(OpCode opcode)
        {
            InstructionRef instruction = AppendInstruction(opcode);
            EmitOperatorCoercion(opcode);
            return instruction;
        }

        /// <summary>
        /// Emits a binary operator whose right operand is a numeric literal, combining the literal
        /// load and the operator into one instruction. The left operand has already been evaluated
        /// onto the value stack.
        /// </summary>
        /// <param name="opcode">Operator opcode performed with the literal operand.</param>
        /// <param name="value">Numeric literal operand.</param>
        public InstructionRef EmitBinaryLiteral(OpCode opcode, LuaValue value)
        {
            OpCode fusedOpcode;
            switch (opcode)
            {
                case OpCode.Add:
                    fusedOpcode = OpCode.AddLiteral;
                    break;
                case OpCode.Sub:
                    fusedOpcode = OpCode.SubLiteral;
                    break;
                case OpCode.Mul:
                    fusedOpcode = OpCode.MulLiteral;
                    break;
                case OpCode.Div:
                    fusedOpcode = OpCode.DivLiteral;
                    break;
                case OpCode.Mod:
                    fusedOpcode = OpCode.ModLiteral;
                    break;
                case OpCode.FloorDiv:
                    fusedOpcode = OpCode.FloorDivLiteral;
                    break;
                case OpCode.Power:
                    fusedOpcode = OpCode.PowerLiteral;
                    break;
                case OpCode.Eq:
                    fusedOpcode = OpCode.EqLiteral;
                    break;
                case OpCode.Less:
                    fusedOpcode = OpCode.LessLiteral;
                    break;
                case OpCode.LessEq:
                    fusedOpcode = OpCode.LessEqLiteral;
                    break;
                default:
                    throw new InternalErrorException(
                        "Unsupported binary literal operator {0}",
                        (int)opcode
                    );
            }

            InstructionRef instruction = AppendInstruction(
                fusedOpcode,
                value: value,
                hasValue: true
            );
            EmitOperatorCoercion(opcode);
            return instruction;
        }

        private void EmitOperatorCoercion(OpCode opcode)
        {
            if (opcode == OpCode.LessEq)
            {
                AppendInstruction(OpCode.CNot);
            }

            if (opcode == OpCode.Eq || opcode == OpCode.Less)
            {
                AppendInstruction(OpCode.ToBool);
            }
        }

        [Conditional("EmitDebug_OPS")]
        /// <summary>
        /// Emits a debug marker (only when EmitDebug_OPS is defined) that surfaces in disassembly.
        /// </summary>
        /// <param name="str">Debug description.</param>
        public void EmitDebug(string str)
        {
            AppendInstruction(OpCode.Debug, name: str.Substring(0, Math.Min(32, str.Length)));
        }

        /// <summary>
        /// Emits an <c>Enter</c> instruction that clears the block's slots (including nested
        /// blocks') and registers its to-be-closed variables. Nothing is emitted for a block that
        /// owns no slots: clearing it would have no effect and it cannot hold to-be-closed
        /// variables.
        /// </summary>
        public void EmitEnter(RuntimeScopeBlock runtimeScopeBlock)
        {
            if (runtimeScopeBlock.ToInclusive < runtimeScopeBlock.From)
            {
                return;
            }

            AppendInstruction(
                OpCode.Enter,
                numVal: runtimeScopeBlock.From,
                numVal2: runtimeScopeBlock.ToInclusive,
                symbolList: runtimeScopeBlock.ToBeClosed
            );
        }

        /// <summary>
        /// Emits a <c>Leave</c> instruction that closes the block's to-be-closed variables and
        /// clears its own slots when the block ends normally. Nothing is emitted for a block
        /// without locals of its own, whose nested blocks clear their own slots.
        /// </summary>
        public void EmitLeave(RuntimeScopeBlock runtimeScopeBlock)
        {
            if (runtimeScopeBlock.To < runtimeScopeBlock.From)
            {
                return;
            }

            AppendInstruction(
                OpCode.Leave,
                numVal: runtimeScopeBlock.From,
                numVal2: runtimeScopeBlock.To,
                symbolList: runtimeScopeBlock.ToBeClosed
            );
        }

        /// <summary>
        /// Emits an <c>Exit</c> instruction that closes and clears the block when <c>break</c> or
        /// <c>goto</c> leaves it. Nothing is emitted for a block that owns no slots.
        /// </summary>
        public void EmitExit(RuntimeScopeBlock runtimeScopeBlock)
        {
            if (runtimeScopeBlock.ToInclusive < runtimeScopeBlock.From)
            {
                return;
            }

            AppendInstruction(
                OpCode.Exit,
                numVal: runtimeScopeBlock.From,
                numVal2: runtimeScopeBlock.ToInclusive,
                symbolList: runtimeScopeBlock.ToBeClosed
            );
        }

        /// <summary>
        /// Emits a <c>Clean</c> instruction at a label that closes the to-be-closed locals
        /// declared after the label and clears the slots of the locals the label precedes and of
        /// nested blocks, so a backward <c>goto</c> re-enters them with fresh variables (Lua 5.4
        /// manual, §3.3.4). The block's to-be-closed slots after the label stay registered so the
        /// redeclared locals remain closed on normal scope exit. Nothing is emitted when there is
        /// nothing to clear.
        /// </summary>
        /// <param name="runtimeScopeBlock">The block declaring the label.</param>
        /// <param name="localsBeforeLabel">How many of the block's own locals precede the label.</param>
        public void EmitClean(RuntimeScopeBlock runtimeScopeBlock, int localsBeforeLabel)
        {
            int first = runtimeScopeBlock.From + localsBeforeLabel;
            int last = runtimeScopeBlock.ToInclusive;

            if (first > last)
            {
                return;
            }

            // ToBeClosed lists the block's own to-be-closed locals in declaration order, which is
            // also slot order. The VM closes the listed slots in reverse order at the jump.
            SymbolRef[] toBeClosed = runtimeScopeBlock.ToBeClosed;
            SymbolRef[] closers = Array.Empty<SymbolRef>();
            if (toBeClosed != null && toBeClosed.Length > 0)
            {
                int count = 0;
                for (int i = 0; i < toBeClosed.Length; i++)
                {
                    if (toBeClosed[i].IndexValue >= first)
                    {
                        count++;
                    }
                }

                if (count == toBeClosed.Length)
                {
                    closers = toBeClosed;
                }
                else if (count > 0)
                {
                    closers = new SymbolRef[count];
                    int target = 0;
                    for (int i = 0; i < toBeClosed.Length; i++)
                    {
                        if (toBeClosed[i].IndexValue >= first)
                        {
                            closers[target++] = toBeClosed[i];
                        }
                    }
                }
            }

            AppendInstruction(OpCode.Clean, numVal: first, numVal2: last, symbolList: closers);
        }

        /// <summary>
        /// Emits the closure op for the given upvalue list and jump target (function body).
        /// </summary>
        /// <param name="symbols">Captured symbols.</param>
        /// <param name="jmpnum">Index to the function body.</param>
        public InstructionRef EmitClosure(SymbolRef[] symbols, int jmpnum)
        {
            return AppendInstruction(OpCode.Closure, numVal: jmpnum, symbolList: symbols);
        }

        /// <summary>
        /// Emits the Args instruction to describe captured symbols or explicit arguments.
        /// </summary>
        public InstructionRef EmitArgs(params SymbolRef[] symbols)
        {
            return AppendInstruction(OpCode.Args, symbolList: symbols);
        }

        /// <summary>
        /// Emits a return opcode with the specified number of values.
        /// </summary>
        public InstructionRef EmitRet(int retvals)
        {
            return AppendInstruction(OpCode.Ret, numVal: retvals);
        }

        /// <summary>
        /// Emits the back edge of a numeric for loop (see <see cref="OpCode.ForLoop"/>).
        /// </summary>
        /// <param name="loopTop">Address of the loop scope's <c>Enter</c>, which the body's
        /// control-variable <c>StoreLcl</c> immediately follows.</param>
        /// <param name="controlVariable">The loop's control variable: the first local of the
        /// loop scope.</param>
        /// <param name="clearToInclusive">The last slot of the loop scope for the fused form, in
        /// which the instruction itself clears the scope between iterations; <c>-1</c> when
        /// explicit <c>Leave</c>/<c>Enter</c> instructions manage the scope.</param>
        public InstructionRef EmitForLoop(
            int loopTop,
            SymbolRef controlVariable,
            int clearToInclusive
        )
        {
            return AppendInstruction(
                OpCode.ForLoop,
                numVal: loopTop,
                numVal2: clearToInclusive,
                symbol: controlVariable
            );
        }

        /// <summary>
        /// Emits the loop-preparation opcode used by numeric for loops, after the limit, step,
        /// and index expressions have been pushed and converted to numbers.
        /// </summary>
        public InstructionRef EmitForPrep()
        {
            return AppendInstruction(OpCode.ForPrep);
        }

        /// <summary>
        /// Emits a new table allocation instruction.
        /// </summary>
        /// <param name="shared">Whether the table is shared with nested closures.</param>
        public InstructionRef EmitNewTable(bool shared)
        {
            return AppendInstruction(OpCode.NewTable, numVal: shared ? 1 : 0);
        }

        /// <summary>
        /// Emits the iteration preparation opcode for generic for loops.
        /// </summary>
        public InstructionRef EmitIterPrep()
        {
            return AppendInstruction(OpCode.IterPrep);
        }

        /// <summary>
        /// Emits the generic-for iterator call (<see cref="OpCode.IterCall"/>), the counterpart of
        /// reference Lua's <c>OP_TFORCALL</c>: it calls the prepared iterator function with the
        /// loop state and control value.
        /// </summary>
        /// <param name="debugName">Name describing the call site in diagnostics.</param>
        public void EmitIterCall(string debugName)
        {
            AppendInstruction(OpCode.IterCall, name: debugName);
        }

        /// <summary>
        /// Emits the generic-for result step (<see cref="OpCode.IterLoop"/>), the counterpart of
        /// reference Lua's <c>OP_TFORLOOP</c>. The caller patches <see cref="Instruction.NumVal"/>
        /// with the loop exit.
        /// </summary>
        /// <param name="variables">The loop's variables, in declaration order.</param>
        /// <returns>The emitted instruction.</returns>
        public InstructionRef EmitIterLoop(SymbolRef[] variables)
        {
            return AppendInstruction(OpCode.IterLoop, numVal: -1, symbolList: variables);
        }

        /// <summary>
        /// Emits a metadata instruction describing Lua-friendly names for runtime helpers.
        /// </summary>
        /// <param name="funcName">Name of the helper.</param>
        /// <param name="metaType">Metadata category.</param>
        public InstructionRef EmitMeta(string funcName, OpCodeMetadataType metaType)
        {
            return AppendInstruction(OpCode.Meta, numVal2: (int)metaType, name: funcName);
        }

        /// <summary>
        /// Emits a metadata instruction with an explicit Lua value payload.
        /// </summary>
        /// <param name="funcName">Name of the helper.</param>
        /// <param name="metaType">Metadata category.</param>
        /// <param name="value">Payload carried by the instruction.</param>
        public InstructionRef EmitMeta(string funcName, OpCodeMetadataType metaType, LuaValue value)
        {
            return AppendInstruction(
                OpCode.Meta,
                numVal2: (int)metaType,
                name: funcName,
                value: value,
                hasValue: true
            );
        }

        /// <summary>
        /// Emits the BeginFn opcode, supplying the debug symbols captured for the compiled function.
        /// </summary>
        /// <param name="stackFrame">Frame describing locals and to-be-closed vars.</param>
        public InstructionRef EmitBeginFn(RuntimeScopeFrame stackFrame)
        {
            return AppendInstruction(
                OpCode.BeginFn,
                numVal: stackFrame.Count,
                numVal2: stackFrame.ToFirstBlock,
                symbolList: stackFrame.DebugSymbols.ToArray()
            );
        }

        /// <summary>
        /// Emits a scalar marker indicating the stack holds exactly one value (normalizing tuples).
        /// </summary>
        public InstructionRef EmitScalar()
        {
            return AppendInstruction(OpCode.Scalar);
        }

        /// <summary>
        /// Emits the instructions necessary to load the specified symbol onto the stack.
        /// </summary>
        /// <param name="sym">Symbol to read.</param>
        /// <returns>Number of instructions emitted.</returns>
        /// <exception cref="InternalErrorException">Thrown when the symbol type is unknown.</exception>
        public int EmitLoad(SymbolRef sym)
        {
            switch (sym.Type)
            {
                case SymbolRefType.Global:
                    EmitLoad(sym.EnvironmentRef);
                    AppendInstruction(
                        OpCode.Index,
                        value: LuaValue.NewString(sym.NameValue),
                        hasValue: true
                    );
                    return 2;
                case SymbolRefType.Local:
                    AppendInstruction(OpCode.Local, symbol: sym);
                    return 1;
                case SymbolRefType.UpValue:
                    AppendInstruction(OpCode.UpValue, symbol: sym);
                    return 1;
                default:
                    throw new InternalErrorException("Unexpected symbol type : {0}", sym);
            }
        }

        /// <summary>
        /// Emits the instructions required to store a tuple value into the specified symbol.
        /// </summary>
        /// <param name="sym">Symbol to write.</param>
        /// <param name="stackofs">Stack offset where the tuple starts.</param>
        /// <param name="tupleidx">Index inside the tuple.</param>
        /// <returns>Number of instructions emitted.</returns>
        /// <summary>
        /// Emits a local store that consumes the single top stack value in the same instruction.
        /// </summary>
        /// <param name="sym">Local symbol receiving the value.</param>
        /// <param name="stackofs">Source stack offset; must be zero for the fused form.</param>
        /// <param name="tupleidx">Tuple element selector; must be zero for the fused form.</param>
        /// <returns>The number of stack slots consumed by the instruction.</returns>
        public int EmitStoreLocalAndPop(SymbolRef sym, int stackofs, int tupleidx)
        {
            if (stackofs != 0 || tupleidx != 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(stackofs),
                    "StoreLclPop only supports the top single-value stack slot."
                );
            }

            AppendInstruction(OpCode.StoreLclPop, numVal: stackofs, numVal2: tupleidx, symbol: sym);
            return 1;
        }

        public int EmitStore(SymbolRef sym, int stackofs, int tupleidx)
        {
            switch (sym.Type)
            {
                case SymbolRefType.Global:
                    EmitLoad(sym.EnvironmentRef);
                    AppendInstruction(
                        OpCode.IndexSet,
                        numVal: stackofs,
                        numVal2: tupleidx,
                        symbol: sym,
                        value: LuaValue.NewString(sym.NameValue),
                        hasValue: true
                    );
                    return 2;
                case SymbolRefType.Local:
                    AppendInstruction(
                        OpCode.StoreLcl,
                        numVal: stackofs,
                        numVal2: tupleidx,
                        symbol: sym
                    );
                    return 1;
                case SymbolRefType.UpValue:
                    AppendInstruction(
                        OpCode.StoreUpv,
                        numVal: stackofs,
                        numVal2: tupleidx,
                        symbol: sym
                    );
                    return 1;
                default:
                    throw new InternalErrorException("Unexpected symbol type : {0}", sym);
            }
        }

        /// <summary>
        /// Emits the table-initializer opcode for keyed-field writes.
        /// </summary>
        /// <param name="pendingPositions">
        /// Number of positional values held on the stack between the target table and the key/value
        /// pair being stored.
        /// </param>
        public InstructionRef EmitTblInitN(int pendingPositions)
        {
            if (pendingPositions < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(pendingPositions));
            }

            return AppendInstruction(OpCode.TblInitN, numVal: pendingPositions);
        }

        /// <summary>
        /// Emits the table-initializer opcode for array-style writes.
        /// </summary>
        /// <param name="lastpos">True when this is the final array fill, enabling tuple expansion.</param>
        /// <param name="pendingPositions">
        /// Number of positional values held on the stack for this batch. Values are written from
        /// the oldest pending slot upward.
        /// </param>
        public InstructionRef EmitTblInitI(bool lastpos, int pendingPositions)
        {
            if (pendingPositions <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(pendingPositions));
            }

            return AppendInstruction(
                OpCode.TblInitI,
                numVal: lastpos ? 1 : 0,
                numVal2: pendingPositions > 1 ? pendingPositions : 0
            );
        }

        /// <summary>
        /// Emits the appropriate index instruction depending on the access style (name / expr list / regular).
        /// </summary>
        /// <param name="isExpList">Whether the index was produced by an expression list.</param>
        /// <param name="baseName">Optional name of the base variable being indexed (for error messages).</param>
        public InstructionRef EmitIndex(bool isExpList = false, string baseName = null)
        {
            return EmitIndexCore(
                LuaValue.Nil,
                hasIndex: false,
                isNameIndex: false,
                isExpList,
                baseName
            );
        }

        /// <summary>
        /// Emits an index instruction with an explicit literal index operand.
        /// </summary>
        /// <param name="index">Literal index carried by the instruction.</param>
        /// <param name="isNameIndex">Whether the index is a string literal.</param>
        /// <param name="isExpList">Whether the index was produced by an expression list.</param>
        /// <param name="baseName">Optional name of the base variable being indexed.</param>
        public InstructionRef EmitIndex(
            LuaValue index,
            bool isNameIndex = false,
            bool isExpList = false,
            string baseName = null
        )
        {
            return EmitIndexCore(index, hasIndex: true, isNameIndex, isExpList, baseName);
        }

        /// <summary>
        /// Emits a named-field read whose base table is a local slot rather than a stack operand.
        /// </summary>
        /// <param name="baseSymbol">Local symbol holding the table.</param>
        /// <param name="name">Literal string field name.</param>
        /// <param name="baseName">Optional base variable description for error messages.</param>
        public InstructionRef EmitIndexLocalNamed(
            SymbolRef baseSymbol,
            LuaValue name,
            string baseName
        )
        {
            return AppendInstruction(
                OpCode.IndexN,
                name: baseName,
                symbol: baseSymbol,
                value: name,
                hasValue: true
            );
        }

        /// <summary>
        /// Emits a table read whose base and index operands are both local slots.
        /// </summary>
        /// <param name="baseSymbol">Local symbol holding the table.</param>
        /// <param name="indexSymbol">Local symbol holding the index.</param>
        /// <param name="baseName">Optional base variable description for error messages.</param>
        public InstructionRef EmitIndexLocalIndex(
            SymbolRef baseSymbol,
            SymbolRef indexSymbol,
            string baseName
        )
        {
            return AppendInstruction(
                OpCode.Index,
                numVal: indexSymbol.IndexValue + 1,
                name: baseName,
                symbol: baseSymbol
            );
        }

        private InstructionRef EmitIndexCore(
            LuaValue index,
            bool hasIndex,
            bool isNameIndex,
            bool isExpList,
            string baseName
        )
        {
            OpCode o;
            if (isNameIndex)
            {
                o = OpCode.IndexN;
            }
            else if (isExpList)
            {
                o = OpCode.IndexL;
            }
            else
            {
                o = OpCode.Index;
            }

            return AppendInstruction(o, name: baseName, value: index, hasValue: hasIndex);
        }

        /// <summary>
        /// Emits a single-target indexed write whose base and index are both local slots.
        /// The assigned value remains the only operand on the stack; the write reads both
        /// local slots when the store executes.
        /// </summary>
        /// <param name="baseSymbol">Local symbol holding the table.</param>
        /// <param name="indexSymbol">Local symbol holding the index.</param>
        /// <param name="baseName">Optional base variable description for error messages.</param>
        public InstructionRef EmitIndexSetLocalIndex(
            SymbolRef baseSymbol,
            SymbolRef indexSymbol,
            string baseName
        )
        {
            return AppendInstruction(
                OpCode.IndexSet,
                numVal: indexSymbol.IndexValue + 1,
                name: baseName,
                symbol: baseSymbol
            );
        }

        /// <summary>
        /// Emits the appropriate index set instruction for the access style.
        /// </summary>
        /// <param name="stackofs">Stack offset containing the table.</param>
        /// <param name="tupleidx">Index within the tuple source.</param>
        /// <param name="isExpList">Whether the index was produced by an expression list.</param>
        /// <param name="baseName">Optional name of the base variable being indexed (for error messages).</param>
        public InstructionRef EmitIndexSet(
            int stackofs,
            int tupleidx,
            bool isExpList = false,
            string baseName = null
        )
        {
            return EmitIndexSetCore(
                stackofs,
                tupleidx,
                LuaValue.Nil,
                hasIndex: false,
                isNameIndex: false,
                isExpList,
                baseName
            );
        }

        /// <summary>
        /// Emits an index-set instruction with an explicit literal index operand.
        /// </summary>
        /// <param name="stackofs">Stack offset containing the table.</param>
        /// <param name="tupleidx">Index within the tuple source.</param>
        /// <param name="index">Literal index carried by the instruction.</param>
        /// <param name="isNameIndex">Whether the index is a string literal.</param>
        /// <param name="isExpList">Whether the index was produced by an expression list.</param>
        /// <param name="baseName">Optional name of the base variable being indexed.</param>
        public InstructionRef EmitIndexSet(
            int stackofs,
            int tupleidx,
            LuaValue index,
            bool isNameIndex = false,
            bool isExpList = false,
            string baseName = null
        )
        {
            return EmitIndexSetCore(
                stackofs,
                tupleidx,
                index,
                hasIndex: true,
                isNameIndex,
                isExpList,
                baseName
            );
        }

        /// <summary>
        /// Emits a named-field write whose base table is a local slot rather than a stack operand.
        /// </summary>
        /// <param name="baseSymbol">Local symbol holding the table.</param>
        /// <param name="fieldName">Literal string field name.</param>
        /// <param name="stackofs">Stack offset containing the value being assigned.</param>
        /// <param name="tupleidx">Index within a multi-value source.</param>
        /// <param name="baseName">Optional base variable description for error messages.</param>
        public InstructionRef EmitIndexSetLocalNamed(
            SymbolRef baseSymbol,
            LuaValue fieldName,
            int stackofs,
            int tupleidx,
            string baseName
        )
        {
            return AppendInstruction(
                OpCode.IndexSetN,
                numVal: stackofs,
                numVal2: tupleidx,
                name: baseName,
                symbol: baseSymbol,
                value: fieldName,
                hasValue: true
            );
        }

        private InstructionRef EmitIndexSetCore(
            int stackofs,
            int tupleidx,
            LuaValue index,
            bool hasIndex,
            bool isNameIndex,
            bool isExpList,
            string baseName
        )
        {
            OpCode o;
            if (isNameIndex)
            {
                o = OpCode.IndexSetN;
            }
            else if (isExpList)
            {
                o = OpCode.IndexSetL;
            }
            else
            {
                o = OpCode.IndexSet;
            }

            return AppendInstruction(
                o,
                numVal: stackofs,
                numVal2: tupleidx,
                name: baseName,
                value: index,
                hasValue: hasIndex
            );
        }

        /// <summary>
        /// Emits a copy instruction that duplicates the top n stack slots (used by vararg propagation).
        /// </summary>
        /// <param name="numval">Number of values to copy.</param>
        public InstructionRef EmitCopy(int numval)
        {
            return AppendInstruction(OpCode.Copy, numVal: numval);
        }

        /// <summary>
        /// Emits a swap instruction that exchanges two stack slots.
        /// </summary>
        /// <param name="p1">First stack index.</param>
        /// <param name="p2">Second stack index.</param>
        public InstructionRef EmitSwap(int p1, int p2)
        {
            return AppendInstruction(OpCode.Swap, numVal: p1, numVal2: p2);
        }
    }
}
