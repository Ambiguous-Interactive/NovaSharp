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

    internal sealed class ProcessorArithmeticFastPathTUnitTests
    {
        private const string ExpectedPrefix =
            "10|4|21|div:true|fadd:true|fsub:true|fmul:true|fdiv:true|mixadd:true|mixsub:true|mixmul:true|mixdiv:true|5|12|-2|litfadd:true|litsub:true|litmul:true|litdiv:true|litmixadd:true|litmixsub:true|litmixmul:true|litmixdiv:true|";

        private const string ExpectedIntegerWrapSuffix = "wrapadd:true|wrapsub:true|wrapmul:true|";

        private const string ExpectedFloatSuffix = "wrapadd:skip|wrapsub:skip|wrapmul:skip|";

        private const string ExpectedTail = "inf:true|nan:true|40|40|41|41|42|42|43|43|meta:8";

        [Test]
        [AllLuaVersions]
        public async Task ArithmeticFastPathsMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            string expected =
                ExpectedPrefix
                + (
                    version
                        is LuaCompatibilityVersion.Lua53
                            or LuaCompatibilityVersion.Lua54
                            or LuaCompatibilityVersion.Lua55
                        ? ExpectedIntegerWrapSuffix
                        : ExpectedFloatSuffix
                )
                + ExpectedTail;
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<ProcessorArithmeticFastPathTUnitTests>();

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
    }
}
