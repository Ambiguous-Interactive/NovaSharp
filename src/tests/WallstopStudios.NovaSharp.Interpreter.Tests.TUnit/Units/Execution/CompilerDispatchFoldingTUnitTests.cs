namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution
{
    using System;
    using System.Collections.Generic;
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

        private sealed class SteppingDebugger : IDebugger
        {
            public HashSet<int> Visited { get; } = new();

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

            public void SignalExecutionEnded() { }

            public void Update(WatchType watchType, IEnumerable<WatchItem> watchItems) { }

            public IReadOnlyList<DynamicExpression> GetWatchItems() =>
                Array.Empty<DynamicExpression>();

            public bool SignalRuntimeException(ScriptRuntimeException ex) => false;

            public void RefreshBreakpoints(IEnumerable<SourceRef> refs) { }
        }
    }
}
