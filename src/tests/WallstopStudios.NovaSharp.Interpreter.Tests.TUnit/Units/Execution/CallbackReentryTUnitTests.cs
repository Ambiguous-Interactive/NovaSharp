namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using global::TUnit.Core;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.LuaFixtures;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    /// <summary>
    /// Pins callback-boundary error containment: non-callable metamethods stay catchable and
    /// recursive synchronous CLR-to-Lua re-entry raises a bounded Lua C-stack error.
    /// </summary>
    internal sealed class CallbackReentryTUnitTests
    {
        private const string RecursiveReentryOutput =
            "false|C stack overflow\nfalse|C stack overflow\nfalse|C stack overflow";

        [Test]
        [AllLuaVersions]
        public async Task NonCallableMetamethodsAreCatchable(LuaCompatibilityVersion version)
        {
            List<string> output = RunFixtureScript(
                version,
                LuaFixtureHelper.ForCallingTest<CallbackReentryTUnitTests>()
            );

            string expectedFormatLine =
                version == LuaCompatibilityVersion.Lua51
                    ? "false|true"
                    : "false|attempt to call a number value";

            await Assert
                .That(string.Join("\n", output))
                .IsEqualTo("false|attempt to call a number value\n" + expectedFormatLine)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task RecursiveReentryRaisesCStackOverflow(LuaCompatibilityVersion version)
        {
            List<string> output = RunFixtureScript(
                version,
                LuaFixtureHelper.ForCallingTest<CallbackReentryTUnitTests>()
            );

            string expected =
                version == LuaCompatibilityVersion.Lua51
                    ? "false|true\nfalse|C stack overflow\nfalse|C stack overflow"
                    : RecursiveReentryOutput;
            await Assert.That(string.Join("\n", output)).IsEqualTo(expected).ConfigureAwait(false);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task XpcallMessageHandlerSeesCStackOverflow(LuaCompatibilityVersion version)
        {
            List<string> output = RunFixtureScript(
                version,
                LuaFixtureHelper.ForCallingTest<CallbackReentryTUnitTests>()
            );

            await Assert
                .That(string.Join("\n", output))
                .IsEqualTo("false|H:C stack overflow")
                .ConfigureAwait(false);
        }

        [Test]
        [System.Diagnostics.CodeAnalysis.SuppressMessage(
            "Design",
            "CA1031:Do not catch general exception types",
            Justification = "Worker thread exceptions must be marshaled back to the test thread."
        )]
        public async Task RecursiveReentryFitsOneMiBBoundedThreadStack()
        {
            const int OneMiBStackSize = 1024 * 1024;
            string output = null;
            Exception failure = null;

            Thread thread = new(
                () =>
                {
                    try
                    {
                        List<string> lines = RunFixtureScript(
                            LuaCompatibilityVersion.Latest,
                            new LuaFixtureHelper(
                                nameof(CallbackReentryTUnitTests),
                                nameof(RecursiveReentryRaisesCStackOverflow)
                            )
                        );
                        output = string.Join("\n", lines);
                    }
                    catch (Exception exception)
                    {
                        failure = exception;
                    }
                },
                OneMiBStackSize
            )
            {
                IsBackground = true,
            };
            thread.Start();

            bool exited = thread.Join(TimeSpan.FromSeconds(30));

            await Assert.That(exited).IsTrue().ConfigureAwait(false);
            await Assert.That(failure).IsNull().ConfigureAwait(false);
            await Assert.That(output).IsEqualTo(RecursiveReentryOutput).ConfigureAwait(false);
        }

        private static List<string> RunFixtureScript(
            LuaCompatibilityVersion version,
            LuaFixtureHelper fixture
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            List<string> output = new();
            script.Options.DebugPrint = output.Add;
            fixture.RunFixture(script);
            return output;
        }
    }
}
