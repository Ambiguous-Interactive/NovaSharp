namespace WallstopStudios.NovaSharp.Interpreter.Execution.VM
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using global::NovaSharp;
    using Cysharp.Text;
    using Debugging;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Infrastructure.IO;

    /// <content>
    /// Provides chunk dump/undump helpers for persisting bytecode.
    /// </content>
    internal sealed partial class Processor
    {
        private const ulong DumpChunkMagic = 0x1A0D234E4F4F4D1D;

        private struct DeserializedInstruction
        {
            internal Instruction _instruction;
            internal LuaValue _value;
            internal bool _hasValue;
        }

        /// <summary>
        /// Dump format version. Version history:
        /// - 0x150: Original format (all numbers as double, loses integer subtype)
        /// - 0x151: LuaNumber format (preserves integer vs float subtype for Lua 5.3+ semantics)
        /// - 0x152: Fused loop instructions (ForLoop replaces Incr + JFor; IterCall and IterLoop
        ///   replace ExpTuple, Call, StoreLcl, Pop, Local, IterUpd, and JNil in generic for)
        /// - 0x153: Table-constructor batches encode pending positional stack depth in TblInitN
        ///   and batch size in TblInitI
        /// - 0x154: Chunk header records the resolved Lua compatibility version
        /// - 0x155: Clean instructions carry the to-be-closed locals declared after the label
        /// - 0x156: Index/IndexSetN instructions can carry a local base symbol; Index also carries
        ///   a local index slot
        /// - 0x157: single-target IndexSet writes can carry local base and index symbols
        /// </summary>
        private const int DumpChunkVersion = 0x157;

        /// <summary>
        /// Determines whether the provided stream contains a NovaSharp chunk header.
        /// </summary>
        /// <param name="stream">Stream to inspect (position is restored).</param>
        /// <returns><c>true</c> if the header matches; otherwise, <c>false</c>.</returns>
        internal static bool IsDumpStream(Stream stream)
        {
            if (!stream.CanSeek)
            {
                return false;
            }

            long originalPosition = stream.Position;
            try
            {
                using BinaryReader br = new(stream, Encoding.UTF8, leaveOpen: true);
                ulong magic = br.ReadUInt64();
                return magic == DumpChunkMagic;
            }
            catch (EndOfStreamException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
            finally
            {
                stream.Seek(originalPosition, SeekOrigin.Begin);
            }
        }

        /// <summary>
        /// Writes the bytecode for the current chunk to the provided stream.
        /// </summary>
        /// <param name="stream">Destination stream.</param>
        /// <param name="baseAddress">Instruction pointer to start dumping from.</param>
        /// <param name="hasUpValues">Whether the function being dumped captures upvalues.</param>
        /// <returns>The instruction pointer immediately after the dumped chunk.</returns>
        /// <exception cref="ArgumentException">Thrown when <paramref name="baseAddress"/> does not point to a Meta instruction.</exception>
        internal int Dump(Stream stream, int baseAddress, bool hasUpValues)
        {
            using BinDumpBinaryWriter bw = new(stream, Encoding.UTF8);
            Dictionary<SymbolRef, int> symbolMap = new();

            if (!TryFindMeta(ref baseAddress, out Instruction meta))
            {
                throw new ArgumentException("Invalid base address for dump.", nameof(baseAddress));
            }

            bw.Write(DumpChunkMagic);
            bw.Write(DumpChunkVersion);
            bw.Write((byte)LuaVersionDefaults.Resolve(_script.CompatibilityVersion));
            bw.Write(hasUpValues);
            bw.Write(meta.NumVal);

            for (int i = 0; i <= meta.NumVal; i++)
            {
                _rootChunk
                    .Code[baseAddress + i]
                    .GetSymbolReferences(out SymbolRef[] symbolList, out SymbolRef symbol);

                if (symbol != null)
                {
                    AddSymbolToMap(symbolMap, symbol);
                }

                if (symbolList != null)
                {
                    foreach (SymbolRef s in symbolList)
                    {
                        AddSymbolToMap(symbolMap, s);
                    }
                }
            }

            foreach (SymbolRef sr in symbolMap.Keys.ToArray())
            {
                if (sr.EnvironmentRef != null)
                {
                    AddSymbolToMap(symbolMap, sr.EnvironmentRef);
                }
            }

            SymbolRef[] allSymbols = new SymbolRef[symbolMap.Count];

            foreach (KeyValuePair<SymbolRef, int> pair in symbolMap)
            {
                allSymbols[pair.Value] = pair.Key;
            }

            bw.Write(symbolMap.Count);

            foreach (SymbolRef sym in allSymbols)
            {
                sym.WriteBinary(bw);
            }

            foreach (SymbolRef sym in allSymbols)
            {
                sym.WriteBinaryEnv(bw, symbolMap);
            }

            for (int i = 0; i <= meta.NumVal; i++)
            {
                _rootChunk.WriteInstructionBinary(bw, baseAddress + i, baseAddress, symbolMap);
            }

            return meta.NumVal + baseAddress + 1;
        }

        /// <summary>
        /// Adds the specified symbol to the serialization map when not already present.
        /// </summary>
        private static void AddSymbolToMap(Dictionary<SymbolRef, int> symbolMap, SymbolRef s)
        {
            symbolMap.TryAdd(s, symbolMap.Count);
        }

        /// <summary>
        /// Reads a chunk from the provided stream and appends it to the processor's bytecode buffer.
        /// </summary>
        /// <param name="stream">Source stream.</param>
        /// <param name="sourceId">Identifier for the source, used in <see cref="SourceRef"/>.</param>
        /// <param name="envTable">Environment table used to recreate table literals.</param>
        /// <param name="hasUpValues">Outputs whether the chunk declares upvalues.</param>
        /// <param name="requireExactEnd">
        /// Whether the stream must end immediately after the serialized chunk.
        /// </param>
        /// <returns>The base address where the chunk was inserted.</returns>
        /// <exception cref="ArgumentException">Thrown when the header is invalid or the version mismatches.</exception>
        internal int Undump(
            Stream stream,
            int sourceId,
            Table envTable,
            out bool hasUpValues,
            bool requireExactEnd = false
        )
        {
            int baseAddress = _rootChunk.Code.Count;
            SourceRef sourceRef = new(sourceId, 0, 0, 0, 0, false);

            try
            {
                using BinDumpBinaryReader br = new(stream, Encoding.UTF8);
                ulong headerMark = br.ReadUInt64();

                if (headerMark != DumpChunkMagic)
                {
                    throw new ArgumentException("Not a NovaSharp chunk");
                }

                int version = br.ReadInt32();

                if (version != DumpChunkVersion)
                {
                    using Utf16ValueStringBuilder sb = ZStringBuilder.Create();
                    sb.Append("Invalid version: ");
                    sb.Append(version);
                    sb.Append(", NovaSharp supports version ");
                    sb.Append(DumpChunkVersion);
                    throw new ArgumentException(sb.ToString());
                }

                byte chunkLuaVersion = br.ReadByte();
                byte expectedLuaVersion = (byte)
                    LuaVersionDefaults.Resolve(_script.CompatibilityVersion);
                if (chunkLuaVersion != expectedLuaVersion)
                {
                    using Utf16ValueStringBuilder sb = ZStringBuilder.Create();
                    sb.Append("Invalid Lua version: ");
                    sb.Append(chunkLuaVersion);
                    sb.Append(", expected ");
                    sb.Append(expectedLuaVersion);
                    throw new ArgumentException(sb.ToString());
                }

                hasUpValues = ReadCanonicalBoolean(br);

                int len = br.ReadInt32();
                int numSymbs = br.ReadInt32();

                if (len < 0 || len == int.MaxValue)
                {
                    throw new ArgumentException(
                        ZString.Concat("Invalid NovaSharp chunk: invalid instruction count ", len)
                    );
                }

                if (numSymbs < 0)
                {
                    throw new ArgumentException(
                        ZString.Concat("Invalid NovaSharp chunk: invalid symbol count ", numSymbs)
                    );
                }

                // Do not bound counts by Stream.Length: limited-platform handoff streams report
                // only the currently buffered extent, not the full remaining input. Small initial
                // capacities keep corrupt counts from allocating ahead of actual stream data.
                List<SymbolRef> symbolList = new(Math.Min(numSymbs, 256));

                for (int i = 0; i < numSymbs; i++)
                {
                    symbolList.Add(SymbolRef.ReadBinary(br));
                }

                SymbolRef[] allSymbs = symbolList.ToArray();

                for (int i = 0; i < allSymbs.Length; i++)
                {
                    allSymbs[i].ReadBinaryEnv(br, allSymbs);
                }

                int instructionCount = len + 1;
                List<DeserializedInstruction> pending = new(Math.Min(instructionCount, 2048));

                for (int i = 0; i < instructionCount; i++)
                {
                    Instruction instruction = Instruction.ReadBinary(
                        sourceRef,
                        br,
                        baseAddress,
                        envTable,
                        allSymbs,
                        out LuaValue value,
                        out bool hasValue
                    );
                    pending.Add(
                        new DeserializedInstruction
                        {
                            _instruction = instruction,
                            _value = value,
                            _hasValue = hasValue,
                        }
                    );
                }

                ValidatePendingInstructions(pending, baseAddress, len, hasUpValues);

                if (requireExactEnd)
                {
                    if (!stream.CanSeek)
                    {
                        throw new ArgumentException(
                            "Invalid NovaSharp chunk: cannot verify end of chunk"
                        );
                    }

                    if (stream.Position != stream.Length)
                    {
                        throw new ArgumentException("Invalid NovaSharp chunk: trailing bytes");
                    }
                }

                for (int i = 0; i < pending.Count; i++)
                {
                    DeserializedInstruction entry = pending[i];
                    _rootChunk.AppendDeserializedInstruction(
                        in entry._instruction,
                        entry._hasValue,
                        entry._value
                    );
                }

                return baseAddress;
            }
            catch (EndOfStreamException ex)
            {
                throw new ArgumentException("Truncated NovaSharp chunk.", ex);
            }
            catch (IOException ex)
            {
                throw new ArgumentException(
                    ZString.Concat("Invalid NovaSharp chunk: ", ex.Message),
                    ex
                );
            }
        }

        private static bool ReadCanonicalBoolean(BinDumpBinaryReader reader)
        {
            byte value = reader.ReadByte();
            if (value > 1)
            {
                throw new ArgumentException(
                    ZString.Concat("Invalid NovaSharp chunk: invalid boolean ", value)
                );
            }

            return value == 1;
        }

        private static void ValidatePendingInstructions(
            List<DeserializedInstruction> pending,
            int baseAddress,
            int expectedLength,
            bool hasUpValues
        )
        {
            Instruction rootMeta = pending[0]._instruction;
            if (rootMeta.OpCode != OpCode.Meta)
            {
                throw new ArgumentException("Invalid NovaSharp chunk: missing function metadata");
            }

            if (rootMeta.NumVal != expectedLength)
            {
                throw new ArgumentException(
                    "Invalid NovaSharp chunk: function metadata length mismatch"
                );
            }

            int count = pending.Count;
            int[] metaEnds = new int[count];
            int[] localCounts = new int[count];
            int[] upvalueCounts = new int[count];
            for (int i = 0; i < count; i++)
            {
                metaEnds[i] = -1;
            }

            for (int i = 0; i < count; i++)
            {
                Instruction instruction = pending[i]._instruction;
                if (instruction.OpCode == OpCode.BeginFn)
                {
                    if (i == 0 || pending[i - 1]._instruction.OpCode != OpCode.Meta)
                    {
                        throw new ArgumentException(
                            "Invalid NovaSharp chunk: BeginFn without preceding Meta"
                        );
                    }

                    continue;
                }

                if (instruction.OpCode != OpCode.Meta)
                {
                    continue;
                }

                if (instruction.NumVal < 0 || instruction.NumVal > count - 1 - i)
                {
                    throw new ArgumentException(
                        "Invalid NovaSharp chunk: invalid function metadata range"
                    );
                }

                if (i + 1 >= count || pending[i + 1]._instruction.OpCode != OpCode.BeginFn)
                {
                    throw new ArgumentException(
                        "Invalid NovaSharp chunk: function metadata missing BeginFn"
                    );
                }

                Instruction beginFn = pending[i + 1]._instruction;
                int localCount = beginFn.NumVal;
                if (
                    localCount < 0
                    || beginFn.SymbolList == null
                    || localCount != beginFn.SymbolList.Length
                )
                {
                    throw new ArgumentException(
                        "Invalid NovaSharp chunk: invalid function local count"
                    );
                }

                metaEnds[i] = i + instruction.NumVal;
                localCounts[i] = localCount;
            }

            Dictionary<int, int> closureUpvalueCounts = new();
            long endAddress = (long)baseAddress + count;
            for (int i = 0; i < count; i++)
            {
                Instruction instruction = pending[i]._instruction;
                int usage = (int)instruction.OpCode.GetFieldUsage();
                switch (instruction.OpCode)
                {
                    case OpCode.Literal:
                        if (!pending[i]._hasValue)
                        {
                            throw new ArgumentException(
                                "Invalid NovaSharp chunk: Literal instruction requires a value"
                            );
                        }

                        break;
                    case OpCode.AddLiteral:
                    case OpCode.SubLiteral:
                    case OpCode.MulLiteral:
                    case OpCode.DivLiteral:
                    case OpCode.ModLiteral:
                    case OpCode.FloorDivLiteral:
                    case OpCode.PowerLiteral:
                    case OpCode.EqLiteral:
                    case OpCode.LessLiteral:
                    case OpCode.LessEqLiteral:
                        if (!pending[i]._hasValue)
                        {
                            throw new ArgumentException(
                                "Invalid NovaSharp chunk: fused literal operator requires a value"
                            );
                        }

                        break;
                    case OpCode.Local:
                    case OpCode.StoreLcl:
                    case OpCode.ForLoop:
                        ValidateRequiredSymbol(instruction, SymbolRefType.Local);
                        break;
                    case OpCode.StoreLclPop:
                        ValidateRequiredSymbol(instruction, SymbolRefType.Local);
                        if (instruction.NumVal != 0 || instruction.NumVal2 != 0)
                        {
                            throw new ArgumentException(
                                "Invalid NovaSharp chunk: invalid StoreLclPop stack operand"
                            );
                        }

                        break;
                    case OpCode.UpValue:
                    case OpCode.StoreUpv:
                        ValidateRequiredSymbol(instruction, SymbolRefType.UpValue);
                        break;
                }

                if ((usage & (int)InstructionFieldUsage.SymbolList) != 0)
                {
                    SymbolRef[] symbols = instruction.SymbolList;
                    if (symbols == null)
                    {
                        throw new ArgumentException(
                            "Invalid NovaSharp chunk: missing symbol list operand"
                        );
                    }

                    for (int symbolIndex = 0; symbolIndex < symbols.Length; symbolIndex++)
                    {
                        if (symbols[symbolIndex] == null)
                        {
                            throw new ArgumentException(
                                "Invalid NovaSharp chunk: missing symbol list entry"
                            );
                        }

                        SymbolRefType symbolType = symbols[symbolIndex].SymbolType;
                        if (instruction.OpCode == OpCode.Closure)
                        {
                            if (
                                symbolType != SymbolRefType.Local
                                && symbolType != SymbolRefType.UpValue
                            )
                            {
                                throw new ArgumentException(
                                    "Invalid NovaSharp chunk: invalid closure capture symbol"
                                );
                            }
                        }
                        else if (symbolType != SymbolRefType.Local)
                        {
                            throw new ArgumentException(
                                "Invalid NovaSharp chunk: invalid symbol list entry type"
                            );
                        }
                    }
                }

                if (instruction.OpCode == OpCode.Closure)
                {
                    long target = instruction.NumVal;
                    if (target < baseAddress || target >= endAddress)
                    {
                        throw new ArgumentException(
                            "Invalid NovaSharp chunk: code address out of range"
                        );
                    }

                    int targetIndex = (int)(target - baseAddress);
                    if (metaEnds[targetIndex] < 0 || targetIndex == 0)
                    {
                        throw new ArgumentException(
                            "Invalid NovaSharp chunk: closure target is not a function entry"
                        );
                    }

                    int captureCount = instruction.SymbolList.Length;
                    if (
                        closureUpvalueCounts.TryGetValue(targetIndex, out int existingCount)
                        && existingCount != captureCount
                    )
                    {
                        throw new ArgumentException(
                            "Invalid NovaSharp chunk: inconsistent closure capture count"
                        );
                    }

                    closureUpvalueCounts[targetIndex] = captureCount;
                }

                if ((usage & (int)InstructionFieldUsage.NumValAsCodeAddressBit) == 0)
                {
                    continue;
                }

                long targetAddress = instruction.NumVal;
                if (targetAddress < baseAddress || targetAddress >= endAddress)
                {
                    throw new ArgumentException(
                        "Invalid NovaSharp chunk: code address out of range"
                    );
                }
            }

            for (int i = 0; i < count; i++)
            {
                if (metaEnds[i] < 0)
                {
                    continue;
                }

                if (i == 0)
                {
                    // Script.Dump only permits root chunks with the single _ENV upvalue (or none);
                    // nested functions derive their capture counts from their Closure instructions.
                    upvalueCounts[i] = hasUpValues ? 1 : 0;
                }
                else if (closureUpvalueCounts.TryGetValue(i, out int upvalueCount))
                {
                    upvalueCounts[i] = upvalueCount;
                }
                else
                {
                    throw new ArgumentException(
                        "Invalid NovaSharp chunk: function metadata has no closure"
                    );
                }
            }

            List<int> activeFunctions = new();
            int[] instructionOwners = new int[count];
            for (int i = 0; i < count; i++)
            {
                while (activeFunctions.Count > 0)
                {
                    int activeIndex = activeFunctions[activeFunctions.Count - 1];
                    if (i <= metaEnds[activeIndex])
                    {
                        break;
                    }

                    activeFunctions.RemoveAt(activeFunctions.Count - 1);
                }

                if (metaEnds[i] >= 0)
                {
                    if (
                        activeFunctions.Count > 0
                        && metaEnds[i] > metaEnds[activeFunctions[activeFunctions.Count - 1]]
                    )
                    {
                        throw new ArgumentException(
                            "Invalid NovaSharp chunk: function metadata range overlap"
                        );
                    }

                    activeFunctions.Add(i);
                }

                if (activeFunctions.Count == 0)
                {
                    throw new ArgumentException(
                        "Invalid NovaSharp chunk: instruction outside function metadata"
                    );
                }

                int owner = activeFunctions[activeFunctions.Count - 1];
                instructionOwners[i] = owner;
                Instruction instruction = pending[i]._instruction;
                int ownerLocalCount = localCounts[owner];
                switch (instruction.OpCode)
                {
                    case OpCode.Clean:
                        ValidateInclusiveLocalRange(
                            instruction.NumVal,
                            instruction.NumVal2,
                            ownerLocalCount
                        );
                        ValidateCleanSymbols(instruction);
                        break;
                    case OpCode.Enter:
                    case OpCode.Exit:
                        ValidateInclusiveLocalRange(
                            instruction.NumVal,
                            instruction.NumVal2,
                            ownerLocalCount
                        );
                        break;
                    case OpCode.Leave:
                        ValidateExclusiveEndLocalRange(
                            instruction.NumVal,
                            instruction.NumVal2,
                            ownerLocalCount
                        );
                        break;
                    case OpCode.ForLoop:
                        if (
                            instruction.NumVal2 >= 0
                            && (
                                instruction.Symbol == null
                                || instruction.NumVal2 < instruction.Symbol.IndexValue
                                || instruction.NumVal2 >= ownerLocalCount
                            )
                        )
                        {
                            throw new ArgumentException(
                                "Invalid NovaSharp chunk: invalid local range"
                            );
                        }

                        break;
                    case OpCode.Index:
                        if (instruction.Symbol != null)
                        {
                            ValidateRequiredSymbol(instruction, SymbolRefType.Local);
                            if (
                                pending[i]._hasValue
                                || instruction.NumVal <= 0
                                || instruction.NumVal > ownerLocalCount
                            )
                            {
                                throw new ArgumentException(
                                    "Invalid NovaSharp chunk: invalid indexed local operand"
                                );
                            }
                        }

                        break;
                    case OpCode.IndexSet:
                        if (instruction.Symbol != null)
                        {
                            if (instruction.Symbol.Type == SymbolRefType.Local)
                            {
                                ValidateRequiredSymbol(instruction, SymbolRefType.Local);
                                if (
                                    pending[i]._hasValue
                                    || instruction.NumVal <= 0
                                    || instruction.NumVal > ownerLocalCount
                                    || instruction.NumVal2 != 0
                                )
                                {
                                    throw new ArgumentException(
                                        "Invalid NovaSharp chunk: invalid fused local index write"
                                    );
                                }
                            }
                            else if (
                                !pending[i]._hasValue
                                || instruction.Symbol.Type != SymbolRefType.Global
                            )
                            {
                                throw new ArgumentException(
                                    "Invalid NovaSharp chunk: invalid fused local index write"
                                );
                            }
                        }

                        break;
                    case OpCode.IndexN:
                    case OpCode.IndexSetN:
                        if (instruction.Symbol != null)
                        {
                            ValidateRequiredSymbol(instruction, SymbolRefType.Local);
                            if (!pending[i]._hasValue || pending[i]._value.Type != DataType.String)
                            {
                                throw new ArgumentException(
                                    "Invalid NovaSharp chunk: fused named operation requires a string field"
                                );
                            }
                        }

                        break;
                }

                ValidateSymbol(instruction.Symbol, ownerLocalCount, upvalueCounts[owner]);
                if (instruction.SymbolList != null)
                {
                    for (
                        int symbolIndex = 0;
                        symbolIndex < instruction.SymbolList.Length;
                        symbolIndex++
                    )
                    {
                        ValidateSymbol(
                            instruction.SymbolList[symbolIndex],
                            localCounts[owner],
                            upvalueCounts[owner]
                        );
                    }
                }
            }

            for (int i = 0; i < count; i++)
            {
                if (metaEnds[i] < 0)
                {
                    continue;
                }

                int endIndex = metaEnds[i];
                if (pending[endIndex]._instruction.OpCode != OpCode.Ret)
                {
                    throw new ArgumentException(
                        "Invalid NovaSharp chunk: function does not end with Ret"
                    );
                }
            }

            for (int i = 0; i < count; i++)
            {
                Instruction instruction = pending[i]._instruction;
                if (instruction.OpCode == OpCode.Closure)
                {
                    continue;
                }

                if (
                    (
                        (int)instruction.OpCode.GetFieldUsage()
                        & (int)InstructionFieldUsage.NumValAsCodeAddressBit
                    ) == 0
                )
                {
                    continue;
                }

                int targetIndex = instruction.NumVal - baseAddress;
                if (instructionOwners[targetIndex] != instructionOwners[i])
                {
                    throw new ArgumentException(
                        "Invalid NovaSharp chunk: jump crosses function boundary"
                    );
                }
            }
        }

        private static void ValidateRequiredSymbol(
            Instruction instruction,
            SymbolRefType expectedType
        )
        {
            SymbolRef symbol = instruction.Symbol;
            if (symbol == null)
            {
                throw new ArgumentException("Invalid NovaSharp chunk: missing symbol operand");
            }

            if (symbol.SymbolType != expectedType)
            {
                throw new ArgumentException(
                    expectedType == SymbolRefType.Local
                        ? "Invalid NovaSharp chunk: invalid local symbol"
                        : "Invalid NovaSharp chunk: invalid upvalue symbol"
                );
            }
        }

        private static void ValidateInclusiveLocalRange(int first, int last, int localCount)
        {
            if (first < 0 || last < first || last >= localCount)
            {
                throw new ArgumentException("Invalid NovaSharp chunk: invalid local range");
            }
        }

        private static void ValidateCleanSymbols(Instruction instruction)
        {
            SymbolRef[] symbols = instruction.SymbolList;
            if (symbols == null)
            {
                return;
            }

            for (int index = 0; index < symbols.Length; index++)
            {
                SymbolRef symbol = symbols[index];
                if (
                    symbol == null
                    || symbol.SymbolType != SymbolRefType.Local
                    || symbol.IndexValue < instruction.NumVal
                    || symbol.IndexValue > instruction.NumVal2
                )
                {
                    throw new ArgumentException(
                        "Invalid NovaSharp chunk: Clean symbol outside local range"
                    );
                }
            }
        }

        private static void ValidateExclusiveEndLocalRange(int first, int end, int localCount)
        {
            if (first < 0 || end < first || end > localCount)
            {
                throw new ArgumentException("Invalid NovaSharp chunk: invalid local range");
            }
        }

        private static void ValidateSymbol(SymbolRef symbol, int localCount, int upvalueCount)
        {
            if (symbol == null)
            {
                return;
            }

            if (symbol.SymbolType == SymbolRefType.Local)
            {
                if (symbol.IndexValue >= localCount)
                {
                    throw new ArgumentException(
                        ZString.Concat(
                            "Invalid NovaSharp chunk: invalid local index ",
                            symbol.IndexValue
                        )
                    );
                }

                return;
            }

            if (symbol.SymbolType == SymbolRefType.UpValue)
            {
                if (symbol.IndexValue >= upvalueCount)
                {
                    throw new ArgumentException(
                        ZString.Concat(
                            "Invalid NovaSharp chunk: invalid upvalue index ",
                            symbol.IndexValue
                        )
                    );
                }

                return;
            }

            if (symbol.SymbolType == SymbolRefType.Global)
            {
                ValidateSymbol(symbol.EnvironmentRef, localCount, upvalueCount);
            }
        }
    }
}
