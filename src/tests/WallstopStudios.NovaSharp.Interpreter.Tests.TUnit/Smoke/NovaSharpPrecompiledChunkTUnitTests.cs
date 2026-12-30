namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Smoke
{
    using System;
    using System.IO;
    using System.Text;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Core;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;
    using WallstopStudios.NovaSharp.Interpreter.Infrastructure.IO;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    internal sealed class NovaSharpPrecompiledChunkTUnitTests
    {
        private const ulong DumpChunkMagic = 0x1A0D234E4F4F4D1D;
        private const int DumpChunkVersion = 0x157;

        [Test]
        [AllLuaVersions]
        public async Task DumpAndLoadRoundTripsAcrossLuaVersions(LuaCompatibilityVersion version)
        {
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
            };
            using LuaEngine producer = LuaEngine.Create(options);
            LuaChunk chunk = producer.Compile(
                "local a, b = ...; "
                    + "return ((a or 2) + (b or 3)) .. ':' .. string.format('%s', b or 3)",
                "precompiled_roundtrip"
            );
            using MemoryStream stream = new();
            chunk.Dump(stream);
            byte[] bytes = stream.ToArray();

            using LuaEngine consumer = LuaEngine.Create(options);
            LuaChunk loaded = consumer.Load(bytes, "loaded_roundtrip");
            LuaChunk loadedAgain = consumer.Load(bytes, "loaded_again");
            using MemoryStream redumpStream = new();
            loadedAgain.Dump(redumpStream);
            using LuaEngine third = LuaEngine.Create(options);
            LuaChunk redumped = third.Load(redumpStream.ToArray(), "redumped");

            await Assert.That(loaded.Run(10, 5).AsString()).IsEqualTo("15:5").ConfigureAwait(false);
            await Assert.That(loaded.Run().AsString()).IsEqualTo("5:3").ConfigureAwait(false);
            await Assert
                .That(loadedAgain.Run(4, 1).AsString())
                .IsEqualTo("5:1")
                .ConfigureAwait(false);
            await Assert.That(redumped.Run(1, 2).AsString()).IsEqualTo("3:2").ConfigureAwait(false);
        }

        [Test]
        public async Task LoadRoundTripsNestedFunctionWithMultipleUpvalues()
        {
            using LuaEngine producer = LuaEngine.Create();
            LuaChunk chunk = producer.Compile(
                "local a, b = 2, 3; return function() return a + b end",
                "capturing_chunk"
            );
            using MemoryStream stream = new();
            chunk.Dump(stream);

            using LuaEngine consumer = LuaEngine.Create();
            LuaChunk loaded = consumer.Load(stream.ToArray(), "loaded_captures");
            LuaFunction function = loaded.Run().AsFunction();
            LuaValue result = consumer.Call(function);

            await Assert.That(result.AsInteger()).IsEqualTo(5).ConfigureAwait(false);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task DumpAndLoadRoundTripsBackwardGotoCloseLabels(
            LuaCompatibilityVersion version
        )
        {
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
            };
            const string source = """
                local log = {}
                local n = 0
                do
                  ::again::
                  n = n + 1
                  local a <close> = setmetatable({}, {
                    __close = function() log[#log + 1] = 'a' .. n end,
                  })
                  local b <close> = setmetatable({}, {
                    __close = function() log[#log + 1] = 'b' .. n end,
                  })
                  if n < 2 then goto again end
                end
                return table.concat(log, ',')
                """;
            using LuaEngine producer = LuaEngine.Create(options);
            LuaChunk chunk = producer.Compile(source, "goto_close_chunk");
            using MemoryStream stream = new();
            chunk.Dump(stream);

            using LuaEngine consumer = LuaEngine.Create(options);
            LuaChunk loaded = consumer.Load(stream.ToArray(), "loaded_goto_close");
            LuaValue result = loaded.Run();

            await Assert.That(result.AsString()).IsEqualTo("b1,a1,b2,a2").ConfigureAwait(false);
        }

        [Test]
        public async Task LoadHonorsChunkNameInRuntimeErrors()
        {
            using LuaEngine producer = LuaEngine.Create();
            LuaChunk chunk = producer.Compile("error('boom')", "original_chunk");
            using MemoryStream stream = new();
            chunk.Dump(stream);

            using LuaEngine consumer = LuaEngine.Create();
            LuaChunk loaded = consumer.Load(stream.ToArray(), "renamed_chunk");
            LuaRuntimeException exception = Assert.Throws<LuaRuntimeException>(() => loaded.Run());

            await Assert.That(exception.Message).Contains("renamed_chunk").ConfigureAwait(false);
        }

        [Test]
        public async Task DumpClosesNothingAndValidatesDestination()
        {
            using LuaEngine lua = LuaEngine.Create();
            LuaChunk chunk = lua.Compile("return 1");

            ArgumentNullException nullException = Assert.Throws<ArgumentNullException>(() =>
                chunk.Dump(null)
            );
            using MemoryStream readOnly = new(Array.Empty<byte>(), writable: false);
            ArgumentException readOnlyException = Assert.Throws<ArgumentException>(() =>
                chunk.Dump(readOnly)
            );
            using MemoryStream destination = new();
            chunk.Dump(destination);

            await Assert
                .That(nullException.ParamName)
                .IsEqualTo("destination")
                .ConfigureAwait(false);
            await Assert
                .That(readOnlyException.ParamName)
                .IsEqualTo("destination")
                .ConfigureAwait(false);
            await Assert.That(destination.CanWrite).IsTrue().ConfigureAwait(false);
            await Assert.That(destination.Length).IsGreaterThan(0).ConfigureAwait(false);
        }

        [Test]
        public async Task LoadRejectsWrongFormatVersion()
        {
            using LuaEngine lua = LuaEngine.Create();
            using MemoryStream stream = new();
            using (BinDumpBinaryWriter writer = new(stream, Encoding.UTF8))
            {
                writer.Write(DumpChunkMagic);
                writer.Write(DumpChunkVersion - 1);
                writer.Write((byte)LuaCompatibilityVersion.Lua54);
            }

            LuaSyntaxException exception = Assert.Throws<LuaSyntaxException>(() =>
                lua.Load(stream.ToArray())
            );

            await Assert.That(exception.Message).Contains("Invalid version").ConfigureAwait(false);
        }

        [Test]
        public async Task LoadRejectsDifferentLuaVersion()
        {
            using LuaEngine source = LuaEngine.Create(
                new LuaEngineOptions { Version = LuaVersion.Lua53 }
            );
            LuaChunk chunk = source.Compile("return 1");
            using MemoryStream stream = new();
            chunk.Dump(stream);

            using LuaEngine target = LuaEngine.Create(
                new LuaEngineOptions { Version = LuaVersion.Lua54 }
            );
            LuaSyntaxException exception = Assert.Throws<LuaSyntaxException>(() =>
                target.Load(stream.ToArray(), "wrong_lua_version")
            );

            await Assert
                .That(exception.Message)
                .Contains("Invalid Lua version")
                .ConfigureAwait(false);
            LuaValue result = await target.RunAsync("return 6").ConfigureAwait(false);
            await Assert.That(result.AsInteger()).IsEqualTo(6).ConfigureAwait(false);
        }

        [Test]
        public async Task LoadRejectsTruncatedChunk()
        {
            using LuaEngine source = LuaEngine.Create();
            LuaChunk chunk = source.Compile(
                "local t = { 1, 2, 'three' }; return #t, t[3]",
                "precompiled_truncation"
            );
            using MemoryStream stream = new();
            chunk.Dump(stream);
            byte[] bytes = stream.ToArray();
            int[] cutLengths = { 0, 8, 9, bytes.Length / 2, bytes.Length - 1 };

            foreach (int cutLength in cutLengths)
            {
                byte[] truncated = new byte[cutLength];
                Array.Copy(bytes, truncated, cutLength);
                LuaSyntaxException exception = Assert.Throws<LuaSyntaxException>(() =>
                    source.Load(truncated)
                );
                await Assert.That(exception.Message).Contains("chunk").ConfigureAwait(false);
            }
        }

        [Test]
        public async Task LoadRejectsInvalidOpcodeAndSymbolReference()
        {
            using LuaEngine lua = LuaEngine.Create();
            byte[] invalidOpcode = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(0);
                writer.Write(0);
                writer.Write((byte)OpCode.Invalid);
            });
            byte[] invalidSymbol = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(0);
                writer.Write(0);
                writer.Write((byte)OpCode.Local);
                writer.Write(0);
            });

            LuaSyntaxException opcodeException = Assert.Throws<LuaSyntaxException>(() =>
                lua.Load(invalidOpcode)
            );
            LuaSyntaxException symbolException = Assert.Throws<LuaSyntaxException>(() =>
                lua.Load(invalidSymbol)
            );

            await Assert
                .That(opcodeException.Message)
                .Contains("invalid opcode")
                .ConfigureAwait(false);
            await Assert
                .That(symbolException.Message)
                .Contains("invalid symbol reference")
                .ConfigureAwait(false);
            LuaValue result = await lua.RunAsync("return 8").ConfigureAwait(false);
            await Assert.That(result.AsInteger()).IsEqualTo(8).ConfigureAwait(false);
        }

        [Test]
        public async Task LoadRejectsEmptyAndSourceTextBytes()
        {
            using LuaEngine lua = LuaEngine.Create();

            LuaSyntaxException empty = Assert.Throws<LuaSyntaxException>(() => lua.Load([]));
            LuaSyntaxException text = Assert.Throws<LuaSyntaxException>(() =>
                lua.Load(Encoding.UTF8.GetBytes("return 1"))
            );

            await Assert
                .That(empty.Message)
                .Contains("Not a NovaSharp chunk")
                .ConfigureAwait(false);
            await Assert.That(text.Message).Contains("Not a NovaSharp chunk").ConfigureAwait(false);
        }

        [Test]
        public async Task LoadRejectsTrailingBytes()
        {
            using LuaEngine source = LuaEngine.Create();
            LuaChunk chunk = source.Compile("return 1");
            using MemoryStream stream = new();
            chunk.Dump(stream);
            byte[] dump = stream.ToArray();
            byte[] tail = Encoding.UTF8.GetBytes("TAIL");
            byte[] withTrailing = new byte[dump.Length + tail.Length];
            Buffer.BlockCopy(dump, 0, withTrailing, 0, dump.Length);
            Buffer.BlockCopy(tail, 0, withTrailing, dump.Length, tail.Length);

            LuaSyntaxException exception = Assert.Throws<LuaSyntaxException>(() =>
                source.Load(withTrailing)
            );

            await Assert.That(exception.Message).Contains("trailing bytes").ConfigureAwait(false);
        }

        [Test]
        public async Task LoadRejectsStructuralCorruptionAtomically()
        {
            using LuaEngine lua = LuaEngine.Create();
            byte[] secondInstructionInvalid = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(1);
                writer.Write(0);
                WriteMetaInstruction(writer, 1);
                writer.Write((byte)OpCode.Invalid);
            });
            byte[] missingMeta = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(0);
                writer.Write(0);
                writer.Write((byte)OpCode.Nop);
                writer.Write("nop");
            });
            byte[] invalidBoolean = CreateChunkBytes(writer =>
            {
                writer.Write((byte)2);
            });
            byte[] negativeSymbolCount = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(0);
                writer.Write(-1);
            });
            byte[] invalidSymbolType = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(0);
                writer.Write(1);
                writer.Write((byte)9);
            });
            byte[] invalidSymbolIndex = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(0);
                writer.Write(1);
                writer.Write((byte)SymbolRefType.Local);
                writer.Write(-2);
                writer.Write("x");
                writer.Write(0);
            });
            byte[] invalidSymbolAttributes = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(0);
                writer.Write(1);
                writer.Write((byte)SymbolRefType.Local);
                writer.Write(0);
                writer.Write("x");
                writer.Write(99);
            });
            byte[] invalidEnvironmentReference = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(0);
                writer.Write(1);
                writer.Write((byte)SymbolRefType.Global);
                writer.Write(-1);
                writer.Write("x");
                writer.Write(0);
                writer.Write(5);
            });
            byte[] invalidEnvironmentTarget = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(0);
                writer.Write(1);
                writer.Write((byte)SymbolRefType.Global);
                writer.Write(-1);
                writer.Write("x");
                writer.Write(0);
                writer.Write(0);
            });
            byte[] invalidStringLength = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(0);
                writer.Write(0);
                writer.Write((byte)OpCode.Nop);
                writer.Write(0);
                writer.Write((byte)0x80);
                writer.Write((byte)0x80);
                writer.Write((byte)0x80);
                writer.Write((byte)0x80);
                writer.Write((byte)0x10);
            });
            byte[] missingSymbolOperand = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(2);
                writer.Write(0);
                WriteMetaInstruction(writer, 2);
                WriteBeginFnInstruction(writer, 0);
                writer.Write((byte)OpCode.Local);
                writer.Write(-1);
            });
            byte[] missingSymbolListEntry = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(2);
                writer.Write(0);
                WriteMetaInstruction(writer, 2);
                WriteBeginFnInstruction(writer, 0);
                writer.Write((byte)OpCode.Args);
                writer.Write(1);
                writer.Write(-1);
            });
            byte[] invalidLiteralType = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(1);
                writer.Write(0);
                WriteMetaInstruction(writer, 1);
                writer.Write((byte)OpCode.Literal);
                writer.Write("lit");
                writer.Write(true);
                writer.Write((byte)99);
            });
            byte[] jumpTargetAtExclusiveEnd = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(2);
                writer.Write(0);
                WriteMetaInstruction(writer, 2);
                WriteBeginFnInstruction(writer, 0);
                writer.Write((byte)OpCode.Jf);
                writer.Write(3);
            });
            byte[] localIndexOutOfFrame = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(2);
                writer.Write(1);
                writer.Write((byte)SymbolRefType.Local);
                writer.Write(5);
                writer.Write("x");
                writer.Write(0);
                writer.Write(-1);
                WriteMetaInstruction(writer, 2);
                WriteBeginFnInstruction(writer, 0);
                writer.Write((byte)OpCode.Local);
                writer.Write(0);
            });
            byte[] upvalueIndexOutOfFrame = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(2);
                writer.Write(1);
                writer.Write((byte)SymbolRefType.UpValue);
                writer.Write(0);
                writer.Write("x");
                writer.Write(0);
                writer.Write(-1);
                WriteMetaInstruction(writer, 2);
                WriteBeginFnInstruction(writer, 0);
                writer.Write((byte)OpCode.UpValue);
                writer.Write(0);
            });
            byte[] localInstructionWithGlobalSymbol = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(2);
                writer.Write(2);
                writer.Write((byte)SymbolRefType.Global);
                writer.Write(-1);
                writer.Write("g");
                writer.Write(0);
                writer.Write((byte)SymbolRefType.Local);
                writer.Write(0);
                writer.Write("env");
                writer.Write(0);
                writer.Write(1);
                writer.Write(-1);
                WriteMetaInstruction(writer, 2);
                WriteBeginFnInstruction(writer, 0);
                writer.Write((byte)OpCode.Local);
                writer.Write(0);
            });
            byte[] fusedIndexWriteWithoutLocalIndex = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(3);
                writer.Write(1);
                writer.Write((byte)SymbolRefType.Local);
                writer.Write(0);
                writer.Write("t");
                writer.Write(0);
                writer.Write(-1);
                WriteMetaInstruction(writer, 3);
                writer.Write((byte)OpCode.BeginFn);
                writer.Write(1);
                writer.Write(-1);
                writer.Write(1);
                writer.Write(0);
                writer.Write((byte)OpCode.IndexSet);
                writer.Write(0);
                writer.Write(0);
                writer.Write("local 't'");
                writer.Write(false);
                writer.Write(0);
                writer.Write((byte)OpCode.Ret);
                writer.Write(0);
            });
            byte[] fusedIndexWriteSlotOutOfRange = CreateFusedIndexWriteChunk(
                numVal: 2,
                numVal2: 0,
                hasValue: false
            );
            byte[] fusedIndexWriteNonzeroTupleIndex = CreateFusedIndexWriteChunk(
                numVal: 1,
                numVal2: 1,
                hasValue: false
            );
            byte[] fusedIndexWriteWithValue = CreateFusedIndexWriteChunk(
                numVal: 1,
                numVal2: 0,
                hasValue: true
            );
            byte[] functionWithoutReturn = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(1);
                writer.Write(0);
                WriteMetaInstruction(writer, 1);
                WriteBeginFnInstruction(writer, 0);
            });
            byte[] localCountOutOfRange = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(1);
                writer.Write(0);
                WriteMetaInstruction(writer, 1);
                WriteBeginFnInstruction(writer, int.MaxValue);
            });
            byte[] literalWithoutValue = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(2);
                writer.Write(0);
                WriteMetaInstruction(writer, 2);
                WriteBeginFnInstruction(writer, 0);
                writer.Write((byte)OpCode.Literal);
                writer.Write("lit");
                writer.Write(false);
            });
            byte[] jumpIntoNestedFunction = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(6);
                writer.Write(0);
                WriteMetaInstruction(writer, 6);
                WriteBeginFnInstruction(writer, 0);
                writer.Write((byte)OpCode.Closure);
                writer.Write(4);
                writer.Write(0);
                writer.Write((byte)OpCode.Jump);
                writer.Write(5);
                WriteMetaInstruction(writer, 2);
                WriteBeginFnInstruction(writer, 0);
                writer.Write((byte)OpCode.Ret);
                writer.Write(0);
            });
            byte[] extraBeginFn = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(3);
                writer.Write(0);
                WriteMetaInstruction(writer, 3);
                WriteBeginFnInstruction(writer, 0);
                WriteBeginFnInstruction(writer, 0);
                writer.Write((byte)OpCode.Ret);
                writer.Write(0);
            });
            byte[] cleanSymbolOutsideRange = CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(3);
                writer.Write(1);
                writer.Write((byte)SymbolRefType.Local);
                writer.Write(1);
                writer.Write("closed");
                writer.Write((int)SymbolRefAttributes.ToBeClosed);
                writer.Write(-1);
                WriteMetaInstruction(writer, 3);
                writer.Write((byte)OpCode.BeginFn);
                writer.Write(2);
                writer.Write(-1);
                writer.Write(2);
                writer.Write(0);
                writer.Write(0);
                writer.Write((byte)OpCode.Clean);
                writer.Write(0);
                writer.Write(0);
                writer.Write(1);
                writer.Write(0);
                writer.Write((byte)OpCode.Ret);
                writer.Write(0);
            });

            await AssertLoadRejectedAsync(lua, secondInstructionInvalid, "invalid opcode")
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(lua, missingMeta, "missing function metadata")
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(lua, invalidBoolean, "invalid boolean")
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(lua, negativeSymbolCount, "invalid symbol count")
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(lua, invalidSymbolType, "invalid symbol type")
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(lua, invalidSymbolIndex, "invalid symbol index")
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(lua, invalidSymbolAttributes, "invalid symbol attributes")
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(
                    lua,
                    invalidEnvironmentReference,
                    "invalid environment reference"
                )
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(
                    lua,
                    invalidEnvironmentTarget,
                    "invalid environment reference"
                )
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(lua, invalidStringLength, "Invalid string length")
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(lua, missingSymbolOperand, "missing symbol operand")
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(lua, missingSymbolListEntry, "missing symbol list entry")
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(lua, invalidLiteralType, "invalid literal type")
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(
                    lua,
                    jumpTargetAtExclusiveEnd,
                    "code address out of range"
                )
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(lua, localIndexOutOfFrame, "invalid local index")
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(lua, upvalueIndexOutOfFrame, "invalid upvalue index")
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(
                    lua,
                    localInstructionWithGlobalSymbol,
                    "invalid local symbol"
                )
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(
                    lua,
                    fusedIndexWriteWithoutLocalIndex,
                    "invalid fused local index write"
                )
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(
                    lua,
                    fusedIndexWriteSlotOutOfRange,
                    "invalid fused local index write"
                )
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(
                    lua,
                    fusedIndexWriteNonzeroTupleIndex,
                    "invalid fused local index write"
                )
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(
                    lua,
                    fusedIndexWriteWithValue,
                    "invalid fused local index write"
                )
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(lua, functionWithoutReturn, "does not end with Ret")
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(lua, localCountOutOfRange, "invalid function local count")
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(
                    lua,
                    jumpIntoNestedFunction,
                    "jump crosses function boundary"
                )
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(
                    lua,
                    literalWithoutValue,
                    "Literal instruction requires a value"
                )
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(lua, extraBeginFn, "BeginFn without preceding Meta")
                .ConfigureAwait(false);
            await AssertLoadRejectedAsync(
                    lua,
                    cleanSymbolOutsideRange,
                    "Clean symbol outside local range"
                )
                .ConfigureAwait(false);
            LuaValue result = await lua.RunAsync("return 11").ConfigureAwait(false);
            await Assert.That(result.AsInteger()).IsEqualTo(11).ConfigureAwait(false);
        }

        private static byte[] CreateFusedIndexWriteChunk(int numVal, int numVal2, bool hasValue)
        {
            return CreateChunkBytes(writer =>
            {
                writer.Write(false);
                writer.Write(3);
                writer.Write(1);
                writer.Write((byte)SymbolRefType.Local);
                writer.Write(0);
                writer.Write("t");
                writer.Write(0);
                writer.Write(-1);
                WriteMetaInstruction(writer, 3);
                writer.Write((byte)OpCode.BeginFn);
                writer.Write(1);
                writer.Write(-1);
                writer.Write(1);
                writer.Write(0);
                writer.Write((byte)OpCode.IndexSet);
                writer.Write(numVal);
                writer.Write(numVal2);
                writer.Write("local 't'");
                writer.Write(hasValue);
                if (hasValue)
                {
                    writer.Write((byte)DataType.String);
                    writer.Write("value");
                }

                writer.Write(0);
                writer.Write((byte)OpCode.Ret);
                writer.Write(0);
            });
        }

        private static void WriteMetaInstruction(BinDumpBinaryWriter writer, int length)
        {
            writer.Write((byte)OpCode.Meta);
            writer.Write(length);
            writer.Write(0);
            writer.Write("meta");
            writer.Write(false);
        }

        private static void WriteBeginFnInstruction(BinDumpBinaryWriter writer, int localCount)
        {
            writer.Write((byte)OpCode.BeginFn);
            writer.Write(localCount);
            writer.Write(-1);
            writer.Write(0);
        }

        private static async Task AssertLoadRejectedAsync(
            LuaEngine engine,
            byte[] bytes,
            string expectedMessage
        )
        {
            LuaSyntaxException exception = Assert.Throws<LuaSyntaxException>(() =>
                engine.Load(bytes)
            );
            await Assert.That(exception.Message).Contains(expectedMessage).ConfigureAwait(false);
        }

        [Test]
        public async Task SandboxCanDenyBinaryChunks()
        {
            using LuaEngine source = LuaEngine.Create();
            LuaChunk chunk = source.Compile("return 9");
            using MemoryStream stream = new();
            chunk.Dump(stream);
            byte[] bytes = stream.ToArray();

            LuaEngineOptions options = new LuaEngineOptions
            {
                Sandbox = new LuaSandboxOptions { AllowBinaryChunks = false },
            };
            using LuaEngine restricted = LuaEngine.Create(options);

            LuaSandboxException sandboxException = Assert.Throws<LuaSandboxException>(() =>
                restricted.Load(bytes, "denied")
            );
            LuaValue scriptResult = await restricted
                .RunAsync(
                    "local ok, err = pcall(load, string.dump(function() return 1 end)); "
                        + "return tostring(ok) .. '|' .. tostring(err)"
                )
                .ConfigureAwait(false);

            await Assert
                .That(sandboxException.ViolationKind)
                .IsEqualTo(LuaSandboxViolationKind.FunctionAccessDenied)
                .ConfigureAwait(false);
            await Assert
                .That(sandboxException.DeniedAccessName)
                .IsEqualTo("load")
                .ConfigureAwait(false);
            await Assert.That(scriptResult.AsString()).StartsWith("false|").ConfigureAwait(false);
            await Assert.That(scriptResult.AsString()).Contains("denied").ConfigureAwait(false);
            LuaValue reusableResult = await restricted.RunAsync("return 5").ConfigureAwait(false);
            await Assert.That(reusableResult.AsInteger()).IsEqualTo(5).ConfigureAwait(false);
            Assert.Throws<LuaSandboxException>(() =>
                restricted.Load(Encoding.UTF8.GetBytes("not a chunk"), "malformed")
            );

            using LuaEngine hardSandbox = LuaEngine.Create(LuaEngineOptions.HardSandbox);
            Assert.Throws<LuaSandboxException>(() => hardSandbox.Load(bytes, "hard_sandbox"));
            using LuaEngine lua51 = LuaEngine.Create(
                new LuaEngineOptions
                {
                    Version = LuaVersion.Lua51,
                    Sandbox = new LuaSandboxOptions { AllowBinaryChunks = false },
                }
            );
            LuaValue lua51Result = await lua51
                .RunAsync(
                    "local ok, err = pcall(loadstring, string.dump(function() return 1 end)); "
                        + "return tostring(ok) .. '|' .. tostring(err)"
                )
                .ConfigureAwait(false);
            await Assert.That(lua51Result.AsString()).StartsWith("false|").ConfigureAwait(false);
            await Assert.That(lua51Result.AsString()).Contains("denied").ConfigureAwait(false);
        }

        private static byte[] CreateChunkBytes(Action<BinDumpBinaryWriter> writeBody)
        {
            using MemoryStream stream = new();
            using (BinDumpBinaryWriter writer = new(stream, Encoding.UTF8))
            {
                writer.Write(DumpChunkMagic);
                writer.Write(DumpChunkVersion);
                writer.Write((byte)LuaCompatibilityVersion.Lua54);
                writeBody(writer);
            }

            return stream.ToArray();
        }
    }
}
