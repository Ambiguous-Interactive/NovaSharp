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
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.LuaFixtures;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    /// <summary>
    /// Pins callback-boundary error containment: non-callable metamethods stay catchable and
    /// recursive synchronous CLR-to-Lua re-entry raises a bounded Lua C-stack error.
    /// </summary>
    internal sealed class CallbackReentryTUnitTests
    {
        private const string RecursiveSortOutput = "false|C stack overflow";
        private const string RecursiveStringOutput =
            "false|C stack overflow\nfalse|C stack overflow";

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
        public async Task RecursiveSortReentryRaisesCStackOverflow(LuaCompatibilityVersion version)
        {
            List<string> output = RunFixtureScript(
                version,
                LuaFixtureHelper.ForCallingTest<CallbackReentryTUnitTests>()
            );

            await Assert
                .That(string.Join("\n", output))
                .IsEqualTo(RecursiveSortOutput)
                .ConfigureAwait(false);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task RecursiveStringReentryRaisesCStackOverflow(
            LuaCompatibilityVersion version
        )
        {
            List<string> output = RunFixtureScript(
                version,
                LuaFixtureHelper.ForCallingTest<CallbackReentryTUnitTests>()
            );

            await Assert
                .That(string.Join("\n", output))
                .IsEqualTo(RecursiveStringOutput)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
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
        [AllLuaVersions]
        public async Task XpcallHandlerCallbackReserve(LuaCompatibilityVersion version)
        {
            List<string> output = RunFixtureScript(
                version,
                LuaFixtureHelper.ForCallingTest<CallbackReentryTUnitTests>()
            );

            await Assert.That(string.Join("\n", output)).IsEqualTo("false|x").ConfigureAwait(false);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task XpcallMessageHandlerSeesTostringDispatchError(
            LuaCompatibilityVersion version
        )
        {
            List<string> output = RunFixtureScript(
                version,
                LuaFixtureHelper.ForCallingTest<CallbackReentryTUnitTests>()
            );

            await Assert
                .That(string.Join("\n", output))
                .IsEqualTo("false|H:attempt to call a number value")
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task NestedXpcallHandlerRespectsCStackCeiling(LuaCompatibilityVersion version)
        {
            List<string> output = RunFixtureScript(
                version,
                LuaFixtureHelper.ForCallingTest<CallbackReentryTUnitTests>()
            );

            await Assert
                .That(string.Join("\n", output))
                .IsEqualTo("false|false")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task CallsAcrossScriptInstancesShareReentryCeiling()
        {
            Script outer = new(LuaCompatibilityVersion.Latest, CoreModulePresets.Complete);
            outer.Globals.Set("reenter", LuaValue.NewCallback(ReenterAcrossScripts, "reenter"));

            LuaValue outerChunk = outer.LoadString("return reenter()");
            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                outer.Call(outerChunk)
            );

            await Assert.That(exception.Message).Contains("C stack overflow").ConfigureAwait(false);

            Script fresh = new(LuaCompatibilityVersion.Latest, CoreModulePresets.Complete);
            LuaValue freshChunk = fresh.LoadString("return 1");
            await Assert.That(fresh.Call(freshChunk).Number).IsEqualTo(1d).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task BoundedGsubReentryCompletes(LuaCompatibilityVersion version)
        {
            List<string> output = RunFixtureScript(
                version,
                LuaFixtureHelper.ForCallingTest<CallbackReentryTUnitTests>()
            );

            await Assert.That(string.Join("\n", output)).IsEqualTo("true|ok").ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task BoundedMixedCallbackReentryCompletes(LuaCompatibilityVersion version)
        {
            List<string> output = RunFixtureScript(
                version,
                LuaFixtureHelper.ForCallingTest<CallbackReentryTUnitTests>()
            );

            await Assert.That(string.Join("\n", output)).IsEqualTo("true|ok").ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task DiscardedPcallDispatchFailuresDoNotLeakValueStack(
            LuaCompatibilityVersion version
        )
        {
            int baselineDepth = -1;
            int finalDepth = -1;
            int probeCount = 0;
            Script script = new(version, CoreModulePresets.Complete);
            script.Globals.Set(
                "probe",
                LuaValue.NewCallback(
                    (context, _) =>
                    {
                        int depth = context.GetCallingProcessorValueStackDepthForTests();
                        if (probeCount++ == 0)
                        {
                            baselineDepth = depth;
                        }
                        else
                        {
                            finalDepth = depth;
                        }

                        return LuaValue.Nil;
                    },
                    "probe"
                )
            );

            script.DoString(
                """
                local bad = setmetatable({}, { __tostring = 5 })
                probe()
                for _ = 1, 500 do
                    pcall(tostring, bad)
                end
                probe()
                """
            );

            await Assert.That(baselineDepth).IsGreaterThanOrEqualTo(0).ConfigureAwait(false);
            await Assert.That(finalDepth).IsEqualTo(baselineDepth).ConfigureAwait(false);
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
                        List<string> fixtures = new()
                        {
                            nameof(RecursiveStringReentryRaisesCStackOverflow),
                            nameof(RecursiveSortReentryRaisesCStackOverflow),
                            nameof(XpcallMessageHandlerSeesCStackOverflow),
                            nameof(XpcallMessageHandlerSeesTostringDispatchError),
                            nameof(XpcallHandlerCallbackReserve),
                            nameof(NestedXpcallHandlerRespectsCStackCeiling),
                            nameof(BoundedGsubReentryCompletes),
                            nameof(BoundedMixedCallbackReentryCompletes),
                        };
                        foreach (string fixtureName in fixtures)
                        {
                            List<string> lines = RunFixtureScript(
                                LuaCompatibilityVersion.Latest,
                                new LuaFixtureHelper(nameof(CallbackReentryTUnitTests), fixtureName)
                            );
                            output = string.Join("\n", lines);
                            string expected = fixtureName switch
                            {
                                nameof(RecursiveStringReentryRaisesCStackOverflow) =>
                                    RecursiveStringOutput,
                                nameof(RecursiveSortReentryRaisesCStackOverflow) =>
                                    RecursiveSortOutput,
                                nameof(XpcallMessageHandlerSeesCStackOverflow) =>
                                    "false|H:C stack overflow",
                                nameof(XpcallMessageHandlerSeesTostringDispatchError) =>
                                    "false|H:attempt to call a number value",
                                nameof(XpcallHandlerCallbackReserve) => "false|x",
                                nameof(BoundedGsubReentryCompletes) => "true|ok",
                                nameof(BoundedMixedCallbackReentryCompletes) => "true|ok",
                                _ => "false|false",
                            };
                            if (output != expected)
                            {
                                throw new InvalidOperationException(
                                    string.Concat(
                                        fixtureName,
                                        " produced '",
                                        output,
                                        "' instead of '",
                                        expected,
                                        "'"
                                    )
                                );
                            }
                        }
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
        }

        private static LuaValue ReenterAcrossScripts(
            ScriptExecutionContext context,
            CallbackArguments args
        )
        {
            Script nested = new(LuaCompatibilityVersion.Latest, CoreModulePresets.Complete);
            nested.Globals.Set("reenter", LuaValue.NewCallback(ReenterAcrossScripts, "reenter"));
            LuaValue chunk = nested.LoadString("return reenter()");
            return nested.Call(chunk);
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
