namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using global::TUnit.Core;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Debugging;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Interpreter.Sandboxing;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.LuaFixtures;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.Scopes;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    /// <summary>
    /// Pins the compiler folds that keep redundant instructions out of the dispatch loop:
    /// <c>and</c>/<c>or</c> left operands adjust at the short-circuit jump, a last <c>if</c> block
    /// without an <c>else</c> has no fall-through jump, and a function entry fuses its
    /// <c>Meta</c> marker with <c>BeginFn</c> only when no debugger observes the separate steps.
    /// </summary>
    internal sealed class CompilerDispatchFoldingTUnitTests
    {
        [Test]
        [AllLuaVersions]
        public async Task AndOrLeftCallOperandHasNoScalarDispatch(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            script.LoadString(
                @"local function f() return 1, 2 end
local x = f() or 0
return x"
            );

            InstructionStore code = script.GetByteCodeForTests().Code;
            int shortCircuit = -1;
            for (int index = 0; index < code.Count; index++)
            {
                if (code[index].OpCode == OpCode.JtOrPop)
                {
                    shortCircuit = index;
                    break;
                }
            }

            await Assert.That(shortCircuit).IsGreaterThan(0).ConfigureAwait(false);
            await Assert
                .That(code[shortCircuit - 1].OpCode)
                .IsEqualTo(OpCode.Call)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task SingleLocalAssignmentsEmitFusedStorePop(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            script.LoadString(
                @"local x = 1
x = x + 1
local a, b = 2, 3
return x, a, b"
            );

            InstructionStore code = script.GetByteCodeForTests().Code;
            int fusedStores = 0;
            for (int index = 0; index < code.Count; index++)
            {
                if (code[index].OpCode == OpCode.StoreLclPop)
                {
                    fusedStores++;
                    await Assert
                        .That(index + 1 < code.Count ? code[index + 1].OpCode : OpCode.Invalid)
                        .IsNotEqualTo(OpCode.Pop)
                        .ConfigureAwait(false);
                }
            }

            await Assert.That(fusedStores).IsGreaterThanOrEqualTo(2).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task SingleTargetLocalIndexedWriteEmitsFusedIndexSet(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            script.LoadString(
                """
                local values = {}
                local index = 1
                values[index] = 1
                values[index], index = 2, 2
                return values
                """
            );

            InstructionStore code = script.GetByteCodeForTests().Code;
            int fusedWrites = 0;
            int stackWrites = 0;
            for (int index = 0; index < code.Count; index++)
            {
                if (code[index].OpCode != OpCode.IndexSet)
                {
                    continue;
                }

                if (code[index].Symbol != null)
                {
                    fusedWrites++;
                    await Assert.That(code[index].HasValue).IsFalse().ConfigureAwait(false);
                    await Assert.That(code[index].NumVal).IsGreaterThan(0).ConfigureAwait(false);
                    await Assert.That(code[index].NumVal2).IsEqualTo(0).ConfigureAwait(false);
                }
                else
                {
                    stackWrites++;
                }
            }

            await Assert.That(fusedWrites).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(stackWrites).IsEqualTo(1).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task ParenthesizedScalarAndLocalStore(LuaCompatibilityVersion version)
        {
            const string expected = "ok";
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task NumericForAndNamedFieldWrites(LuaCompatibilityVersion version)
        {
            const string expected = "ok";
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task IfWithoutElseHasNoFallthroughJump(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            script.LoadString(
                @"local a = true
local b = 0
if a then b = 1 end
return b"
            );

            InstructionStore code = script.GetByteCodeForTests().Code;
            bool hasUnconditionalJump = false;
            for (int index = 0; index < code.Count; index++)
            {
                if (code[index].OpCode == OpCode.Jump)
                {
                    hasUnconditionalJump = true;
                    break;
                }
            }

            await Assert.That(hasUnconditionalJump).IsFalse().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task IfWithElseKeepsJumpOverTheElseBlock(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            script.LoadString(
                @"local a = true
local b = 0
if a then b = 1 else b = 2 end
return b"
            );

            InstructionStore code = script.GetByteCodeForTests().Code;
            bool hasUnconditionalJump = false;
            for (int index = 0; index < code.Count; index++)
            {
                if (code[index].OpCode == OpCode.Jump)
                {
                    hasUnconditionalJump = true;
                    break;
                }
            }

            await Assert.That(hasUnconditionalJump).IsTrue().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task FoldedDispatchPreservesResults(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = LuaFixtureHelper
                .ForCallingTest<CompilerDispatchFoldingTUnitTests>()
                .RunFixture(script);

            await Assert
                .That(result.String)
                .IsEqualTo("1|1|1|fallback|18|20")
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task PlainAndInstrumentedDispatchLoopsAgree(LuaCompatibilityVersion version)
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            fixtures.RunFixture(debuggerInstrumented);

            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo("55|5|12|false|7|9|11")
                .ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(string.Join("\n", plainOutput))
                .ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(string.Join("\n", plainOutput))
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task ArgumentsLoopsTablesAndYieldsMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();
            const string Expected =
                "1:42|1:7|1:123|4:9:3:x:z|4:4:1:5:nil|4:nil:0:nil:nil|ab|30|30|"
                + "9|7|12|9|1|20|0|2:1:2|6:1:2:3:4:5:6|2:4:5|0|1:done";

            Script plain = new(version, CoreModulePresets.Complete);
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(Expected).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task HotPathResumeAndTableSemantics(LuaCompatibilityVersion version)
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();
            const string Expected =
                "true/1:yielded|true/3:done:1:7|false|true/7:a:2:true:nil:5:6:7|"
                + "start:0;resumed:7:1:2:3:4:5:6:7|7/11/5/51/7/9/y|25/3|10/20/3|"
                + "a+b/3/1,2,3/4/function/function/function";

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task CallbackArgumentViewsAndCoroutineEntryMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();
            const string Expected =
                "z-in:2:seed:2|z-r1:1:true|z-out:0|z-r2:2:true:done|"
                + "z-r3:2:false:cannot resume dead coroutine|one-in:2:seed:2|one-r1:2:true:y|one-out:1:r|"
                + "one-r2:3:true:done:r|one-r3:2:false:cannot resume dead coroutine|two-three-in:2:seed:2|"
                + "two-three-r1:3:true:a:2|two-three-out:3:x:y:z|two-three-r2:5:true:done:x:y:z|"
                + "two-three-r3:2:false:cannot resume dead coroutine|three-zero-in:2:seed:2|"
                + "three-zero-r1:4:true:a:2:true|three-zero-out:0|three-zero-r2:2:true:done|"
                + "three-zero-r3:2:false:cannot resume dead coroutine|four-five-in:2:seed:2|"
                + "four-five-r1:5:true:1:2:3:4|four-five-out:5:a:b:c:d:e|"
                + "four-five-r2:7:true:done:a:b:c:d:e|four-five-r3:2:false:cannot resume dead coroutine|"
                + "six-seven-in:2:seed:2|six-seven-r1:8:true:a:b:c:d:e:f:g|"
                + "six-seven-out:7:10:20:30:40:50:60:70|six-seven-r2:9:true:done:10:20:30:40:50:60:70|"
                + "six-seven-r3:2:false:cannot resume dead coroutine|tuple-in:0|tuple-r1:5:true:p:2:nil:4|"
                + "tuple-out:4:p:2:nil:4|tuple-r2:1:true|void-out:2:nil:nil|tuple-r3:2:true:tuple-done|"
                + "gsub:x[1]y[2]:1,2|bcde|cd|ABC|n=7|a+b+c|1,2,3|7|1|3|b|12.5|3|false";

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task HotPathFallbacksMatchAcrossDispatchModes(LuaCompatibilityVersion version)
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();
            string expected = version
                is LuaCompatibilityVersion.Lua54
                    or LuaCompatibilityVersion.Lua55
                ? "3|true|15|12|17|false|3|9|true|41|3|3|11|11|nil|12|true|11|second,first|1,2,3"
                : "3|true|15|12|17|false|3|9|true|41|3|3|11|11|nil|12|true|11";

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task HotPathHelpersMatchAcrossDispatchModes(LuaCompatibilityVersion version)
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();
            const string Expected =
                "9|4|a/nil/nil|a/b/c|1:0:nil|1:2:2|nil/nil/nil|7/nil/nil|7/8/nil|true:5|true:12|21|1|22|2|31|31|2|40|21|3|10|20|30|20|99|99|true|11|7|7|12|13|true|true|5|1|6|1|7|2|8|2|123|456";

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task FourArgumentCallAndVoidReturnDispatchMatchesAcrossModes(
            LuaCompatibilityVersion version
        )
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();
            const string Expected =
                "1:2:3:4|1:2:3:nil|100|10|12342|true|false|true|false|true|false|7|true|lt|le|other";

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task RecursiveCallAndComparisonDispatchMatchesAcrossModes(
            LuaCompatibilityVersion version
        )
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();
            const string Expected =
                "true|false|false|true|true|false|true|false|true|false|true|false|true|false|true|true|lt|lt|le|eq|other|gt|55|1|x|true|nil|nil|1:2|1:nil|nil:nil|1:2|10:20|10|true|false|true|true|false";

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task FixedArityArgumentBindingMatchesAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();
            const string Expected =
                "1:2:3:4|a:b:c:d|true:false:nil:0|1:2:3:nil|60|30|0|1234|abcd|10:20:30:40|1:10:20:30|1:2:3:4:2|1:2:3:nil:0";

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task LocalBaseIndexFusionMatchesAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();
            const string Expected =
                "1|10|1|2:11|1|3|5|7|8|9|21|21|22|true|31|41|6|0:7|10:2|101|51|true|0:8|0:9|12|13|14|43|7|2:7|false|5|15|16|17:18";

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
        }

        private const string ArithmeticAndIndexHelpersPrefix =
            "7|true|true|1|true|true|sub|mul|div|mod|pow|unm|sub,mul,div,mod,pow,unm|false|false|false|false|false|false|false|true|true|true|false|true|true|true|true|true|false|false|1|1|2|2|3|3|5:7:9|21|22|true|31|32|3|10,20,30,40|10,40|3,2,1|true";

        private const string ArithmeticAndIndexHelpers53Suffix =
            "|3:-4:1:7:6:-1:16:9223372036854775804|11:12:13:14:15:16:17|-8:3:3";

        [Test]
        [AllLuaVersions]
        public async Task ArithmeticAndIndexHelpersMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();
            string expected = version
                is LuaCompatibilityVersion.Lua53
                    or LuaCompatibilityVersion.Lua54
                    or LuaCompatibilityVersion.Lua55
                ? ArithmeticAndIndexHelpersPrefix + ArithmeticAndIndexHelpers53Suffix
                : ArithmeticAndIndexHelpersPrefix;

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
        }

        private const string HotPathSlowPathsExpected =
            "7|4|42|true|1|true|true|true|0.5|true|5|-2.5|13|sub|mul|div|mod|pow|unm|add,sub,mul,div,mod,pow,unm|false|false|true|true|true|true|true|true|10:11,20:22,30:33,40:44,50:55|100,200,300|5,3,1|true|0|3,13|hit|hit|hit|hit|THREE|four|big|7|3";

        [Test]
        [AllLuaVersions]
        public async Task HotPathSlowPathsMatchAcrossDispatchModes(LuaCompatibilityVersion version)
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert
                .That(plainResult.String)
                .IsEqualTo(HotPathSlowPathsExpected)
                .ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(HotPathSlowPathsExpected)
                .ConfigureAwait(false);
            await Assert
                .That(instrumentedResult.String)
                .IsEqualTo(HotPathSlowPathsExpected)
                .ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(HotPathSlowPathsExpected)
                .ConfigureAwait(false);
            await Assert
                .That(debuggerResult.String)
                .IsEqualTo(HotPathSlowPathsExpected)
                .ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(HotPathSlowPathsExpected)
                .ConfigureAwait(false);
        }

        private const string ArithmeticStackShapesExpected =
            "3|-3|42|true|1|true|-5|7|-2.5|true|true|true|true|true|true|true|true|true|true|true|false|30|10|8|3|true|1|3:12|add|sub|mul|div|mod|pow|unm|add,sub,mul,div,mod,pow,unm|false|2|100|15";

        [Test]
        [AllLuaVersions]
        public async Task ArithmeticStackShapesMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert
                .That(plainResult.String)
                .IsEqualTo(ArithmeticStackShapesExpected)
                .ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(ArithmeticStackShapesExpected)
                .ConfigureAwait(false);
            await Assert
                .That(instrumentedResult.String)
                .IsEqualTo(ArithmeticStackShapesExpected)
                .ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(ArithmeticStackShapesExpected)
                .ConfigureAwait(false);
            await Assert
                .That(debuggerResult.String)
                .IsEqualTo(ArithmeticStackShapesExpected)
                .ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(ArithmeticStackShapesExpected)
                .ConfigureAwait(false);
        }

        private const string EqualityFastPathsExpected =
            "true|false|true|true|true|false|false|true|false|true|false|true|false|false|true|false|false|true|false|2|true|0|65";

        [Test]
        [AllLuaVersions]
        public async Task EqualityFastPathsMatchAcrossDispatchModes(LuaCompatibilityVersion version)
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert
                .That(plainResult.String)
                .IsEqualTo(EqualityFastPathsExpected)
                .ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(EqualityFastPathsExpected)
                .ConfigureAwait(false);
            await Assert
                .That(instrumentedResult.String)
                .IsEqualTo(EqualityFastPathsExpected)
                .ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(EqualityFastPathsExpected)
                .ConfigureAwait(false);
            await Assert
                .That(debuggerResult.String)
                .IsEqualTo(EqualityFastPathsExpected)
                .ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(EqualityFastPathsExpected)
                .ConfigureAwait(false);
        }

        private const string ComparisonAndBitwiseCommonExpected =
            "true|true|false|true|true|true|false|true|true|false|false|false|false|false|false|true|true|true|false|true|true|true|false|lt,lt,le,le,lt,le";

        private const string ComparisonAndBitwise53Suffix =
            "|1:7:6:-1:16:9223372036854775804:1:false:1:21:22:23:24:25:26:band,bor,bxor,bnot,shl,shr";

        private const string ComparisonAndBitwise54Suffix =
            "|1:7:6:-1:16:9223372036854775804:1:false:error:21:22:23:24:25:26:band,bor,bxor,bnot,shl,shr";

        [Test]
        [AllLuaVersions]
        public async Task ComparisonAndBitwiseFastPathsMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            string expected = version switch
            {
                LuaCompatibilityVersion.Lua51 or LuaCompatibilityVersion.Lua52 =>
                    ComparisonAndBitwiseCommonExpected,
                LuaCompatibilityVersion.Lua53 => ComparisonAndBitwiseCommonExpected
                    + ComparisonAndBitwise53Suffix,
                _ => ComparisonAndBitwiseCommonExpected + ComparisonAndBitwise54Suffix,
            };

            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task DebuggerAttachedFromAnotherThreadDuringPlainLoopSwitchesToInstrumentedLoop(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            SteppingDebugger debugger = new();
            using ManualResetEventSlim callbackEntered = new(false);
            using ManualResetEventSlim attachCompleted = new(false);
            int callbackCount = 0;
            script.Globals["probe"] = LuaValue.NewCallback(
                (_, _) =>
                {
                    if (Interlocked.Increment(ref callbackCount) == 1)
                    {
                        callbackEntered.Set();
                        attachCompleted.Wait(TimeSpan.FromSeconds(10));
                    }

                    return LuaValue.FromInteger(1);
                }
            );

            Task<LuaValue> run = Task.Factory.StartNew(
                () =>
                    script.DoString(
                        @"local sum = 0
for i = 1, 64 do
    sum = sum + probe()
end
return sum"
                    ),
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default
            );

            using (DeferredActionScope.Run(() => attachCompleted.Set()))
            {
                bool entered = callbackEntered.Wait(TimeSpan.FromSeconds(30));
                await Assert.That(entered).IsTrue().ConfigureAwait(false);
                script.AttachDebugger(debugger);
            }

            LuaValue result = await run.ConfigureAwait(false);
            await Assert.That(result.AsInteger()).IsEqualTo(64).ConfigureAwait(false);
            await Assert.That(callbackCount).IsEqualTo(64).ConfigureAwait(false);
            await Assert.That(debugger.Visited.Count).IsGreaterThan(0).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task DebuggerAttachedFromIndexMetamethodCallbackSwitchesToInstrumentedLoop(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            SteppingDebugger debugger = new();
            int attachCount = 0;
            script.Globals["index_callback"] = LuaValue.NewCallback(
                (_, _) =>
                {
                    attachCount++;
                    script.AttachDebugger(debugger);
                    return LuaValue.FromInteger(42);
                }
            );

            LuaValue result = script.DoString(
                @"local target = setmetatable({}, { __index = index_callback })
local value = target.missing
return value"
            );

            await Assert.That(attachCount).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(result.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
            await Assert.That(debugger.Visited.Count).IsGreaterThan(0).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task DebuggerAttachedFromHostCallbackSwitchesToInstrumentedLoop(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            SteppingDebugger debugger = new();
            int attachCount = 0;
            script.Globals["attach"] = LuaValue.NewCallback(
                (_, _) =>
                {
                    attachCount++;
                    script.AttachDebugger(debugger);
                    return LuaValue.Nil;
                }
            );

            LuaValue result = LuaFixtureHelper
                .ForCallingTest<CompilerDispatchFoldingTUnitTests>()
                .RunFixture(script);

            await Assert.That(attachCount).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(result.Number).IsEqualTo(3).ConfigureAwait(false);
            await Assert.That(debugger.Visited.Count).IsGreaterThan(0).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task DebuggerStillVisitsTheFunctionEntryMeta(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            SteppingDebugger debugger = new();
            script.AttachDebugger(debugger);

            script.DoString(
                @"local function add(a, b) return a + b end
return add(2, 3)"
            );

            InstructionStore code = script.GetByteCodeForTests().Code;
            int entryPoint = -1;
            for (int index = 0; index < code.Count; index++)
            {
                if (code[index].OpCode == OpCode.Closure)
                {
                    entryPoint = code[index].NumVal;
                    break;
                }
            }

            await Assert.That(entryPoint).IsGreaterThan(0).ConfigureAwait(false);
            await Assert.That(code[entryPoint].OpCode).IsEqualTo(OpCode.Meta).ConfigureAwait(false);
            await Assert
                .That(code[entryPoint + 1].OpCode)
                .IsEqualTo(OpCode.BeginFn)
                .ConfigureAwait(false);
            await Assert
                .That(code[entryPoint + 2].OpCode)
                .IsEqualTo(OpCode.Args)
                .ConfigureAwait(false);
            await Assert.That(debugger.Visited.Contains(entryPoint)).IsTrue().ConfigureAwait(false);
            await Assert
                .That(debugger.Visited.Contains(entryPoint + 1))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert
                .That(debugger.Visited.Contains(entryPoint + 2))
                .IsTrue()
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task IndexLiteralHelpersMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();
            const string Expected =
                "1|1|nil|nil|nil|nil|2|3|nil|nil|"
                + "get:alpha|get:10|get:true|get:alpha|get:missing|8|9|"
                + "get:alpha|get:missing|"
                + "get:alpha,get:10,get:true,get:alpha,get:missing,set:beta,set:gamma,"
                + "get:alpha,get:missing|5|4|4|false|string|false|string|get:alpha|8";

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert.That(string.Join("\n", plainOutput)).IsEmpty().ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEmpty()
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert.That(string.Join("\n", debuggerOutput)).IsEmpty().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task TableFastPathRefSemanticsMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();
            const string Expected =
                "1|2|nil|nil|nil|nil|fallback:alpha|fallback:beta|fallback:alpha|10|20|"
                + "get:alpha,get:beta,get:alpha,set:alpha:10,set:beta:20|"
                + "1|6|nil|7|13|two|3.5|nil|44|99|6|3|3|2|5|9|"
                + "2|4|nil|2:3,3:nil|2:3|3|nil|22|3|4|1=2,2=4,4=8,5=10,7=14|"
                + "text|4.5|10|3|4|3";

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert.That(string.Join("\n", plainOutput)).IsEmpty().ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEmpty()
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert.That(string.Join("\n", debuggerOutput)).IsEmpty().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task StaleLiteralKeyHashFallsBackToValueLookup(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue chunk = script.LoadString(
                "local t = { named = 41 }\nreturn t['named'] + t.named"
            );
            InstructionStore code = script.GetByteCodeForTests().Code;
            int mutated = 0;
            for (int index = 0; index < code.Count; index++)
            {
                Instruction instruction = code[index];
                if (
                    (instruction.OpCode == OpCode.Index || instruction.OpCode == OpCode.IndexN)
                    && instruction.HasValue
                    && instruction.NumVal2 >= 0
                )
                {
                    code.GetReference(index).NumVal2 = (instruction.NumVal2 + 1) & 0x7FFFFFFF;
                    mutated++;
                }
            }

            LuaValue result = script.Call(chunk);

            await Assert.That(mutated).IsGreaterThanOrEqualTo(2).ConfigureAwait(false);
            await Assert.That(result.AsInteger()).IsEqualTo(82L).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task HotEntryFrameResetAndErrorUnwindMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();
            const string CommonExpected =
                "31|false|true|false|handled:deep|false|true|true|5|false|true|false|true";
            string expected =
                version == LuaCompatibilityVersion.Lua54 || version == LuaCompatibilityVersion.Lua55
                    ? CommonExpected + "|true|closed|false|normal,error"
                    : CommonExpected;

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task HotHostEntryAndModuleAliases(LuaCompatibilityVersion version)
        {
            const string Expected =
                "true|42|false|true|function,function,function,function,function,"
                + "function,function,function,function,function";
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script script = new(version, CoreModulePresets.Complete);
            List<string> output = new();
            script.Options.DebugPrint = output.Add;

            script.Globals["host_roundtrip"] = LuaValue.NewCallback(
                (context, args) =>
                {
                    LuaValue innerFunction = args[0];
                    LuaValue input = args.Count > 1 ? args[1] : LuaValue.Nil;
                    if (input.Type == DataType.String && input.String == "fail")
                    {
                        return context.Call(innerFunction, input);
                    }

                    return innerFunction.AsFunction().Call(input);
                }
            );

            LuaValue result = fixtures.RunFixture(script);
            LuaFunction innerFacade = script.Globals.Get("host_inner").AsFunction();
            LuaFunction identity = script.Globals.Get("host_identity").AsFunction();

            await Assert.That(result.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert.That(string.Join("\n", output)).IsEqualTo(Expected).ConfigureAwait(false);

            LuaRuntimeException failure = Assert.Throws<LuaRuntimeException>(() =>
                innerFacade.Call(LuaValue.FromString("fail"))
            );
            await Assert.That(failure.Message).Contains("host boom").ConfigureAwait(false);

            LuaValue integerResult = identity.Call(LuaValue.FromInteger(42));
            LuaValue floatResult = identity.Call(LuaValue.FromFloat(42.0));
            LuaValue negativeZeroResult = identity.Call(LuaValue.FromNumber(-0.0));

            await Assert.That(integerResult.AsInteger()).IsEqualTo(42L).ConfigureAwait(false);
            await Assert.That(floatResult.AsInteger()).IsEqualTo(42L).ConfigureAwait(false);
            await Assert.That(negativeZeroResult.AsInteger()).IsEqualTo(0L).ConfigureAwait(false);

            LuaValue fractional = identity.Call(LuaValue.FromNumber(42.5));
            LuaValue text = identity.Call(LuaValue.FromString("42"));
            Assert.Throws<InvalidOperationException>(() => fractional.AsInteger());
            Assert.Throws<InvalidOperationException>(() => text.AsInteger());

            Script other = new(version, CoreModulePresets.Complete);
            LuaValue foreignTable = LuaValue.NewTable(other);
            Assert.Throws<InvalidOperationException>(() => identity.Call(foreignTable));
        }

        [Test]
        [AllLuaVersions]
        public async Task FrameCacheLocalAndCallTransitionMatchesAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            const string BaseExpected = "11|18|3|10|5|3|11|60|2|6|12|20|20|10|true|22";
            string expected =
                (version >= LuaCompatibilityVersion.Lua54 ? BaseExpected + "|4" : BaseExpected)
                + "|123";
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            plain.Globals["host_frame_probe"] = LuaValue.NewCallback(
                (context, args) =>
                    context.Call(plain.Globals.Get("host_frame_probe_inner"), args[0])
            );
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            instrumented.Globals["host_frame_probe"] = LuaValue.NewCallback(
                (context, args) =>
                    context.Call(instrumented.Globals.Get("host_frame_probe_inner"), args[0])
            );
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            debuggerInstrumented.Globals["host_frame_probe"] = LuaValue.NewCallback(
                (context, args) =>
                    context.Call(
                        debuggerInstrumented.Globals.Get("host_frame_probe_inner"),
                        args[0]
                    )
            );
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task StoreTupleSwapAndCallTargetMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            const string Expected = "10|20|30|nil|nil|nil|10|20|30|nil|10|true|2|7|true|12";
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task HotInstructionFetchRefreshesAfterDynamicLoad(
            LuaCompatibilityVersion version
        )
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();
            const long Expected = 463;

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);
            InstructionStore code = plain.GetByteCodeForTests().Code;

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.AsInteger()).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(instrumentedResult.AsInteger())
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.AsInteger()).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(Expected.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(string.Join("\n", plainOutput))
                .ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(string.Join("\n", plainOutput))
                .ConfigureAwait(false);
            int countBeforeAppend = code.Count;
            LuaValue appended = plain.LoadString("return 7").Function.Call();
            await Assert.That(appended.AsInteger()).IsEqualTo(7).ConfigureAwait(false);
            await Assert.That(code.Count).IsGreaterThan(countBeforeAppend).ConfigureAwait(false);
            await Assert.That(code.Flat).IsNotNull().ConfigureAwait(false);
            await Assert
                .That(code.Flat.Length)
                .IsGreaterThanOrEqualTo(code.Count)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task HotInstructionFetchRefreshesFlatWithSlackInPlace(
            LuaCompatibilityVersion version
        )
        {
            for (int mode = 0; mode < 3; mode++)
            {
                Script script = new(version, CoreModulePresets.Complete);
                if (mode == 1)
                {
                    script.Options.Sandbox = new SandboxOptions { MaxInstructions = 10_000_000 };
                }
                else if (mode == 2)
                {
                    script.AttachDebugger(new SteppingDebugger());
                }

                await Assert
                    .That(script.LoadString("return 1").Function.Call().AsInteger())
                    .IsEqualTo(1)
                    .ConfigureAwait(false);

                string filler = "local total = 0\n";
                for (int i = 0; i < 128; i++)
                {
                    filler += "total = total + 1\n";
                }

                filler += "return total";
                await Assert
                    .That(script.LoadString(filler).Function.Call().AsInteger())
                    .IsEqualTo(128)
                    .ConfigureAwait(false);

                InstructionStore code = script.GetByteCodeForTests().Code;
                Instruction[] slackFlat = code.Flat;
                await Assert.That(slackFlat).IsNotNull().ConfigureAwait(false);
                await Assert
                    .That(slackFlat.Length - code.Count)
                    .IsGreaterThanOrEqualTo(16)
                    .ConfigureAwait(false);

                Closure reloading = script
                    .LoadString(
                        "local load_chunk = loadstring or load\n"
                            + "return assert(load_chunk('return 23'))()"
                    )
                    .Function;
                await Assert.That(code.Flat).IsSameReferenceAs(slackFlat).ConfigureAwait(false);
                int countBeforeCall = code.Count;

                await Assert.That(reloading.Call().AsInteger()).IsEqualTo(23).ConfigureAwait(false);
                await Assert.That(code.Count).IsGreaterThan(countBeforeCall).ConfigureAwait(false);
                await Assert.That(code.Flat).IsSameReferenceAs(slackFlat).ConfigureAwait(false);
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task InstructionFetchAndLibraryCallbackReentryMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            const string Expected = "1224|1320|1224|1a 2b 3c|v=17|12";
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(string.Join("\n", plainOutput))
                .ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(string.Join("\n", plainOutput))
                .ConfigureAwait(false);

            InstructionStore code = plain.GetByteCodeForTests().Code;
            await Assert.That(code.Flat).IsNotNull().ConfigureAwait(false);
            await Assert
                .That(code.Flat.Length)
                .IsGreaterThanOrEqualTo(code.Count)
                .ConfigureAwait(false);

            LuaValue callable = plain.DoString(
                "return setmetatable({}, { __call = function(_, left, right) return left * 10 + right end })"
            );
            LuaValue[] callableArgs = { LuaValue.FromInteger(4), LuaValue.FromInteger(2) };
            LuaValue callableResult = plain.Call(callable, callableArgs);
            await Assert.That(callableResult.AsInteger()).IsEqualTo(42L).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task LibraryCallbackFramePathsMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            string expected =
                version == LuaCompatibilityVersion.Lua51
                    ? "1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16|"
                        + "1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16|"
                        + "1,2,3,4|1a 2b 3c 4d|4|1a 2b c3|2|X b2 Z|baa|[v=17]|abc"
                    : "1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16|"
                        + "1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16|"
                        + "1,2,3,4|1a 2b 3c 4d|4|1a 2b c3|2|X b2 Z|baa|[v=17]|STR(abc)";
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(string.Join("\n", plainOutput))
                .ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(string.Join("\n", plainOutput))
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task LibraryCallbackViewAndBoundaryPathsMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            const string expected =
                "1,2,3,4,5,6|3,2,1|1a2b3c|3|a1,b2,c3|1a2b|2|Ab2C|x:9|"
                + "x:9|    y|z    |tail:7|[alpha=7]|false:true|false:true";
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(string.Join("\n", plainOutput))
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(string.Join("\n", plainOutput))
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task ValueReferenceLibraryCallbackPathsMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            const string expected =
                "abcdefghijklmnopqrstuvwxyz|"
                + "1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24|"
                + "24,23,22,21,20,19,18,17,16,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1|"
                + "1a 2b 3c 4d 5e 6f|6|1a 2b c3 d4 e5 f6|2|A b2 33 d4 E f6|6";
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(string.Join("\n", plainOutput))
                .ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(string.Join("\n", plainOutput))
                .ConfigureAwait(false);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task ClrNewIndexLibraryCallbackMatchesAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();
            Script[] scripts =
            {
                new Script(version, CoreModulePresets.Complete),
                CreateSandboxedScript(version),
                CreateDebuggerScript(version),
            };

            foreach (Script script in scripts)
            {
                List<string> writes = new();
                script.Globals["clrWrite"] = LuaValue.NewCallbackView(
                    (in ScriptExecutionContext _, in CallbackArgumentsView args) =>
                    {
                        writes.Add(
                            string.Concat(
                                args.Count,
                                ":",
                                args[0].Type,
                                ":",
                                args[1].AsInteger(),
                                ":",
                                args[2].AsInteger()
                            )
                        );
                        return LuaValue.Nil;
                    },
                    "clrWrite"
                );

                LuaValue result = fixtures.RunFixture(script);

                await Assert.That(result.Boolean).IsTrue().ConfigureAwait(false);
                await Assert.That(writes.Count).IsEqualTo(1).ConfigureAwait(false);
                await Assert.That(writes[0]).IsEqualTo("3:Table:1:42").ConfigureAwait(false);
            }
        }

        private static Script CreateSandboxedScript(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete)
            {
                Options = { Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 } },
            };
            return script;
        }

        private static Script CreateDebuggerScript(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            script.AttachDebugger(new SteppingDebugger());
            return script;
        }

        [Test]
        [AllLuaVersions]
        public async Task MalformedJumpTargetsRejectAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            for (int mode = 0; mode < 3; mode++)
            {
                for (int targetKind = 0; targetKind < 2; targetKind++)
                {
                    Script script = new(version, CoreModulePresets.Complete);
                    if (mode == 1)
                    {
                        script.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
                    }
                    else if (mode == 2)
                    {
                        script.AttachDebugger(new SteppingDebugger());
                    }

                    LuaValue chunk = script.LoadString(
                        "local i = 0\nwhile i < 2 do i = i + 1 end\nreturn i"
                    );
                    InstructionStore code = script.GetByteCodeForTests().Code;
                    int jump = -1;
                    for (int index = 0; index < code.Count; index++)
                    {
                        if (code[index].OpCode == OpCode.Jump)
                        {
                            jump = index;
                            break;
                        }
                    }

                    await Assert.That(jump).IsGreaterThanOrEqualTo(0).ConfigureAwait(false);
                    code.GetReference(jump).NumVal = targetKind == 0 ? code.Count + 2 : -1;

                    Assert.Throws<ArgumentOutOfRangeException>(() => script.Call(chunk));
                }
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task ExecutionEndedExceptionKeepsCompatibilityContext(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            ScriptRuntimeException expected = new("signal-failure")
            {
                DecoratedMessage = "signal-failure",
            };
            script.AttachDebugger(new SteppingDebugger { ExecutionEndedException = expected });
            LuaValue chunk = script.LoadString("return 1");

            ScriptRuntimeException actual = Assert.Throws<ScriptRuntimeException>(() =>
                script.Call(chunk)
            );

            await Assert.That(actual).IsSameReferenceAs(expected).ConfigureAwait(false);
            await Assert
                .That(actual.DecoratedMessage)
                .IsEqualTo(
                    string.Concat(
                        "signal-failure [compatibility: ",
                        script.CompatibilityProfile.DisplayName,
                        "]"
                    )
                )
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task DebuggerHandoffSignalsSingleRuntimeException(
            LuaCompatibilityVersion version
        )
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();
            Script script = new(version, CoreModulePresets.Complete);
            SteppingDebugger debugger = new();
            int attachCount = 0;
            script.Globals["attach"] = LuaValue.NewCallback(
                (_, _) =>
                {
                    attachCount++;
                    script.AttachDebugger(debugger);
                    return LuaValue.Nil;
                }
            );

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                fixtures.RunFixture(script)
            );

            await Assert.That(exception.Message).Contains("handoff-failure").ConfigureAwait(false);
            await Assert.That(attachCount).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(debugger.RuntimeExceptionSignals).IsEqualTo(1).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task CallDispatchAndNamedIndexMissesMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();
            const string Expected =
                "11|nil|nil|nil|nil|7|7|value:alpha|value:beta|value:gamma|4|"
                + "get:alpha,get:beta,get:gamma,set:delta=4|12|nil|string|string|table|"
                + "called-string|42|15|55|4|true|7|false|string|true|call:5|false|handled:string";

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(Expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(Expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task StringFormatConversionsAndCallbacksMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            string quoted = "\"a\\\"b\\\\c\"";
            string expected =
                "12|aab|42|-7|42|52|ff|FF|A|1.50|1.234e+03|0.125|%|s|"
                + (version == LuaCompatibilityVersion.Lua51 ? string.Empty : "0x1.8p+0|0X1.8P+0|")
                + quoted
                + "|   ab|ab   |ab|<v=9>|1a 2b 3c:3|1,2,3,4";
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task LibrarySequenceAndCallbackFramePathsMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            const string expected =
                "sorted=1,2,3,4,5|words=alpha|charlie|delta|sequence=a,c,d|"
                + "unpack=7-8-9|moved=1,2,3|gsub=1a2b:2:a1,b2|gsub-table=x1y2|"
                + "format=[p:7]|proxy=deep|errors=false:true:false:true";
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task PlainDispatchFramePathsMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            const string expected =
                "cmp=false,true,true,false,true,true|"
                + "cmpEq=true,false,false,false,false,true|"
                + "metaCmp=true,true|"
                + "metaCmpEmpty=false,false|"
                + "emptyNot=true|"
                + "calls=440|blocks=6|yield=true:first|true:2:3|true|true:done:10|dead";
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task HostEntryAndResultWrappingMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            const string expected =
                "arities=42,42,9|none=nil|multi=first|multiAll=first:2:3|tail=465|"
                + "varargs=15|coro=true:14:6|true:15:done|dead|pcall=false:true";
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);

            using LuaEngine engine = LuaEngine.Create(
                new LuaEngineOptions
                {
                    Version = LuaVersionData.ToFacadeVersion(version),
                    EnableScriptCaching = false,
                }
            );
            LuaFunction arity = engine
                .Compile(
                    "return function(a, b, c) "
                        + "if a == nil then return 0 end "
                        + "if b == nil then return a end "
                        + "if c == nil then return a + b end "
                        + "return a + b + c end"
                )
                .Run()
                .AsFunction();
            LuaValue zero = LuaValue.FromInteger(0);
            LuaValue one = LuaValue.FromInteger(41);
            LuaValue two = LuaValue.FromInteger(6);
            LuaValue three = LuaValue.FromInteger(9);
            LuaValue spanResult = arity.Call(
                new[] { LuaValue.FromInteger(4), LuaValue.FromInteger(5), LuaValue.FromInteger(6) }
            );

            await Assert.That(arity.Call().AsInteger()).IsEqualTo(0).ConfigureAwait(false);
            await Assert.That(arity.Call(one).AsInteger()).IsEqualTo(41).ConfigureAwait(false);
            await Assert
                .That(arity.Call(LuaValue.FromInteger(2), LuaValue.FromInteger(4)).AsInteger())
                .IsEqualTo(6)
                .ConfigureAwait(false);
            await Assert
                .That(
                    arity
                        .Call(
                            LuaValue.FromInteger(2),
                            LuaValue.FromInteger(3),
                            LuaValue.FromInteger(4)
                        )
                        .AsInteger()
                )
                .IsEqualTo(9)
                .ConfigureAwait(false);
            await Assert.That(spanResult.AsInteger()).IsEqualTo(15).ConfigureAwait(false);
            await Assert.That(engine.Call(arity).AsInteger()).IsEqualTo(0).ConfigureAwait(false);
            await Assert
                .That(engine.Call(arity, one).AsInteger())
                .IsEqualTo(41)
                .ConfigureAwait(false);
            await Assert
                .That(
                    engine.Call(arity, LuaValue.FromInteger(2), LuaValue.FromInteger(4)).AsInteger()
                )
                .IsEqualTo(6)
                .ConfigureAwait(false);
            await Assert
                .That(
                    engine
                        .Call(
                            arity,
                            LuaValue.FromInteger(2),
                            LuaValue.FromInteger(3),
                            LuaValue.FromInteger(4)
                        )
                        .AsInteger()
                )
                .IsEqualTo(9)
                .ConfigureAwait(false);
            await Assert
                .That(
                    engine
                        .Call(
                            arity,
                            new[]
                            {
                                LuaValue.FromInteger(4),
                                LuaValue.FromInteger(5),
                                LuaValue.FromInteger(6),
                            }
                        )
                        .AsInteger()
                )
                .IsEqualTo(15)
                .ConfigureAwait(false);

            LuaFunction fail = engine
                .Compile("return function() error('facade-host-entry', 0) end")
                .Run()
                .AsFunction();
            Assert.Throws<LuaRuntimeException>(() => fail.Call());
            Assert.Throws<LuaRuntimeException>(() => fail.Call(zero));
            Assert.Throws<LuaRuntimeException>(() => fail.Call(zero, zero));
            Assert.Throws<LuaRuntimeException>(() => fail.Call(zero, zero, zero));
            Assert.Throws<LuaRuntimeException>(() => fail.Call(new LuaValue[] { zero }));
            Assert.Throws<LuaRuntimeException>(() => engine.Call(fail));
            Assert.Throws<LuaRuntimeException>(() => engine.Call(fail, zero));
            Assert.Throws<LuaRuntimeException>(() => engine.Call(fail, zero, zero));
            Assert.Throws<LuaRuntimeException>(() => engine.Call(fail, zero, zero, zero));
            Assert.Throws<LuaRuntimeException>(() => engine.Call(fail, new LuaValue[] { zero }));

            LuaFunction coroutineBody = engine
                .Compile("return function(a) local b = coroutine.yield(a + 1) return b * 2 end")
                .Run()
                .AsFunction();
            LuaCoroutine coroutine = engine.CreateCoroutine(coroutineBody);
            LuaValue yielded = coroutine.Resume(LuaValue.FromInteger(10));
            LuaValue finished = coroutine.Resume(LuaValue.FromInteger(5));

            await Assert.That(yielded.AsInteger()).IsEqualTo(11).ConfigureAwait(false);
            await Assert.That(finished.AsInteger()).IsEqualTo(10).ConfigureAwait(false);

            LuaFunction noValue = engine.Compile("return function() end").Run().AsFunction();
            LuaFunction multiValue = engine
                .Compile("return function() return 'first', 2, 3 end")
                .Run()
                .AsFunction();
            await Assert.That(noValue.Call().Type).IsEqualTo(DataType.Nil).ConfigureAwait(false);
            await Assert
                .That(engine.Call(noValue).Type)
                .IsEqualTo(DataType.Nil)
                .ConfigureAwait(false);
            await Assert.That(multiValue.Call().String).IsEqualTo("first").ConfigureAwait(false);
            await Assert
                .That(engine.Call(multiValue).String)
                .IsEqualTo("first")
                .ConfigureAwait(false);

            Script wrappingScript = new(version, CoreModulePresets.Complete);
            LuaValue voidFirstTuple = LuaValue.WrapResult(
                wrappingScript,
                LuaValue.NewTuple(LuaValue.Void, LuaValue.FromInteger(1))
            );
            await Assert.That(voidFirstTuple.Type).IsEqualTo(DataType.Nil).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task TwoArgumentEntryAndHostCallsMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            const string expected =
                "zero=nil:nil;one=1:nil;two=1:2;nil=nil:2;extra=1:2;tuple=1:4;"
                + "tupleFirst=4:2;voidFirst=nil:2;vararg=a:b:2;varargTuple=a:4:2;"
                + "method=13;methodMissing=13;recursive=15;"
                + "coro=true:7:12|true:done:4";
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);

            using LuaEngine engine = LuaEngine.Create(
                new LuaEngineOptions
                {
                    Version = LuaVersionData.ToFacadeVersion(version),
                    EnableScriptCaching = false,
                }
            );
            LuaFunction pair = engine
                .Compile("return function(a, b) " + "return tostring(a) .. ':' .. tostring(b) end")
                .Run()
                .AsFunction();
            LuaValue one = LuaValue.FromInteger(1);
            LuaValue two = LuaValue.FromInteger(2);

            await Assert
                .That(pair.Call(LuaValue.FromInteger(1), LuaValue.FromInteger(2)).String)
                .IsEqualTo("1:2")
                .ConfigureAwait(false);
            await Assert.That(pair.Call(one).String).IsEqualTo("1:nil").ConfigureAwait(false);
            await Assert.That(pair.Call().String).IsEqualTo("nil:nil").ConfigureAwait(false);
            await Assert
                .That(pair.Call(new[] { one, two }).String)
                .IsEqualTo("1:2")
                .ConfigureAwait(false);

            Script host = new(version, CoreModulePresets.Complete);
            LuaValue hostPair = host.LoadFunction(
                "function(a, b) return tostring(a) .. ':' .. tostring(b) end",
                funcFriendlyName: "host_pair"
            );
            await Assert
                .That(host.CallValues(hostPair, one, two).String)
                .IsEqualTo("1:2")
                .ConfigureAwait(false);
            await Assert
                .That(host.CallValues(hostPair, one, LuaValue.Void).String)
                .IsEqualTo("1:nil")
                .ConfigureAwait(false);
            await Assert
                .That(host.CallValues(hostPair, LuaValue.Void, two).String)
                .IsEqualTo("nil:2")
                .ConfigureAwait(false);
            await Assert
                .That(
                    host.CallValues(
                        hostPair,
                        one,
                        LuaValue.NewTuple(two, LuaValue.FromInteger(3))
                    ).String
                )
                .IsEqualTo("1:2")
                .ConfigureAwait(false);
            await Assert
                .That(
                    host.CallValues(
                        hostPair,
                        LuaValue.NewTuple(one, LuaValue.FromInteger(9)),
                        two
                    ).String
                )
                .IsEqualTo("1:2")
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task ModuloAndFloorDivisionFastPathsMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            const string expected = "ok";
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task LiteralOperatorFoldingPreservesSemantics(LuaCompatibilityVersion version)
        {
            const string expected = "ok";
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task NamedIndexCacheInvalidatesOnMutations(LuaCompatibilityVersion version)
        {
            const string expected = "ok";
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task CallFrameInvariantAcrossReturnsAndResumes(LuaCompatibilityVersion version)
        {
            const string expected = "ok";
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CompilerDispatchFoldingTUnitTests>();

            Script plain = new(version, CoreModulePresets.Complete);
            List<string> plainOutput = new();
            plain.Options.DebugPrint = plainOutput.Add;
            LuaValue plainResult = fixtures.RunFixture(plain);

            Script instrumented = new(version, CoreModulePresets.Complete);
            List<string> instrumentedOutput = new();
            instrumented.Options.DebugPrint = instrumentedOutput.Add;
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            LuaValue instrumentedResult = fixtures.RunFixture(instrumented);

            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            List<string> debuggerOutput = new();
            debuggerInstrumented.Options.DebugPrint = debuggerOutput.Add;
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            LuaValue debuggerResult = fixtures.RunFixture(debuggerInstrumented);

            await Assert.That(plainResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", plainOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(instrumentedResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", instrumentedOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
            await Assert.That(debuggerResult.String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(string.Join("\n", debuggerOutput))
                .IsEqualTo(expected)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task NamedIndexCacheInvalidatesForHostTableMutations(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            Table table = new(script);
            script.Globals.Set("t", LuaValue.NewTable(table));
            LuaValue reader = script
                .LoadString("return function() return t.slot end")
                .Function.Call();

            table.Set("slot", LuaValue.NewString("first"));
            await Assert
                .That(reader.Function.Call().String)
                .IsEqualTo("first")
                .ConfigureAwait(false);

            table.Set("slot", LuaValue.NewString("second"));
            await Assert
                .That(reader.Function.Call().String)
                .IsEqualTo("second")
                .ConfigureAwait(false);

            await Assert.That(table.Remove("slot")).IsTrue().ConfigureAwait(false);
            await Assert.That(reader.Function.Call().IsNil).IsTrue().ConfigureAwait(false);

            table.Set("slot", LuaValue.NewString("third"));
            await Assert
                .That(reader.Function.Call().String)
                .IsEqualTo("third")
                .ConfigureAwait(false);

            table.Clear();
            await Assert.That(reader.Function.Call().IsNil).IsTrue().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task NumericLiteralOperatorsCompileToFusedOpcodes(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            script.LoadString(
                @"local x = 10
return x + 2, x - 2, x * 2, x / 2, x % 3, x ^ 2, x < 2, x <= 2, x == 2, x ~= 2"
            );
            InstructionStore code = script.GetByteCodeForTests().Code;
            OpCode[] expected =
            {
                OpCode.AddLiteral,
                OpCode.SubLiteral,
                OpCode.MulLiteral,
                OpCode.DivLiteral,
                OpCode.ModLiteral,
                OpCode.PowerLiteral,
                OpCode.LessLiteral,
                OpCode.LessEqLiteral,
                OpCode.EqLiteral,
            };
            foreach (OpCode opCode in expected)
            {
                bool found = false;
                for (int index = 0; index < code.Count; index++)
                {
                    if (code[index].OpCode == opCode)
                    {
                        found = true;
                        break;
                    }
                }

                await Assert
                    .That(found)
                    .IsTrue()
                    .Because($"{opCode} should be emitted for a numeric literal operand")
                    .ConfigureAwait(false);
            }

            if (version >= LuaCompatibilityVersion.Lua53)
            {
                Script floorScript = new(version, CoreModulePresets.Complete);
                floorScript.LoadString("local x = 10\nreturn x // 2");
                InstructionStore floorCode = floorScript.GetByteCodeForTests().Code;
                bool foundFloorDiv = false;
                for (int index = 0; index < floorCode.Count; index++)
                {
                    if (floorCode[index].OpCode == OpCode.FloorDivLiteral)
                    {
                        foundFloorDiv = true;
                        break;
                    }
                }

                await Assert.That(foundFloorDiv).IsTrue().ConfigureAwait(false);
            }
        }

        private sealed class SteppingDebugger : IDebugger
        {
            public HashSet<int> Visited { get; } = new();

            public int RuntimeExceptionSignals { get; private set; }

            public ScriptRuntimeException ExecutionEndedException { get; set; }

            public void SetSourceCode(SourceCode sourceCode) { }

            public void SetByteCode(string[] byteCode) { }

            public DebuggerCaps GetDebuggerCaps() => DebuggerCaps.CanDebugByteCode;

            public void SetDebugService(DebugService debugService) { }

            public bool IsPauseRequested() => true;

            public DebuggerAction GetAction(int instructionPointer, SourceRef sourceRef)
            {
                Visited.Add(instructionPointer);
                return new DebuggerAction { Action = DebuggerAction.ActionType.ByteCodeStepIn };
            }

            public void SignalExecutionEnded()
            {
                if (ExecutionEndedException != null)
                {
                    throw ExecutionEndedException;
                }
            }

            public void Update(WatchType watchType, IEnumerable<WatchItem> watchItems) { }

            public IReadOnlyList<DynamicExpression> GetWatchItems() =>
                Array.Empty<DynamicExpression>();

            public bool SignalRuntimeException(ScriptRuntimeException ex)
            {
                RuntimeExceptionSignals++;
                return false;
            }

            public void RefreshBreakpoints(IEnumerable<SourceRef> refs) { }
        }
    }
}
