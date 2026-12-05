namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.Debugging;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.LuaFixtures;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    /// <summary>
    /// Comparisons decided without a metamethod apply their boolean coercion inline instead of
    /// dispatching the <c>ToBool</c>/<c>CNot</c> instruction the compiler emits after them. These
    /// tests pin the observable results in every position, the metamethod coercion that still
    /// needs that instruction, and the instruction sequence a bytecode-stepping debugger sees.
    /// </summary>
    internal sealed class ComparisonResultTUnitTests
    {
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public void ComparisonsProduceBooleans(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaFixtureHelper.ForCallingTest<ComparisonResultTUnitTests>().RunFixture(script);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task BytecodeSteppingStillVisitsComparisonCoercions(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            SteppingDebugger debugger = new();
            script.AttachDebugger(debugger);

            // Only built-in comparisons, so every coercion visited here follows one of them.
            LuaValue result = script.DoString(
                @"
                local a, b, s, t = 1, 2, 'a', 'b'
                local lt = a < b
                local le = a <= b
                local eq = s == t
                local ge = b >= a
                return lt, le, eq, ge
                "
            );

            List<Instruction> code = script.GetByteCodeForTests().Code;
            bool visitedToBoolAfterComparison = false;
            bool visitedCNotAfterLessEq = false;
            foreach (int instructionPtr in debugger.Visited)
            {
                if (instructionPtr <= 0)
                {
                    continue;
                }

                OpCode opCode = code[instructionPtr].OpCode;
                OpCode previous = code[instructionPtr - 1].OpCode;
                visitedToBoolAfterComparison |=
                    opCode == OpCode.ToBool && (previous == OpCode.Eq || previous == OpCode.Less);
                visitedCNotAfterLessEq |= opCode == OpCode.CNot && previous == OpCode.LessEq;
            }

            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[2].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[3].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(visitedToBoolAfterComparison).IsTrue().ConfigureAwait(false);
            await Assert.That(visitedCNotAfterLessEq).IsTrue().ConfigureAwait(false);
        }

        /// <summary>
        /// Pauses at every instruction and records each visited address.
        /// </summary>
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
