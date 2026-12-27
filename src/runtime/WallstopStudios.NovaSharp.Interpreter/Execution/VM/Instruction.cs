namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using global::NovaSharp;
    using Cysharp.Text;
    using Debugging;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;

    /// <summary>
    /// Represents a single NovaSharp VM instruction with its operands and source reference.
    /// </summary>
    /// <remarks>
    /// Instructions are stored as values in <see cref="InstructionStore"/>. Literal operands live
    /// in the chunk's constant storage and are addressed by <see cref="ValueIndex"/>, which keeps
    /// the common instruction at 48 bytes instead of the 88-byte object used before the constant
    /// pool. Name, symbol list, and source references stay inline because they are shared with the
    /// parser and debugger and do not duplicate payload.
    /// </remarks>
    internal struct Instruction
    {
        private OpCode _opCode;
        private int _numVal;
        private int _numVal2;
        private int _valueIndex;
        private SymbolRef _symbol;
        private SymbolRef[] _symbolList;
        private string _name;
        private SourceRef _sourceCodeRef;

        /// <summary>
        /// Gets or sets the operation code executed by the VM for this instruction.
        /// </summary>
        internal OpCode OpCode
        {
            readonly get { return _opCode; }
            set { _opCode = value; }
        }

        /// <summary>
        /// Gets or sets the primary numeric operand (register index, jump target, etc.).
        /// </summary>
        internal int NumVal
        {
            readonly get { return _numVal; }
            set { _numVal = value; }
        }

        /// <summary>
        /// Gets or sets the secondary numeric operand used by opcodes that require two integers.
        /// </summary>
        internal int NumVal2
        {
            readonly get { return _numVal2; }
            set { _numVal2 = value; }
        }

        /// <summary>
        /// Gets or sets the index into the chunk's constant storage, or <c>-1</c> when this
        /// instruction carries no literal operand. Nil is a valid operand, so this must remain
        /// independent of the value.
        /// </summary>
        internal int ValueIndex
        {
            readonly get { return _valueIndex; }
            set { _valueIndex = value; }
        }

        /// <summary>
        /// Gets or sets the primary symbol operand referenced by the instruction.
        /// </summary>
        internal SymbolRef Symbol
        {
            readonly get { return _symbol; }
            set { _symbol = value; }
        }

        /// <summary>
        /// Gets or sets the ordered list of symbol operands consumed by multi-symbol opcodes.
        /// </summary>
        internal SymbolRef[] SymbolList
        {
            readonly get { return _symbolList; }
            set { _symbolList = value; }
        }

        /// <summary>
        /// Gets or sets the textual operand (function name, local name, etc.).
        /// </summary>
        internal string Name
        {
            readonly get { return _name; }
            set { _name = value; }
        }

        /// <summary>
        /// Gets or sets the Lua source reference associated with this instruction.
        /// </summary>
        internal SourceRef SourceCodeRef
        {
            readonly get { return _sourceCodeRef; }
            set { _sourceCodeRef = value; }
        }

        /// <summary>
        /// Initializes an instruction bound to the specified source reference.
        /// </summary>
        internal Instruction(SourceRef sourceRef)
        {
            _opCode = default;
            _numVal = 0;
            _numVal2 = 0;
            _valueIndex = -1;
            _symbol = null;
            _symbolList = null;
            _name = null;
            _sourceCodeRef = sourceRef;
        }

        /// <summary>
        /// Gets whether this instruction carries a value operand.
        /// </summary>
        internal bool HasValue => _valueIndex >= 0;

        /// <summary>
        /// Returns a human-readable representation of the instruction for dumps/disassembly.
        /// </summary>
        public override string ToString()
        {
            return ToString(LuaValue.Nil, includeValue: false);
        }

        /// <summary>
        /// Returns a human-readable representation that includes the supplied literal operand.
        /// </summary>
        internal string ToString(LuaValue value)
        {
            return ToString(value, includeValue: true);
        }

        private string ToString(LuaValue value, bool includeValue)
        {
            string opCodeStr = OpCodeStrings.GetUpperName(OpCode);
            int usage = (int)OpCode.GetFieldUsage();

            if (usage == 0)
            {
                return opCodeStr;
            }

            using Utf16ValueStringBuilder sb = ZStringBuilder.Create();
            sb.Append(opCodeStr);
            int padding = 10 - opCodeStr.Length;
            sb.Append(' ', padding > 0 ? padding : 1);

            if (
                (OpCode == OpCode.Meta)
                || (
                    (usage & ((int)InstructionFieldUsagePresets.NumValAsCodeAddress))
                    == (int)InstructionFieldUsagePresets.NumValAsCodeAddress
                )
            )
            {
                sb.Append(' ');
                sb.Append(NumVal.ToString("X8", CultureInfo.InvariantCulture));
            }
            else if ((usage & ((int)InstructionFieldUsage.NumVal)) != 0)
            {
                sb.Append(' ');
                sb.Append(NumVal.ToString(CultureInfo.InvariantCulture));
            }

            if ((usage & ((int)InstructionFieldUsage.NumVal2)) != 0)
            {
                sb.Append(' ');
                sb.Append(NumVal2.ToString(CultureInfo.InvariantCulture));
            }

            if ((usage & ((int)InstructionFieldUsage.Name)) != 0)
            {
                sb.Append(' ');
                sb.Append(Name);
            }

            if ((usage & ((int)InstructionFieldUsage.Value)) != 0 && HasValue)
            {
                if (includeValue)
                {
                    sb.Append(' ');
                    sb.Append(PurifyFromNewLines(value));
                }
                else
                {
                    sb.Append(" <value>");
                }
            }

            if (((usage & ((int)InstructionFieldUsage.Symbol)) != 0) && Symbol != null)
            {
                sb.Append(' ');
                sb.Append(Symbol.ToString());
            }

            if (((usage & ((int)InstructionFieldUsage.SymbolList)) != 0) && (SymbolList != null))
            {
                sb.Append(' ');
                for (int i = 0; i < SymbolList.Length; i++)
                {
                    if (i > 0)
                    {
                        sb.Append(',');
                    }
                    sb.Append(SymbolList[i].ToString());
                }
            }

            return sb.ToString();
        }

        private static string PurifyFromNewLines(LuaValue value)
        {
            string str = value.ToRawString();

            // Short-circuit: check if any replacement is needed
            if (
                str.IndexOf('\n', StringComparison.Ordinal) < 0
                && str.IndexOf('\r', StringComparison.Ordinal) < 0
            )
            {
                return str;
            }

            // Use ZString for single-pass replacement
            using Utf16ValueStringBuilder sb = ZStringBuilder.CreateNested();
            foreach (char c in str)
            {
                sb.Append(c == '\n' || c == '\r' ? ' ' : c);
            }
            return sb.ToString();
        }

        /// <summary>
        /// Writes the instruction to the binary chunk format.
        /// </summary>
        /// <param name="wr">Destination writer.</param>
        /// <param name="baseAddress">Base instruction pointer used for relative jumps.</param>
        /// <param name="symbolMap">Map linking symbols to indices.</param>
        /// <param name="value">Literal operand carried by this instruction.</param>
        internal void WriteBinary(
            BinaryWriter wr,
            int baseAddress,
            Dictionary<SymbolRef, int> symbolMap,
            LuaValue value
        )
        {
            wr.Write((byte)OpCode);

            int usage = (int)OpCode.GetFieldUsage();

            if (
                (usage & ((int)InstructionFieldUsagePresets.NumValAsCodeAddress))
                == (int)InstructionFieldUsagePresets.NumValAsCodeAddress
            )
            {
                wr.Write(NumVal - baseAddress);
            }
            else if ((usage & ((int)InstructionFieldUsage.NumVal)) != 0)
            {
                wr.Write(NumVal);
            }

            if ((usage & ((int)InstructionFieldUsage.NumVal2)) != 0)
            {
                wr.Write(NumVal2);
            }

            if ((usage & ((int)InstructionFieldUsage.Name)) != 0)
            {
                wr.Write(Name ?? "");
            }

            if ((usage & ((int)InstructionFieldUsage.Value)) != 0)
            {
                DumpValue(wr, HasValue, value);
            }

            if ((usage & ((int)InstructionFieldUsage.Symbol)) != 0)
            {
                WriteSymbol(wr, Symbol, symbolMap);
            }

            if ((usage & ((int)InstructionFieldUsage.SymbolList)) != 0)
            {
                wr.Write(SymbolList.Length);
                for (int i = 0; i < SymbolList.Length; i++)
                {
                    WriteSymbol(wr, SymbolList[i], symbolMap);
                }
            }
        }

        private static void WriteSymbol(
            BinaryWriter wr,
            SymbolRef symbolRef,
            Dictionary<SymbolRef, int> symbolMap
        )
        {
            int id = (symbolRef == null) ? -1 : symbolMap[symbolRef];
            wr.Write(id);
        }

        private static SymbolRef ReadSymbol(BinaryReader rd, SymbolRef[] deserializedSymbols)
        {
            int id = rd.ReadInt32();

            if (id == -1)
            {
                return null;
            }

            if (id < -1 || deserializedSymbols == null || id >= deserializedSymbols.Length)
            {
                throw new ArgumentException(
                    ZString.Concat("Invalid NovaSharp chunk: invalid symbol reference ", id)
                );
            }

            return deserializedSymbols[id];
        }

        /// <summary>
        /// Reads a binary chunk instruction and reconstructs metadata required by the VM.
        /// </summary>
        /// <param name="chunkRef">Source reference of the chunk.</param>
        /// <param name="rd">Binary reader.</param>
        /// <param name="baseAddress">Base instruction pointer.</param>
        /// <param name="envTable">Environment used for tables inside dumps.</param>
        /// <param name="deserializedSymbols">Previously deserialized symbol table.</param>
        /// <param name="value">Literal operand read from the chunk, or nil when absent.</param>
        /// <param name="hasValue">Whether the chunk encoded a literal operand.</param>
        /// <returns>The reconstructed instruction.</returns>
        internal static Instruction ReadBinary(
            SourceRef chunkRef,
            BinaryReader rd,
            int baseAddress,
            Table envTable,
            SymbolRef[] deserializedSymbols,
            out LuaValue value,
            out bool hasValue
        )
        {
            OpCode opCode = (OpCode)rd.ReadByte();
            if (opCode == OpCode.Invalid)
            {
                throw new ArgumentException(
                    ZString.Concat("Invalid NovaSharp chunk: invalid opcode ", (int)opCode)
                );
            }

            int usage;
            try
            {
                usage = (int)opCode.GetFieldUsage();
            }
            catch (NotImplementedException)
            {
                throw new ArgumentException(
                    ZString.Concat("Invalid NovaSharp chunk: invalid opcode ", (int)opCode)
                );
            }

            Instruction that = new(chunkRef) { OpCode = opCode };

            if (
                (usage & ((int)InstructionFieldUsagePresets.NumValAsCodeAddress))
                == (int)InstructionFieldUsagePresets.NumValAsCodeAddress
            )
            {
                int relativeAddress = rd.ReadInt32();
                long target = (long)baseAddress + relativeAddress;
                if (target < int.MinValue || target > int.MaxValue)
                {
                    throw new ArgumentException("Invalid NovaSharp chunk: code address overflow");
                }

                that.NumVal = (int)target;
            }
            else if ((usage & ((int)InstructionFieldUsage.NumVal)) != 0)
            {
                that.NumVal = rd.ReadInt32();
            }

            if ((usage & ((int)InstructionFieldUsage.NumVal2)) != 0)
            {
                that.NumVal2 = rd.ReadInt32();
            }

            if ((usage & ((int)InstructionFieldUsage.Name)) != 0)
            {
                that.Name = rd.ReadString();
            }

            hasValue = false;
            value = LuaValue.Nil;

            if ((usage & ((int)InstructionFieldUsage.Value)) != 0)
            {
                hasValue = TryReadValue(rd, envTable, out value);
            }

            if ((usage & ((int)InstructionFieldUsage.Symbol)) != 0)
            {
                that.Symbol = ReadSymbol(rd, deserializedSymbols);
            }

            if ((usage & ((int)InstructionFieldUsage.SymbolList)) != 0)
            {
                int len = rd.ReadInt32();
                if (len < 0)
                {
                    throw new ArgumentException(
                        ZString.Concat("Invalid NovaSharp chunk: invalid symbol list length ", len)
                    );
                }

                List<SymbolRef> symbols = new(Math.Min(len, 64));

                for (int i = 0; i < len; i++)
                {
                    symbols.Add(ReadSymbol(rd, deserializedSymbols));
                }

                that.SymbolList = symbols.ToArray();
            }

            return that;
        }

        private static bool TryReadValue(BinaryReader rd, Table envTable, out LuaValue value)
        {
            bool isMissing = !ReadCanonicalBoolean(rd);

            if (isMissing)
            {
                value = LuaValue.Nil;
                return false;
            }

            DataType dt = (DataType)rd.ReadByte();

            switch (dt)
            {
                case DataType.Nil:
                    value = LuaValue.Nil;
                    break;
                case DataType.Void:
                    value = LuaValue.Void;
                    break;
                case DataType.Boolean:
                    value = LuaValue.FromBoolean(ReadCanonicalBoolean(rd));
                    break;
                case DataType.Number:
                    // Read the integer/float subtype flag (0 = integer, 1 = float)
                    byte numSubtype = rd.ReadByte();
                    if (numSubtype == 0)
                    {
                        // Integer subtype - read as Int64 to preserve full precision
                        value = LuaValue.FromInteger(rd.ReadInt64());
                    }
                    else if (numSubtype == 1)
                    {
                        // Float subtype - read as double
                        value = LuaValue.FromFloat(rd.ReadDouble());
                    }
                    else
                    {
                        throw new ArgumentException(
                            ZString.Concat(
                                "Invalid NovaSharp chunk: invalid number subtype ",
                                numSubtype
                            )
                        );
                    }
                    break;
                case DataType.String:
                    value = LuaValue.NewString(rd.ReadString());
                    break;
                case DataType.Table:
                    value = LuaValue.NewTable(envTable);
                    break;
                default:
                    throw new ArgumentException(
                        ZString.Concat("Invalid NovaSharp chunk: invalid literal type ", (int)dt)
                    );
            }

            return true;
        }

        private static bool ReadCanonicalBoolean(BinaryReader rd)
        {
            byte value = rd.ReadByte();
            if (value > 1)
            {
                throw new ArgumentException(
                    ZString.Concat("Invalid NovaSharp chunk: invalid boolean ", value)
                );
            }

            return value == 1;
        }

        private static void DumpValue(BinaryWriter wr, bool hasValue, LuaValue value)
        {
            if (!hasValue)
            {
                wr.Write(false);
                return;
            }

            wr.Write(true);
            wr.Write((byte)value.Type);

            switch (value.Type)
            {
                case DataType.Nil:
                case DataType.Void:
                case DataType.Table:
                    break;
                case DataType.Boolean:
                    wr.Write(value.Boolean);
                    break;
                case DataType.Number:
                    // Write integer/float subtype flag and appropriate value type
                    // to preserve Lua 5.3+ integer vs float distinction
                    if (value.LuaNumber.IsInteger)
                    {
                        wr.Write((byte)0); // Integer subtype flag
                        wr.Write(value.LuaNumber.AsInteger);
                    }
                    else
                    {
                        wr.Write((byte)1); // Float subtype flag
                        wr.Write(value.LuaNumber.AsFloat);
                    }
                    break;
                case DataType.String:
                    wr.Write(value.String);
                    break;
                default:
                    throw new NotSupportedException(
                        ZString.Concat("Unsupported type in chunk dump : ", value.Type)
                    );
            }
        }

        /// <summary>
        /// Extracts the symbol operands referenced by the instruction (if any).
        /// </summary>
        /// <param name="symbolList">List operand, if present.</param>
        /// <param name="symbol">Single symbol operand, if present.</param>
        internal void GetSymbolReferences(out SymbolRef[] symbolList, out SymbolRef symbol)
        {
            int usage = (int)OpCode.GetFieldUsage();

            symbol = null;
            symbolList = null;

            if ((usage & ((int)InstructionFieldUsage.Symbol)) != 0)
            {
                symbol = Symbol;
            }

            if ((usage & ((int)InstructionFieldUsage.SymbolList)) != 0)
            {
                symbolList = SymbolList;
            }
        }
    }

    /// <summary>
    /// A stable handle to an instruction emitted into a <see cref="ByteCode"/> chunk.
    /// </summary>
    internal readonly struct InstructionRef
    {
        private readonly ByteCode _byteCode;

        /// <summary>
        /// Initializes a handle for the instruction at <paramref name="index"/>.
        /// </summary>
        internal InstructionRef(ByteCode byteCode, int index)
        {
            _byteCode = byteCode;
            Index = index;
        }

        /// <summary>
        /// Gets the instruction index inside the owning chunk.
        /// </summary>
        internal int Index { get; }

        /// <summary>
        /// Gets whether this handle refers to an emitted instruction.
        /// </summary>
        internal bool IsValid => _byteCode != null && Index >= 0;

        /// <summary>
        /// Gets the instruction opcode.
        /// </summary>
        internal OpCode OpCode => _byteCode.GetInstruction(Index).OpCode;

        /// <summary>
        /// Gets or sets the primary numeric operand.
        /// </summary>
        internal int NumVal
        {
            get { return _byteCode.GetInstruction(Index).NumVal; }
            set { _byteCode.SetNumVal(Index, value); }
        }

        /// <summary>
        /// Gets or sets the secondary numeric operand.
        /// </summary>
        internal int NumVal2
        {
            get { return _byteCode.GetInstruction(Index).NumVal2; }
            set { _byteCode.SetNumVal2(Index, value); }
        }

        /// <summary>
        /// Gets the textual operand.
        /// </summary>
        internal string Name => _byteCode.GetInstruction(Index).Name;

        /// <summary>
        /// Gets the primary symbol operand.
        /// </summary>
        internal SymbolRef Symbol => _byteCode.GetInstruction(Index).Symbol;

        /// <summary>
        /// Gets or sets the symbol list operand.
        /// </summary>
        internal SymbolRef[] SymbolList
        {
            get { return _byteCode.GetInstruction(Index).SymbolList; }
            set { _byteCode.SetSymbolList(Index, value); }
        }

        /// <summary>
        /// Gets or sets the source reference.
        /// </summary>
        internal SourceRef SourceCodeRef
        {
            get { return _byteCode.GetInstruction(Index).SourceCodeRef; }
            set { _byteCode.SetSourceCodeRef(Index, value); }
        }

        /// <summary>
        /// Gets the literal operand, or nil when the instruction has none.
        /// </summary>
        internal LuaValue Value => _byteCode.GetInstructionValue(Index);

        /// <summary>
        /// Gets whether the instruction carries a literal operand.
        /// </summary>
        internal bool HasValue => _byteCode.GetInstruction(Index).HasValue;
    }
}
