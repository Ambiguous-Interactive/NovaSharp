namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution.ProcessorExecution
{
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Interpreter.Sandboxing;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.LuaFixtures;

    internal sealed class ProcessorIndexDirectCopyTUnitTests
    {
        [Test]
        [AllLuaVersions]
        public async Task TableIndexHitsAndMissesMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            const string Expected =
                "10|30|20|30|10|middle|nil|far|nil|nil|nil|half|half|miss:1|miss:2|miss:3|nil|nil|nested|10|middle|middle|30|7|first|21|9|nil|nil|field:alpha|field:beta|field:1|9|nil";
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<ProcessorIndexDirectCopyTUnitTests>();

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
            debuggerInstrumented.AttachDebugger(new ProcessorDebuggerTestHelpers.StubDebugger());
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
    }
}
