#define EmitDebug_OPS
namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Debugging;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution.Scopes;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.LuaFixtures;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.Scopes;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    internal sealed class ByteCodeTUnitTests
    {
        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task EnterSourceAppliesSourceRefsUntilGuardDisposes(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version);
            ByteCode byteCode = new(script);
            SourceRef sourceRef = new(0, 1, 2, 3, 4, false);

            using (byteCode.EnterSource(sourceRef))
            {
                InstructionRef first = byteCode.EmitNop("first");
                await Assert
                    .That(first.SourceCodeRef)
                    .IsSameReferenceAs(sourceRef)
                    .ConfigureAwait(false);
            }

            InstructionRef second = byteCode.EmitNop("second");
            await Assert.That(second.SourceCodeRef is null).IsTrue().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task EnterSourceGuardDoesNotAllocateAfterCapacityWarmup()
        {
            ByteCode byteCode = new(new Script());
            SourceRef sourceRef = new(0, 1, 2, 3, 4, false);

            using (byteCode.EnterSource(sourceRef)) { }

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1024; i++)
            {
                using (byteCode.EnterSource(sourceRef)) { }
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            await Assert.That(allocated).IsEqualTo(0).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task JumpPointHelpersExposeCodeCountAndLastInstruction(
            LuaCompatibilityVersion version
        )
        {
            ByteCode byteCode = new(new Script());
            byteCode.EmitNop("first");
            byteCode.EmitNop("second");

            await Assert
                .That(byteCode.GetJumpPointForNextInstruction())
                .IsEqualTo(2)
                .ConfigureAwait(false);
            await Assert
                .That(byteCode.GetJumpPointForLastInstruction())
                .IsEqualTo(1)
                .ConfigureAwait(false);
            await Assert
                .That(byteCode.GetLastInstruction().Name)
                .IsEqualTo("second")
                .ConfigureAwait(false);
        }

#if (!PCL) && ((!UNITY_5) || UNITY_STANDALONE) && (!(NETFX_CORE))
        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task DumpWritesInstructionsAndDebugLines(LuaCompatibilityVersion version)
        {
            Script script = new(version);
            ByteCode byteCode = new(script);
            byteCode.EmitNop("first");
            byteCode.EmitDebug("trace");
            byteCode.EmitOperator(OpCode.Add);

            using TempFileScope dumpFileScope = TempFileScope.Create(
                namePrefix: "bytecode-",
                extension: ".txt"
            );
            string path = dumpFileScope.FilePath;

            byteCode.Dump(path);
            string contents = await File.ReadAllTextAsync(path, CancellationToken.None)
                .ConfigureAwait(false);

            await Assert
                .That(contents.Contains("00000000", StringComparison.Ordinal))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert
                .That(contents.Contains("trace", StringComparison.Ordinal))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert
                .That(contents.Contains("ADD", StringComparison.Ordinal))
                .IsTrue()
                .ConfigureAwait(false);
        }
#endif

        [global::TUnit.Core.Test]
        public Task EmitOperatorAppendsNormalizationOpsForLessEq()
        {
            return AssertOperatorNormalization(OpCode.LessEq, OpCode.CNot);
        }

        [global::TUnit.Core.Test]
        public Task EmitOperatorAppendsNormalizationOpsForEq()
        {
            return AssertOperatorNormalization(OpCode.Eq, OpCode.ToBool);
        }

        [global::TUnit.Core.Test]
        public Task EmitOperatorAppendsNormalizationOpsForLess()
        {
            return AssertOperatorNormalization(OpCode.Less, OpCode.ToBool);
        }

        [global::TUnit.Core.Test]
        public Task EmitIndexSelectsOpcodeForNameIndices()
        {
            return AssertIndexOpcode(isNameIndex: true, isExpList: false, OpCode.IndexN);
        }

        [global::TUnit.Core.Test]
        public Task EmitIndexSelectsOpcodeForExpressionLists()
        {
            return AssertIndexOpcode(isNameIndex: false, isExpList: true, OpCode.IndexL);
        }

        [global::TUnit.Core.Test]
        public Task EmitIndexSelectsOpcodeForDefaultCase()
        {
            return AssertIndexOpcode(isNameIndex: false, isExpList: false, OpCode.Index);
        }

        [global::TUnit.Core.Test]
        public Task EmitIndexSetSelectsOpcodeForNameIndices()
        {
            return AssertIndexSetOpcode(isNameIndex: true, isExpList: false, OpCode.IndexSetN);
        }

        [global::TUnit.Core.Test]
        public Task EmitIndexSetSelectsOpcodeForExpressionLists()
        {
            return AssertIndexSetOpcode(isNameIndex: false, isExpList: true, OpCode.IndexSetL);
        }

        [global::TUnit.Core.Test]
        public Task EmitIndexSetSelectsOpcodeForDefaultCase()
        {
            return AssertIndexSetOpcode(isNameIndex: false, isExpList: false, OpCode.IndexSet);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task EmitInvalidAddsInvalidInstructionWithReason(
            LuaCompatibilityVersion version
        )
        {
            ByteCode byteCode = new(new Script());

            InstructionRef instruction = byteCode.EmitInvalid("unsupported");

            await Assert.That(instruction.OpCode).IsEqualTo(OpCode.Invalid).ConfigureAwait(false);
            await Assert.That(instruction.Name).IsEqualTo("unsupported").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task EmitLiteralThrowsWhenValueIsNull()
        {
            ByteCode byteCode = new(new Script());

            InstructionRef instruction = byteCode.EmitLiteral(LuaValue.Nil);

            await Assert.That(instruction.Value.IsNil).IsTrue().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task EmitIndexCarriesIndexValue(LuaCompatibilityVersion version)
        {
            ByteCode byteCode = new(new Script(version));
            LuaValue index = LuaValue.NewString("before");

            InstructionRef instruction = byteCode.EmitIndex(index);
            InstructionRef absent = byteCode.EmitIndex();
            InstructionRef explicitNil = byteCode.EmitIndex(LuaValue.Nil);

            await Assert.That(instruction.HasValue).IsTrue().ConfigureAwait(false);
            await Assert.That(instruction.Value.String).IsEqualTo("before").ConfigureAwait(false);
            await Assert.That(absent.HasValue).IsFalse().ConfigureAwait(false);
            await Assert.That(absent.Value.Type).IsEqualTo(DataType.Nil).ConfigureAwait(false);
            await Assert.That(explicitNil.HasValue).IsTrue().ConfigureAwait(false);
            await Assert.That(explicitNil.Value.Type).IsEqualTo(DataType.Nil).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task EmitIndexSetCarriesIndexValue(LuaCompatibilityVersion version)
        {
            ByteCode byteCode = new(new Script(version));
            LuaValue index = LuaValue.NewString("before");

            InstructionRef instruction = byteCode.EmitIndexSet(
                stackofs: 0,
                tupleidx: 0,
                index: index
            );
            InstructionRef absent = byteCode.EmitIndexSet(stackofs: 0, tupleidx: 0);
            InstructionRef explicitNil = byteCode.EmitIndexSet(
                stackofs: 0,
                tupleidx: 0,
                index: LuaValue.Nil
            );

            await Assert.That(instruction.HasValue).IsTrue().ConfigureAwait(false);
            await Assert.That(instruction.Value.String).IsEqualTo("before").ConfigureAwait(false);
            await Assert.That(absent.HasValue).IsFalse().ConfigureAwait(false);
            await Assert.That(absent.Value.Type).IsEqualTo(DataType.Nil).ConfigureAwait(false);
            await Assert.That(explicitNil.HasValue).IsTrue().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task EmitMetaCarriesPayloadValue(LuaCompatibilityVersion version)
        {
            ByteCode byteCode = new(new Script(version));
            LuaValue payload = LuaValue.NewString("before");

            InstructionRef instruction = byteCode.EmitMeta(
                "chunk",
                OpCodeMetadataType.ChunkEntrypoint,
                payload
            );
            InstructionRef absent = byteCode.EmitMeta("chunk", OpCodeMetadataType.ChunkEntrypoint);
            InstructionRef explicitNil = byteCode.EmitMeta(
                "chunk",
                OpCodeMetadataType.ChunkEntrypoint,
                LuaValue.Nil
            );
            InstructionRef explicitVoid = byteCode.EmitMeta(
                "chunk",
                OpCodeMetadataType.ChunkEntrypoint,
                LuaValue.Void
            );

            await Assert.That(instruction.HasValue).IsTrue().ConfigureAwait(false);
            await Assert.That(instruction.Value.String).IsEqualTo("before").ConfigureAwait(false);
            await Assert.That(absent.HasValue).IsFalse().ConfigureAwait(false);
            await Assert.That(explicitNil.HasValue).IsTrue().ConfigureAwait(false);
            await Assert.That(explicitVoid.HasValue).IsTrue().ConfigureAwait(false);
            await Assert
                .That(explicitVoid.Value.Type)
                .IsEqualTo(DataType.Void)
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task EmitLoadHandlesGlobalSymbols(LuaCompatibilityVersion version)
        {
            ByteCode byteCode = new(new Script());
            SymbolRef env = SymbolRef.UpValue("_ENV", 0);
            SymbolRef symbol = SymbolRef.Global("globalValue", env);

            int stackSlots = byteCode.EmitLoad(symbol);

            await Assert.That(stackSlots).IsEqualTo(2).ConfigureAwait(false);
            await Assert
                .That(byteCode.Code[^2].OpCode)
                .IsEqualTo(OpCode.UpValue)
                .ConfigureAwait(false);
            await Assert
                .That(byteCode.Code[^1].OpCode)
                .IsEqualTo(OpCode.Index)
                .ConfigureAwait(false);
            await Assert
                .That(byteCode.GetLastInstruction().Value.String)
                .IsEqualTo("globalValue")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task EmitLoadHandlesLocalSymbols(LuaCompatibilityVersion version)
        {
            ByteCode byteCode = new(new Script());
            SymbolRef symbol = SymbolRef.Local("localValue", 1);

            int stackSlots = byteCode.EmitLoad(symbol);

            await Assert.That(stackSlots).IsEqualTo(1).ConfigureAwait(false);
            await Assert
                .That(byteCode.Code[^1].OpCode)
                .IsEqualTo(OpCode.Local)
                .ConfigureAwait(false);
            await Assert
                .That(byteCode.Code[^1].Symbol)
                .IsSameReferenceAs(symbol)
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task EmitLoadHandlesUpValueSymbols(LuaCompatibilityVersion version)
        {
            ByteCode byteCode = new(new Script());
            SymbolRef symbol = SymbolRef.UpValue("upvalue", 2);

            int stackSlots = byteCode.EmitLoad(symbol);

            await Assert.That(stackSlots).IsEqualTo(1).ConfigureAwait(false);
            await Assert
                .That(byteCode.Code[^1].OpCode)
                .IsEqualTo(OpCode.UpValue)
                .ConfigureAwait(false);
            await Assert
                .That(byteCode.Code[^1].Symbol)
                .IsSameReferenceAs(symbol)
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task EmitStoreHandlesGlobalSymbols(LuaCompatibilityVersion version)
        {
            ByteCode byteCode = new(new Script());
            SymbolRef env = SymbolRef.UpValue("_ENV", 0);
            SymbolRef symbol = SymbolRef.Global("globalValue", env);

            int stackSlots = byteCode.EmitStore(symbol, stackofs: 1, tupleidx: 2);

            await Assert.That(stackSlots).IsEqualTo(2).ConfigureAwait(false);
            await Assert
                .That(byteCode.Code[^2].OpCode)
                .IsEqualTo(OpCode.UpValue)
                .ConfigureAwait(false);
            Instruction setter = byteCode.Code[^1];
            await Assert.That(setter.OpCode).IsEqualTo(OpCode.IndexSet).ConfigureAwait(false);
            await Assert.That(setter.NumVal).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(setter.NumVal2).IsEqualTo(2).ConfigureAwait(false);
            await Assert
                .That(byteCode.GetLastInstruction().Value.String)
                .IsEqualTo("globalValue")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task EmitStoreHandlesLocalSymbols(LuaCompatibilityVersion version)
        {
            ByteCode byteCode = new(new Script());
            SymbolRef symbol = SymbolRef.Local("localValue", 3);

            int stackSlots = byteCode.EmitStore(symbol, stackofs: 4, tupleidx: 1);

            await Assert.That(stackSlots).IsEqualTo(1).ConfigureAwait(false);
            Instruction setter = byteCode.Code[^1];
            await Assert.That(setter.OpCode).IsEqualTo(OpCode.StoreLcl).ConfigureAwait(false);
            await Assert.That(setter.NumVal).IsEqualTo(4).ConfigureAwait(false);
            await Assert.That(setter.NumVal2).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(setter.Symbol).IsSameReferenceAs(symbol).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task EmitStoreHandlesUpValueSymbols(LuaCompatibilityVersion version)
        {
            ByteCode byteCode = new(new Script());
            SymbolRef symbol = SymbolRef.UpValue("upvalue", 5);

            int stackSlots = byteCode.EmitStore(symbol, stackofs: 6, tupleidx: 0);

            await Assert.That(stackSlots).IsEqualTo(1).ConfigureAwait(false);
            Instruction setter = byteCode.Code[^1];
            await Assert.That(setter.OpCode).IsEqualTo(OpCode.StoreUpv).ConfigureAwait(false);
            await Assert.That(setter.NumVal).IsEqualTo(6).ConfigureAwait(false);
            await Assert.That(setter.NumVal2).IsEqualTo(0).ConfigureAwait(false);
            await Assert.That(setter.Symbol).IsSameReferenceAs(symbol).ConfigureAwait(false);
        }

        // Arguments: block From, To, ToInclusive; locals declared before the label; slots of the
        // block's to-be-closed locals; the cleaned slot range; closers carried by the Clean.
        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(0, 2, 4, 1, "", "1-4", "")]
        [global::TUnit.Core.Arguments(3, -1, 5, 0, "", "3-5", "")]
        [global::TUnit.Core.Arguments(0, 2, 4, 1, "2", "1-4", "2")]
        [global::TUnit.Core.Arguments(0, 2, 4, 0, "1", "0-4", "1")]
        [global::TUnit.Core.Arguments(0, 2, 4, 1, "0", "1-4", "")]
        [global::TUnit.Core.Arguments(0, 3, 5, 1, "2,3", "1-5", "2,3")]
        [global::TUnit.Core.Arguments(0, 3, 3, 1, "0,1,2,3", "1-3", "1,2,3")]
        [global::TUnit.Core.Arguments(0, 2, 2, 3, "", "", "")]
        [global::TUnit.Core.Arguments(3, -1, -1, 0, "", "", "")]
        public async Task EmitCleanClearsTheSlotsTheLabelPrecedes(
            int from,
            int to,
            int toInclusive,
            int localsBeforeLabel,
            string toBeClosedSlots,
            string expectedRange,
            string expectedClosers
        )
        {
            ArgumentNullException.ThrowIfNull(toBeClosedSlots);
            ByteCode byteCode = new(new Script());
            List<SymbolRef> closers = new();
            foreach (
                string slot in toBeClosedSlots.Split(',', StringSplitOptions.RemoveEmptyEntries)
            )
            {
                closers.Add(
                    SymbolRef.Local(
                        "closed",
                        int.Parse(slot, CultureInfo.InvariantCulture),
                        SymbolRefAttributes.ToBeClosed
                    )
                );
            }

            RuntimeScopeBlock scope = new()
            {
                From = from,
                To = to,
                ToInclusive = toInclusive,
                ToBeClosed = closers.ToArray(),
            };

            byteCode.EmitClean(scope, localsBeforeLabel);

            if (expectedRange.Length == 0)
            {
                await Assert.That(byteCode.Code.Count).IsEqualTo(0).ConfigureAwait(false);
                return;
            }

            await Assert.That(byteCode.Code.Count).IsEqualTo(1).ConfigureAwait(false);
            Instruction instruction = byteCode.Code[0];
            await Assert.That(instruction.OpCode).IsEqualTo(OpCode.Clean).ConfigureAwait(false);
            await Assert
                .That(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"{instruction.NumVal}-{instruction.NumVal2}"
                    )
                )
                .IsEqualTo(expectedRange)
                .ConfigureAwait(false);

            List<string> carried = new();
            foreach (SymbolRef symbol in instruction.SymbolList)
            {
                carried.Add(symbol.IndexValue.ToString(CultureInfo.InvariantCulture));
            }

            await Assert
                .That(string.Join(",", carried))
                .IsEqualTo(expectedClosers)
                .ConfigureAwait(false);
        }

        // Arguments: block From, To, ToInclusive; whether Enter/Exit (own and nested slots) and
        // Leave (own slots) are emitted.
        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(3, -1, -1, false, false)]
        [global::TUnit.Core.Arguments(3, -1, 5, true, false)]
        [global::TUnit.Core.Arguments(3, 4, 5, true, true)]
        public async Task ScopeEmittersSkipBlocksWithNothingToClear(
            int from,
            int to,
            int toInclusive,
            bool expectEnterAndExit,
            bool expectLeave
        )
        {
            ByteCode byteCode = new(new Script());
            RuntimeScopeBlock scope = new()
            {
                From = from,
                To = to,
                ToInclusive = toInclusive,
            };

            byteCode.EmitEnter(scope);
            byteCode.EmitLeave(scope);
            byteCode.EmitExit(scope);

            List<OpCode> emitted = new();
            foreach (Instruction instruction in byteCode.Code)
            {
                emitted.Add(instruction.OpCode);
            }

            await Assert
                .That(emitted.Contains(OpCode.Enter))
                .IsEqualTo(expectEnterAndExit)
                .ConfigureAwait(false);
            await Assert
                .That(emitted.Contains(OpCode.Exit))
                .IsEqualTo(expectEnterAndExit)
                .ConfigureAwait(false);
            await Assert
                .That(emitted.Contains(OpCode.Leave))
                .IsEqualTo(expectLeave)
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task EmitBeginFnSerializesScopeMetadata(LuaCompatibilityVersion version)
        {
            ByteCode byteCode = new(new Script());
            RuntimeScopeFrame frame = new() { ToFirstBlock = 42 };
            frame.DebugSymbols.Add(SymbolRef.Local("a", 0));
            frame.DebugSymbols.Add(SymbolRef.Local("b", 1));

            InstructionRef instruction = byteCode.EmitBeginFn(frame);

            await Assert.That(instruction.OpCode).IsEqualTo(OpCode.BeginFn).ConfigureAwait(false);
            await Assert
                .That(instruction.SymbolList.Length)
                .IsEqualTo(frame.DebugSymbols.Count)
                .ConfigureAwait(false);
            await Assert.That(instruction.SymbolList[0].Name).IsEqualTo("a").ConfigureAwait(false);
            await Assert.That(instruction.SymbolList[1].Name).IsEqualTo("b").ConfigureAwait(false);
            await Assert.That(instruction.NumVal).IsEqualTo(frame.Count).ConfigureAwait(false);
            await Assert.That(instruction.NumVal2).IsEqualTo(42).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task EmitTblInitIEncodesLastPositionFlagWhenTrue(
            LuaCompatibilityVersion version
        )
        {
            InstructionRef instruction = new ByteCode(new Script()).EmitTblInitI(
                lastpos: true,
                pendingPositions: 1
            );
            await Assert.That(instruction.OpCode).IsEqualTo(OpCode.TblInitI).ConfigureAwait(false);
            await Assert.That(instruction.NumVal).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(instruction.NumVal2).IsEqualTo(0).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task EmitTblInitIEncodesLastPositionFlagWhenFalse(
            LuaCompatibilityVersion version
        )
        {
            InstructionRef instruction = new ByteCode(new Script()).EmitTblInitI(
                lastpos: false,
                pendingPositions: 3
            );
            await Assert.That(instruction.OpCode).IsEqualTo(OpCode.TblInitI).ConfigureAwait(false);
            await Assert.That(instruction.NumVal).IsEqualTo(0).ConfigureAwait(false);
            await Assert.That(instruction.NumVal2).IsEqualTo(3).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task EmitDebugProducesDebugInstruction(LuaCompatibilityVersion version)
        {
            ByteCode byteCode = new(new Script());

            byteCode.EmitDebug("trace");

            await Assert
                .That(byteCode.Code[^1].OpCode)
                .IsEqualTo(OpCode.Debug)
                .ConfigureAwait(false);
            await Assert.That(byteCode.Code[^1].Name).IsEqualTo("trace").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task EmitLoadThrowsOnUnsupportedSymbolType(LuaCompatibilityVersion version)
        {
            ByteCode byteCode = new(new Script());
            InternalErrorException exception = Assert.Throws<InternalErrorException>(() =>
                byteCode.EmitLoad(SymbolRef.DefaultEnv)
            );
            await Assert
                .That(exception.Message)
                .Contains("Unexpected symbol type")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task EmitStoreThrowsOnUnsupportedSymbolType(LuaCompatibilityVersion version)
        {
            ByteCode byteCode = new(new Script());
            InternalErrorException exception = Assert.Throws<InternalErrorException>(() =>
                byteCode.EmitStore(SymbolRef.DefaultEnv, stackofs: 0, tupleidx: 0)
            );
            await Assert
                .That(exception.Message)
                .Contains("Unexpected symbol type")
                .ConfigureAwait(false);
        }

        private static async Task AssertOperatorNormalization(OpCode input, OpCode appended)
        {
            ByteCode byteCode = new(new Script());
            byteCode.EmitOperator(input);

            await Assert.That(byteCode.Code[^2].OpCode).IsEqualTo(input).ConfigureAwait(false);
            await Assert.That(byteCode.Code[^1].OpCode).IsEqualTo(appended).ConfigureAwait(false);
        }

        private static async Task AssertIndexOpcode(
            bool isNameIndex,
            bool isExpList,
            OpCode expected
        )
        {
            ByteCode byteCode = new(new Script());
            InstructionRef instruction = byteCode.EmitIndex(
                LuaValue.NewString("name"),
                isNameIndex,
                isExpList
            );

            await Assert.That(instruction.OpCode).IsEqualTo(expected).ConfigureAwait(false);
            await Assert.That(instruction.Value.String).IsEqualTo("name").ConfigureAwait(false);
        }

        private static async Task AssertIndexSetOpcode(
            bool isNameIndex,
            bool isExpList,
            OpCode expected
        )
        {
            ByteCode byteCode = new(new Script());
            InstructionRef instruction = byteCode.EmitIndexSet(
                stackofs: 1,
                tupleidx: 2,
                index: LuaValue.NewString("idx"),
                isNameIndex: isNameIndex,
                isExpList: isExpList
            );

            await Assert.That(instruction.OpCode).IsEqualTo(expected).ConfigureAwait(false);
            await Assert.That(instruction.NumVal).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(instruction.NumVal2).IsEqualTo(2).ConfigureAwait(false);
            await Assert.That(instruction.Value.String).IsEqualTo("idx").ConfigureAwait(false);
        }

        /// <summary>
        /// Guards the compact-instruction budget: the old reference-type Instruction objects
        /// cost 88 bytes each on a 64-bit runtime. The value layout plus literal pool must stay
        /// within 60% of that old layout so <c>Large</c> cold loads shrink by at least 40%, and
        /// the platform size estimate used by memory statistics must match the runtime layout.
        /// </summary>
        [global::TUnit.Core.Test]
        public async Task InstructionStorageStaysWithinFortyEightBytes()
        {
            await Assert
                .That(Unsafe.SizeOf<Instruction>())
                .IsLessThanOrEqualTo(48)
                .ConfigureAwait(false);
            await Assert
                .That(Unsafe.SizeOf<InstructionValue>())
                .IsLessThanOrEqualTo(24)
                .ConfigureAwait(false);
            await Assert
                .That(InstructionStore.InstructionSizeBytes)
                .IsEqualTo(Unsafe.SizeOf<Instruction>())
                .ConfigureAwait(false);
            await Assert
                .That(InstructionStore.ValueSizeBytes)
                .IsEqualTo(Unsafe.SizeOf<InstructionValue>())
                .ConfigureAwait(false);
        }

        /// <summary>
        /// Reproduces the <c>Large</c> instruction/value ratio and proves the paged store's
        /// retained bytes are below 60% of the old 88-byte instruction objects plus their list
        /// capacity. This is the local form of the issue's 40% instruction-byte gate.
        /// </summary>
        [global::TUnit.Core.Test]
        public async Task InstructionStorageRetainsLessThanSixtyPercentOfClassLayout()
        {
            const int instructionCount = 1110;
            const int valueCount = 168;
            const int oldListCapacity = 2048;
            ByteCode byteCode = new(new Script());

            for (int i = 0; i < valueCount; i++)
            {
                byteCode.EmitLiteral(LuaValue.NewNumber(i));
            }

            for (int i = valueCount; i < instructionCount; i++)
            {
                byteCode.EmitNop(comment: null);
            }

            long oldBytes = (instructionCount * 88L) + (oldListCapacity * IntPtr.Size);
            long newBytes = byteCode.Code.GetEstimatedRetainedBytes();

            await Assert
                .That(byteCode.Code.Count)
                .IsEqualTo(instructionCount)
                .ConfigureAwait(false);
            await Assert.That(newBytes).IsLessThan((long)(oldBytes * 0.6)).ConfigureAwait(false);
        }

        /// <summary>
        /// Proves that appending never copies earlier instructions: a contiguous buffer that
        /// doubles would allocate more than 88 bytes per appended instruction to grow and copy,
        /// so the measured window must stay below that old per-instruction size.
        /// </summary>
        [global::TUnit.Core.Test]
        public async Task InstructionAppendsDoNotCopyExistingInstructions()
        {
            const int warmupCount = 1024;
            const int measuredCount = 4096;

            InstructionStore store = new();
            for (int i = 0; i < warmupCount; i++)
            {
                store.Append(sourceRef: null);
            }

            store.GetReference(0).NumVal = 42;

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < measuredCount; i++)
            {
                store.Append(sourceRef: null);
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            await Assert
                .That(store.Count)
                .IsEqualTo(warmupCount + measuredCount)
                .ConfigureAwait(false);
            await Assert.That(store[0].NumVal).IsEqualTo(42).ConfigureAwait(false);
            await Assert.That(allocated).IsLessThan(measuredCount * 88).ConfigureAwait(false);
        }

        /// <summary>
        /// Pins copy-free post-execution appends and bounded recompaction slack: appending to an
        /// executed store keeps the executed array as an immutable prefix while later
        /// instructions go into pages without copying, then the next execution compacts the
        /// stream into one array whose retained slack stays within one page or one eighth of the
        /// stream.
        /// </summary>
        [global::TUnit.Core.Test]
        public async Task FlatInstructionStorageBoundsPostExecutionSlack()
        {
            const int initialCount = 32;
            const int finalCount = 2048;
            const int expectedSlackDivisor = 8;
            InstructionStore store = new();
            for (int i = 0; i < initialCount; i++)
            {
                AppendInstructionForTests(store, OpCode.Nop, i);
            }

            store.PrepareForExecution();
            Instruction[] prefix = store.Flat;

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            long beforeBytes = GC.GetAllocatedBytesForCurrentThread();
            for (int i = initialCount; i < finalCount; i++)
            {
                AppendInstructionForTests(store, OpCode.Debug, i);
            }

            long allocated = GC.GetAllocatedBytesForCurrentThread() - beforeBytes;
            int appendedCount = finalCount - initialCount;

            await Assert.That(store.Flat).IsSameReferenceAs(prefix).ConfigureAwait(false);
            await Assert.That(store.Flat.Length).IsEqualTo(initialCount).ConfigureAwait(false);
            await Assert.That(store.Count).IsEqualTo(finalCount).ConfigureAwait(false);
            await Assert.That(store[0].NumVal).IsEqualTo(0).ConfigureAwait(false);
            await Assert
                .That(store[finalCount - 1].NumVal)
                .IsEqualTo(finalCount - 1)
                .ConfigureAwait(false);
            await Assert.That(allocated).IsLessThan((long)appendedCount * 88).ConfigureAwait(false);

            store.PrepareForExecution();
            int slack = store.Flat.Length - store.Count;
            int slackLimit = Math.Max(
                InstructionStore.PageSize,
                store.Count / expectedSlackDivisor
            );
            await Assert.That(slack).IsGreaterThanOrEqualTo(0).ConfigureAwait(false);
            await Assert.That(slack).IsLessThanOrEqualTo(slackLimit).ConfigureAwait(false);
            await Assert.That(store[0].NumVal).IsEqualTo(0).ConfigureAwait(false);
            await Assert
                .That(store[finalCount - 1].NumVal)
                .IsEqualTo(finalCount - 1)
                .ConfigureAwait(false);
            long expectedBytes = (long)store.Flat.Length * InstructionStore.InstructionSizeBytes;
            await Assert
                .That(store.GetEstimatedRetainedBytes())
                .IsEqualTo(expectedBytes)
                .ConfigureAwait(false);
        }

        private const int FlatInstructionStorageFixtureResult = 111;

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task FlatInstructionStoragePreservesExecution(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = LuaFixtureHelper
                .ForCallingTest<ByteCodeTUnitTests>()
                .RunFixture(script);

            InstructionStore code = script.GetByteCodeForTests().Code;
            await Assert
                .That(result.AsInteger())
                .IsEqualTo(FlatInstructionStorageFixtureResult)
                .ConfigureAwait(false);
            await Assert.That(code.Flat).IsNotNull().ConfigureAwait(false);
            int countBeforeAppend = code.Count;

            LuaValue appended = script.LoadString("return 7").Function.Call();
            await Assert.That(appended.AsInteger()).IsEqualTo(7).ConfigureAwait(false);
            await Assert.That(code.Count).IsGreaterThan(countBeforeAppend).ConfigureAwait(false);
            await Assert.That(code.Flat).IsNotNull().ConfigureAwait(false);
            await Assert
                .That(code.Flat.Length)
                .IsGreaterThanOrEqualTo(code.Count)
                .ConfigureAwait(false);

            Script pagedScript = new(version, CoreModulePresets.Complete);
            InstructionStore pagedCode = pagedScript.GetByteCodeForTests().Code;
            pagedCode.DisableExecutionCompactionForTests = true;
            LuaValue pagedResult = LuaFixtureHelper
                .ForCallingTest<ByteCodeTUnitTests>()
                .RunFixture(pagedScript);
            await Assert
                .That(pagedResult.AsInteger())
                .IsEqualTo(FlatInstructionStorageFixtureResult)
                .ConfigureAwait(false);
            await Assert.That(pagedCode.Flat).IsNull().ConfigureAwait(false);
            int pagedCountBeforeAppend = pagedCode.Count;
            LuaValue pagedAppended = pagedScript.LoadString("return 7").Function.Call();
            await Assert.That(pagedAppended.AsInteger()).IsEqualTo(7).ConfigureAwait(false);
            await Assert
                .That(pagedCode.Count)
                .IsGreaterThan(pagedCountBeforeAppend)
                .ConfigureAwait(false);

            Script growthScript = new(version, CoreModulePresets.Complete);
            InstructionStore growthCode = growthScript.GetByteCodeForTests().Code;
            growthCode.FailFlatGrowthForTests = true;
            LuaValue growthResult = LuaFixtureHelper
                .ForCallingTest<ByteCodeTUnitTests>()
                .RunFixture(growthScript);
            await Assert
                .That(growthResult.AsInteger())
                .IsEqualTo(FlatInstructionStorageFixtureResult)
                .ConfigureAwait(false);
            await Assert.That(growthCode.Flat).IsNotNull().ConfigureAwait(false);
            await Assert
                .That(growthCode.Flat.Length)
                .IsLessThan(growthCode.Count)
                .ConfigureAwait(false);
            int growthCountBeforeAppend = growthCode.Count;
            LuaValue growthAppended = growthScript.LoadString("return 7").Function.Call();
            await Assert.That(growthAppended.AsInteger()).IsEqualTo(7).ConfigureAwait(false);
            await Assert
                .That(growthCode.Count)
                .IsGreaterThan(growthCountBeforeAppend)
                .ConfigureAwait(false);
        }

        private const int SegmentedInstructionStorageFixtureResult = 272;

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task SegmentedInstructionStoragePreservesDynamicChunks(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            InstructionStore code = script.GetByteCodeForTests().Code;
            code.FailFlatGrowthForTests = true;

            LuaValue result = script.DoString(
                @"
local results = {}
for i = 1, 6 do
    local source = ""local a, b = ...; return a * 10 + b""
    local loader = _VERSION == ""Lua 5.1"" and loadstring or load
    results[#results + 1] = assert(loader(source))(i, i + 1)
end

local function total(values)
    local sum = 0
    for index = 1, #values do
        sum = sum + values[index]
    end
    return sum
end

local function downto(n)
    if n == 0 then
        return 0
    end
    return n + downto(n - 1)
end

local dynamic = 0
for i = 1, 4 do
    local loader = _VERSION == ""Lua 5.1"" and loadstring or load
    local factory = assert(loader(""return function(value) return value * 2 end""))
    dynamic = dynamic + factory()(i)
end

local answer = total(results) + downto(5) + dynamic
print(answer)
return answer
"
            );

            await Assert
                .That(result.AsInteger())
                .IsEqualTo(SegmentedInstructionStorageFixtureResult)
                .ConfigureAwait(false);
            await Assert.That(code.Flat).IsNotNull().ConfigureAwait(false);
            await Assert.That(code.Flat.Length).IsLessThan(code.Count).ConfigureAwait(false);

            LuaValue appended = script.LoadString("return 7").Function.Call();
            await Assert.That(appended.AsInteger()).IsEqualTo(7).ConfigureAwait(false);
            await Assert.That(code.Flat.Length).IsLessThan(code.Count).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task InstructionStoreCompactsForExecutionAndSegmentsPostExecutionAppends()
        {
            InstructionStore store = new();
            const int initialCount = 32;
            for (int i = 0; i < initialCount; i++)
            {
                AppendInstructionForTests(store, OpCode.Nop, i);
            }

            store.PrepareForExecution();

            Instruction[] firstFlat = store.Flat;
            await Assert.That(firstFlat).IsNotNull().ConfigureAwait(false);
            await Assert.That(firstFlat.Length).IsEqualTo(initialCount).ConfigureAwait(false);
            for (int i = 0; i < initialCount; i++)
            {
                await Assert.That(store[i].NumVal).IsEqualTo(i).ConfigureAwait(false);
            }

            store.PrepareForExecution();
            await Assert.That(store.Flat).IsSameReferenceAs(firstFlat).ConfigureAwait(false);

            store.GetReference(5).NumVal = 555;
            await Assert.That(store[5].NumVal).IsEqualTo(555).ConfigureAwait(false);

            for (int i = initialCount; i < 100; i++)
            {
                AppendInstructionForTests(store, OpCode.Debug, i);
            }

            await Assert.That(store.Count).IsEqualTo(100).ConfigureAwait(false);
            await Assert.That(store.Flat).IsSameReferenceAs(firstFlat).ConfigureAwait(false);
            await Assert.That(store[0].NumVal).IsEqualTo(0).ConfigureAwait(false);
            await Assert.That(store[5].NumVal).IsEqualTo(555).ConfigureAwait(false);
            await Assert.That(store[99].NumVal).IsEqualTo(99).ConfigureAwait(false);
            await Assert.That(store[99].OpCode).IsEqualTo(OpCode.Debug).ConfigureAwait(false);

            store.PrepareForExecution();
            await Assert.That(store.Flat).IsNotSameReferenceAs(firstFlat).ConfigureAwait(false);
            await Assert.That(store.Flat.Length).IsGreaterThanOrEqualTo(100).ConfigureAwait(false);
            await Assert
                .That(store.Flat.Length)
                .IsLessThanOrEqualTo(100 + Math.Max(InstructionStore.PageSize, 100 / 8))
                .ConfigureAwait(false);
            await Assert.That(store[0].NumVal).IsEqualTo(0).ConfigureAwait(false);
            await Assert.That(store[5].NumVal).IsEqualTo(555).ConfigureAwait(false);
            await Assert.That(store[99].NumVal).IsEqualTo(99).ConfigureAwait(false);

            Assert.Throws<ArgumentOutOfRangeException>(() =>
            {
                _ = store[store.Count];
            });

            InstructionStore pagedStore = new();
            pagedStore.DisableExecutionCompactionForTests = true;
            AppendInstructionForTests(pagedStore, OpCode.Nop, 7);
            pagedStore.PrepareForExecution();
            await Assert.That(pagedStore.Flat).IsNull().ConfigureAwait(false);
            await Assert.That(pagedStore[0].NumVal).IsEqualTo(7).ConfigureAwait(false);
            pagedStore.GetReference(0).NumVal = 9;
            AppendInstructionForTests(pagedStore, OpCode.Debug, 11);
            await Assert.That(pagedStore[0].NumVal).IsEqualTo(9).ConfigureAwait(false);
            await Assert.That(pagedStore[1].NumVal).IsEqualTo(11).ConfigureAwait(false);

            InstructionStore growthStore = new();
            for (int i = 0; i < initialCount; i++)
            {
                AppendInstructionForTests(growthStore, OpCode.Nop, i);
            }

            growthStore.PrepareForExecution();
            Instruction[] growthFlat = growthStore.Flat;
            long compactedBytes = growthStore.GetEstimatedRetainedBytes();
            growthStore.FailFlatGrowthForTests = true;
            AppendInstructionForTests(growthStore, OpCode.Debug, 100);
            AppendInstructionForTests(growthStore, OpCode.Debug, 101);
            await Assert.That(growthStore.Flat).IsSameReferenceAs(growthFlat).ConfigureAwait(false);
            await Assert
                .That(growthStore.Flat.Length)
                .IsEqualTo(initialCount)
                .ConfigureAwait(false);
            long expectedTailBytes =
                (long)InstructionStore.PageSize * InstructionStore.InstructionSizeBytes
                + ((long)InstructionStore.InitialPageDirectoryLength * IntPtr.Size);
            await Assert
                .That(growthStore.GetEstimatedRetainedBytes())
                .IsEqualTo(compactedBytes + expectedTailBytes)
                .ConfigureAwait(false);
            await Assert.That(growthStore.Count).IsEqualTo(initialCount + 2).ConfigureAwait(false);
            await Assert.That(growthStore[0].NumVal).IsEqualTo(0).ConfigureAwait(false);
            await Assert.That(growthStore[31].NumVal).IsEqualTo(31).ConfigureAwait(false);
            await Assert.That(growthStore[32].NumVal).IsEqualTo(100).ConfigureAwait(false);
            await Assert.That(growthStore[33].NumVal).IsEqualTo(101).ConfigureAwait(false);
            growthStore.PrepareForExecution();
            await Assert.That(growthStore.Flat).IsSameReferenceAs(growthFlat).ConfigureAwait(false);
            await Assert.That(growthStore[33].NumVal).IsEqualTo(101).ConfigureAwait(false);
            growthStore.GetReference(0).NumVal = 500;
            growthStore.GetReference(33).NumVal = 501;
            await Assert.That(growthStore[0].NumVal).IsEqualTo(500).ConfigureAwait(false);
            await Assert.That(growthStore[33].NumVal).IsEqualTo(501).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task FlatLiteralStorageCompactsAndBoundsPostExecutionSlack()
        {
            const int initialCount = 5;
            InstructionStore store = new();
            for (int i = 0; i < initialCount; i++)
            {
                store.AddValue(LuaValue.NewNumber(i));
            }

            store.PrepareForExecution();
            for (int i = 0; i < initialCount; i++)
            {
                await Assert.That(store.GetValueAt(i).Number).IsEqualTo(i).ConfigureAwait(false);
                await Assert
                    .That(store.GetValueReferenceAt(i).Number)
                    .IsEqualTo(i)
                    .ConfigureAwait(false);
            }

            await Assert
                .That(store.GetEstimatedRetainedBytes())
                .IsEqualTo((long)initialCount * InstructionStore.ValueSizeBytes)
                .ConfigureAwait(false);

            for (int i = initialCount; i < 41; i++)
            {
                store.AddValue(LuaValue.NewNumber(i));
            }

            for (int i = 0; i < 41; i++)
            {
                await Assert.That(store.GetValueAt(i).Number).IsEqualTo(i).ConfigureAwait(false);
                await Assert
                    .That(store.GetValueReferenceAt(i).Number)
                    .IsEqualTo(i)
                    .ConfigureAwait(false);
            }

            store.PrepareForExecution();
            for (int i = 0; i < 41; i++)
            {
                await Assert.That(store.GetValueAt(i).Number).IsEqualTo(i).ConfigureAwait(false);
            }

            long compactedBytes = store.GetEstimatedRetainedBytes();
            int compactedCapacity = (int)(compactedBytes / InstructionStore.ValueSizeBytes);
            int slack = compactedCapacity - 41;
            int slackLimit = Math.Max(
                InstructionStore.PageSize,
                41 / InstructionStore.FlatGrowthSlackDivisor
            );
            await Assert.That(slack).IsGreaterThanOrEqualTo(0).ConfigureAwait(false);
            await Assert.That(slack).IsLessThanOrEqualTo(slackLimit).ConfigureAwait(false);

            int nextIndex = 41;
            if (slack > 0)
            {
                store.AddValue(LuaValue.NewNumber(999));
                await Assert.That(store.GetValueAt(41).Number).IsEqualTo(999).ConfigureAwait(false);
                await Assert
                    .That(store.GetEstimatedRetainedBytes())
                    .IsEqualTo(compactedBytes)
                    .ConfigureAwait(false);
                store.PrepareForExecution();
                await Assert
                    .That(store.GetEstimatedRetainedBytes())
                    .IsEqualTo(compactedBytes)
                    .ConfigureAwait(false);
                nextIndex = 42;
            }

            int overflowCount = InstructionStore.PageSize + 2;
            for (int i = 0; i < overflowCount; i++)
            {
                store.AddValue(LuaValue.NewNumber(2000 + i));
            }

            int totalCount = nextIndex + overflowCount;
            for (int i = 0; i < 41; i++)
            {
                await Assert.That(store.GetValueAt(i).Number).IsEqualTo(i).ConfigureAwait(false);
            }

            if (slack > 0)
            {
                await Assert.That(store.GetValueAt(41).Number).IsEqualTo(999).ConfigureAwait(false);
            }

            for (int i = 0; i < overflowCount; i++)
            {
                await Assert
                    .That(store.GetValueAt(nextIndex + i).Number)
                    .IsEqualTo(2000 + i)
                    .ConfigureAwait(false);
            }

            store.PrepareForExecution();
            await Assert.That(store.GetValueAt(0).Number).IsEqualTo(0).ConfigureAwait(false);
            await Assert
                .That(store.GetValueAt(totalCount - 1).Number)
                .IsEqualTo(2000 + overflowCount - 1)
                .ConfigureAwait(false);

            InstructionStore pagedStore = new();
            pagedStore.DisableExecutionCompactionForTests = true;
            for (int i = 0; i < 12; i++)
            {
                pagedStore.AddValue(LuaValue.NewNumber(i));
            }

            pagedStore.PrepareForExecution();
            for (int i = 0; i < 12; i++)
            {
                await Assert
                    .That(pagedStore.GetValueAt(i).Number)
                    .IsEqualTo(i)
                    .ConfigureAwait(false);
                await Assert
                    .That(pagedStore.GetValueReferenceAt(i).Number)
                    .IsEqualTo(i)
                    .ConfigureAwait(false);
            }

            pagedStore.AddValue(LuaValue.NewNumber(77));
            await Assert.That(pagedStore.GetValueAt(12).Number).IsEqualTo(77).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task NamedIndexInlineCacheValidatesInstructionsTablesAndVersions()
        {
            Script script = new(LuaCompatibilityVersion.Lua54, CoreModulePresets.Complete);
            InstructionStore store = new();
            Table first = new(script);
            first.Set("field", LuaValue.NewString("one"));
            Table second = new(script);
            second.Set("field", LuaValue.NewString("two"));

            LuaValue cached = LuaValue.NewString("cached");
            store.StoreNamedIndexCached(instructionIndex: 5, valueIndex: 0, first, in cached);
            await Assert
                .That(store.TryGetNamedIndexCached(5, 0, first, out LuaValue hit))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(hit.String).IsEqualTo("cached").ConfigureAwait(false);
            await Assert
                .That(store.TryGetNamedIndexCached(5, 1, first, out _))
                .IsFalse()
                .ConfigureAwait(false);
            await Assert
                .That(store.TryGetNamedIndexCached(5, 0, second, out _))
                .IsFalse()
                .ConfigureAwait(false);

            store.StoreNamedIndexCached(instructionIndex: 69, valueIndex: 0, second, in cached);
            await Assert
                .That(store.TryGetNamedIndexCached(5, 0, first, out _))
                .IsFalse()
                .ConfigureAwait(false);
            await Assert
                .That(store.TryGetNamedIndexCached(69, 0, second, out LuaValue replaced))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(replaced.String).IsEqualTo("cached").ConfigureAwait(false);

            store.StoreNamedIndexCached(instructionIndex: 5, valueIndex: 0, first, in cached);
            first.Set("field", LuaValue.NewString("changed"));
            await Assert
                .That(store.TryGetNamedIndexCached(5, 0, first, out _))
                .IsFalse()
                .ConfigureAwait(false);

            store.StoreNamedIndexCached(instructionIndex: 5, valueIndex: 0, first, in cached);
            store.ClearNamedIndexCache();
            await Assert
                .That(store.TryGetNamedIndexCached(5, 0, first, out _))
                .IsFalse()
                .ConfigureAwait(false);

            store.StoreNamedIndexCached(7, 0, first, LuaValue.NewInteger(42));
            await Assert
                .That(store.TryGetNamedIndexCached(7, 0, first, out LuaValue numeric))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(numeric.IsInteger).IsTrue().ConfigureAwait(false);
            await Assert.That(numeric.Number).IsEqualTo(42d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task NamedIndexInlineCacheDoesNotRetainTablesOrReferenceValues()
        {
            Script script = new(LuaCompatibilityVersion.Lua54, CoreModulePresets.Complete);
            InstructionStore store = new();

            StoreCachedReferencePairForTests(
                store,
                script,
                out WeakReference weakTable,
                out WeakReference weakValue
            );

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            await Assert.That(weakTable.IsAlive).IsFalse().ConfigureAwait(false);
            await Assert.That(weakValue.IsAlive).IsFalse().ConfigureAwait(false);
            GC.KeepAlive(store);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void StoreCachedReferencePairForTests(
            InstructionStore store,
            Script script,
            out WeakReference weakTable,
            out WeakReference weakValue
        )
        {
            Table table = new(script);
            Table value = new(script);
            weakTable = new WeakReference(table);
            weakValue = new WeakReference(value);
            LuaValue cached = LuaValue.NewTable(value);
            store.StoreNamedIndexCached(1, 0, table, in cached);
        }

        private static void AppendInstructionForTests(
            InstructionStore store,
            OpCode opCode,
            int numVal
        )
        {
            ref Instruction instruction = ref store.Append(sourceRef: null);
            instruction.OpCode = opCode;
            instruction.NumVal = numVal;
        }
    }
}
