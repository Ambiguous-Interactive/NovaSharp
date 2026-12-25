namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Smoke
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Core;
    using global::WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using global::WallstopStudios.NovaSharp.Tests.TestInfrastructure.LuaFixtures;
    using global::WallstopStudios.NovaSharp.Tests.TestInfrastructure.Scopes;
    using global::WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    [SuppressMessage(
        "Performance",
        "CA1849:Call async methods when in an async method",
        Justification = "These smoke tests intentionally exercise the sync facade API because it is the B0 hot path contract."
    )]
    internal sealed class NovaSharpFacadeSmokeTUnitTests
    {
        [Test]
        [AllLuaVersions]
        public async Task RunEvaluatesExpressionAcrossAllVersions(LuaCompatibilityVersion version)
        {
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
            };
            using LuaEngine lua = LuaEngine.Create(options);

            LuaValue result = lua.Run("return 40 + 2");

            // Lua 5.1/5.2 integer-syntax literals materialize as floats
            LuaKind expectedKind =
                version >= LuaCompatibilityVersion.Lua53 ? LuaKind.Integer : LuaKind.Float;
            await Assert.That(result.Kind).IsEqualTo(expectedKind).ConfigureAwait(false);
            await Assert.That(result.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task CallInvokesLuaFunctionAcrossAllVersions(LuaCompatibilityVersion version)
        {
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
            };
            using LuaEngine lua = LuaEngine.Create(options);
            LuaFunction add = lua.Run("return function(a, b) return a + b end").AsFunction();

            LuaValue result = lua.Call(add, 20, 22);

            await Assert.That(result.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task CreateCallbackExposesHostFunctionAcrossAllVersions(
            LuaCompatibilityVersion version
        )
        {
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
            };
            using LuaEngine lua = LuaEngine.Create(options);
            bool sawExpectedEngine = false;
            lua.Globals["add"] = lua.CreateCallback(
                (context, args) =>
                {
                    sawExpectedEngine = ReferenceEquals(context.Engine, lua);
                    return LuaValue.FromInteger(args[0].AsInteger() + args[1].AsInteger());
                },
                "add"
            );

            LuaValue result = lua.Run("return add(20, 22)");

            await Assert.That(result.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
            await Assert.That(sawExpectedEngine).IsTrue().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task CreateCallbackReceivesExpandedTupleArguments(
            LuaCompatibilityVersion version
        )
        {
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
            };
            using LuaEngine lua = LuaEngine.Create(options);
            int observedCount = 0;
            lua.Globals["sum"] = lua.CreateCallback(
                (context, args) =>
                {
                    observedCount = args.Length;
                    long total = 0;
                    for (int index = 0; index < args.Length; index++)
                    {
                        total += args[index].AsInteger();
                    }

                    return LuaValue.FromInteger(total);
                },
                "sum"
            );

            LuaValue result = lua.Run(
                "local function triple() return 10, 20, 12 end return sum(triple())"
            );

            await Assert.That(result.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
            await Assert.That(observedCount).IsEqualTo(3).ConfigureAwait(false);

            lua.Globals["fail"] = lua.CreateCallback(
                (context, args) => throw new ArgumentException("tuple callback failure"),
                "fail"
            );
            LuaRuntimeException error = Assert.Throws<LuaRuntimeException>(() =>
                lua.Run("local function triple() return 1, 2, 3 end return fail(triple())")
            );
            await Assert
                .That(error.Message)
                .Contains("tuple callback failure")
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task CallbacksReturnRuntimeUserdataUnchanged(LuaCompatibilityVersion version)
        {
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
            };
            options.Modules |= LuaCoreModules.Dynamic | LuaCoreModules.Json | LuaCoreModules.Io;
            using LuaEngine lua = LuaEngine.Create(options);
            lua.Globals["echo"] = lua.CreateCallback((context, args) => args[0], "echo");

            // Hosts receive runtime-owned userdata as LuaValue handles, so a value a callback
            // returns needs no CLR conversion or registered descriptor.
            LuaValue result = RunCallbackFixture(lua);

            await Assert
                .That(result.AsString())
                .IsEqualTo("2,true,file,true")
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task CallbackLuaRuntimeExceptionRaisesCatchableLuaError(
            LuaCompatibilityVersion version
        )
        {
            using LuaEngine lua = CreateEngine(version);
            lua.Globals["fail"] = lua.CreateCallback(
                (context, args) => throw new LuaRuntimeException("host failure"),
                "fail"
            );

            LuaValue fixtureResult = RunCallbackFixture(lua);
            LuaRuntimeException uncaught = Assert.Throws<LuaRuntimeException>(() =>
                lua.Run("fail()")
            );

            await Assert.That(fixtureResult.AsBoolean()).IsTrue().ConfigureAwait(false);
            await Assert.That(uncaught.Message).Contains("host failure").ConfigureAwait(false);
            await Assert
                .That(CountOccurrences(uncaught.Message, "[compatibility:"))
                .IsEqualTo(1)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task FacadeCallsAppendCompatibilitySuffixOnce(LuaCompatibilityVersion version)
        {
            using LuaEngine lua = CreateEngine(version);
            LuaFunction fail = lua.Run("return function(...) error('facade call failure', 0) end")
                .AsFunction();
            LuaValue[] arguments =
            {
                LuaValue.FromInteger(1),
                LuaValue.FromInteger(2),
                LuaValue.FromInteger(3),
            };

            LuaRuntimeException[] errors =
            {
                Assert.Throws<LuaRuntimeException>(() => fail.Call()),
                Assert.Throws<LuaRuntimeException>(() => fail.Call(arguments[0])),
                Assert.Throws<LuaRuntimeException>(() => fail.Call(arguments[0], arguments[1])),
                Assert.Throws<LuaRuntimeException>(() =>
                    fail.Call(arguments[0], arguments[1], arguments[2])
                ),
                Assert.Throws<LuaRuntimeException>(() => lua.Call(fail)),
                Assert.Throws<LuaRuntimeException>(() => lua.Call(fail, arguments)),
            };

            foreach (LuaRuntimeException error in errors)
            {
                await Assert
                    .That(CountOccurrences(error.Message, "[compatibility:"))
                    .IsEqualTo(1)
                    .ConfigureAwait(false);
                await Assert
                    .That(error.Message)
                    .Contains("facade call failure")
                    .ConfigureAwait(false);
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task CallbackPropagatesNestedCallErrorValue(LuaCompatibilityVersion version)
        {
            using LuaEngine lua = CreateEngine(version);
            RegisterRelay(lua);

            LuaValue fixtureResult = RunCallbackFixture(lua);

            await Assert.That(fixtureResult.AsBoolean()).IsTrue().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task CallbackPropagatesNestedRuntimeErrorUnchanged(
            LuaCompatibilityVersion version
        )
        {
            using LuaEngine lua = CreateEngine(version);
            RegisterRelay(lua);

            LuaValue fixtureResult = RunCallbackFixture(lua);

            await Assert.That(fixtureResult.AsBoolean()).IsTrue().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task CallbackDoesNotPassAnotherEnginesErrorValue(
            LuaCompatibilityVersion version
        )
        {
            using LuaEngine lua = CreateEngine(version);
            using LuaEngine other = LuaEngine.Create(
                new LuaEngineOptions
                {
                    Version = LuaVersionData.ToFacadeVersion(version),
                    Sandbox = new LuaSandboxOptions { MaxInstructions = 10_000 },
                }
            );
            other.Run(
                "function thrower(kind) if kind == 'table' then error({ code = 7 }) end "
                    + "error('foreign failure') end "
                    + "function spin() while true do end end"
            );
            LuaFunction foreignThrower = other.Globals["thrower"].AsFunction();
            LuaFunction foreignSpin = other.Globals["spin"].AsFunction();
            lua.Globals["foreignRelay"] = lua.CreateCallback(
                (context, args) => other.Call(foreignThrower, args[0]),
                "foreignRelay"
            );
            lua.Globals["foreignSpin"] = lua.CreateCallback(
                (context, args) => other.Call(foreignSpin),
                "foreignSpin"
            );

            LuaValue fixtureResult = RunCallbackFixture(lua);
            LuaRuntimeException uncaughtSpin = Assert.Throws<LuaRuntimeException>(() =>
                lua.Run("foreignSpin()")
            );

            await Assert.That(fixtureResult.AsBoolean()).IsTrue().ConfigureAwait(false);
            await Assert
                .That(uncaughtSpin.GetType())
                .IsEqualTo(typeof(LuaRuntimeException))
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task StandardStreamsRouteIoLibrary(LuaCompatibilityVersion version)
        {
            using MemoryStream input = new MemoryStream(
                Encoding.UTF8.GetBytes("first line\nsecond line\n")
            );
            using MemoryStream output = new MemoryStream();
            using MemoryStream error = new MemoryStream();
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
                StandardInput = input,
                StandardOutput = output,
                StandardError = error,
            };

            LuaValue fixtureResult;
            using (LuaEngine lua = LuaEngine.Create(options))
            {
                fixtureResult = RunCallbackFixture(lua);
            }

            await Assert.That(fixtureResult.AsBoolean()).IsTrue().ConfigureAwait(false);
            await Assert
                .That(Encoding.UTF8.GetString(output.ToArray()))
                .IsEqualTo("out:first line")
                .ConfigureAwait(false);
            await Assert
                .That(Encoding.UTF8.GetString(error.ToArray()))
                .IsEqualTo("err:second line")
                .ConfigureAwait(false);
            await Assert.That(output.CanWrite).IsTrue().ConfigureAwait(false);
            await Assert.That(input.CanRead).IsTrue().ConfigureAwait(false);
        }

        [Test]
        public async Task OptionsCopyConstructorCopiesStandardStreams()
        {
            using MemoryStream input = new MemoryStream();
            using MemoryStream output = new MemoryStream();
            using MemoryStream error = new MemoryStream();
            LuaEngineOptions source = new LuaEngineOptions
            {
                StandardInput = input,
                StandardOutput = output,
                StandardError = error,
            };

            LuaEngineOptions copy = new LuaEngineOptions(source);

            await Assert.That(copy.StandardInput).IsSameReferenceAs(input).ConfigureAwait(false);
            await Assert.That(copy.StandardOutput).IsSameReferenceAs(output).ConfigureAwait(false);
            await Assert.That(copy.StandardError).IsSameReferenceAs(error).ConfigureAwait(false);
            await Assert
                .That(LuaEngineOptions.Default.StandardOutput)
                .IsNull()
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task StandardOutputCapturesPrintInOrder(LuaCompatibilityVersion version)
        {
            using MemoryStream output = new MemoryStream();
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
                StandardOutput = output,
            };

            LuaValue fixtureResult;
            using (LuaEngine lua = LuaEngine.Create(options))
            {
                fixtureResult = RunCallbackFixture(lua);
            }

            await Assert.That(fixtureResult.AsBoolean()).IsTrue().ConfigureAwait(false);
            await Assert
                .That(ReadNormalizedText(output))
                .IsEqualTo("first\t1\nsecond\nthird\n")
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task PrintSharesStandardOutputHandle(LuaCompatibilityVersion version)
        {
            using MemoryStream output = new MemoryStream();
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
                StandardOutput = output,
            };

            LuaEngine lua = LuaEngine.Create(options);
            LuaValue fixtureResult = RunCallbackFixture(lua);
            string afterRun = ReadNormalizedText(output);
            lua.Dispose();

            await Assert.That(fixtureResult.AsBoolean()).IsTrue().ConfigureAwait(false);
            await Assert
                .That(afterRun)
                .IsEqualTo(version == LuaCompatibilityVersion.Lua51 ? string.Empty : "ab\nc\n")
                .ConfigureAwait(false);
            await Assert
                .That(ReadNormalizedText(output))
                .IsEqualTo("ab\nc\n")
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task DisposeIgnoresStandardOutputDisposedByHost(
            LuaCompatibilityVersion version
        )
        {
            MemoryStream output = new MemoryStream();
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
                StandardOutput = output,
            };

            LuaEngine lua = LuaEngine.Create(options);
            LuaValue fixtureResult = RunCallbackFixture(lua);
            output.Dispose();
            lua.Dispose();

            await Assert.That(fixtureResult.AsBoolean()).IsTrue().ConfigureAwait(false);
            await Assert.That(output.CanWrite).IsFalse().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task DisposeIgnoresStandardOutputFailures(LuaCompatibilityVersion version)
        {
            using FailingWriteStream output = new FailingWriteStream();
            using MemoryStream error = new MemoryStream();
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
                StandardOutput = output,
                StandardError = error,
            };

            LuaEngine lua = LuaEngine.Create(options);
            LuaValue fixtureResult = RunCallbackFixture(lua);
            long bufferedErrorLength = error.Length;
            lua.Dispose();

            await Assert.That(fixtureResult.AsBoolean()).IsTrue().ConfigureAwait(false);
            await Assert.That(bufferedErrorLength).IsEqualTo(0L).ConfigureAwait(false);
            await Assert.That(output.WriteAttempts).IsGreaterThan(0).ConfigureAwait(false);
            await Assert
                .That(Encoding.UTF8.GetString(error.ToArray()))
                .IsEqualTo("err")
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task PrintIgnoresStandardOutputAccessFailures(LuaCompatibilityVersion version)
        {
            using FailingWriteStream output = new FailingWriteStream(denyAccess: true);
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
                StandardOutput = output,
            };

            LuaValue fixtureResult;
            using (LuaEngine lua = LuaEngine.Create(options))
            {
                fixtureResult = RunCallbackFixture(lua);
            }

            await Assert
                .That(fixtureResult.AsString())
                .IsEqualTo("after print")
                .ConfigureAwait(false);
            await Assert.That(output.WriteAttempts).IsGreaterThan(0).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task PrintIgnoresStandardOutputFailures(LuaCompatibilityVersion version)
        {
            MemoryStream output = new MemoryStream();
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
                StandardOutput = output,
            };

            LuaValue fixtureResult;
            using (LuaEngine lua = LuaEngine.Create(options))
            {
                output.Dispose();
                fixtureResult = RunCallbackFixture(lua);
            }

            await Assert
                .That(fixtureResult.AsString())
                .IsEqualTo("after print")
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task PrintUsesStandardOutputWithoutIoLibrary(LuaCompatibilityVersion version)
        {
            using MemoryStream output = new MemoryStream();
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
                Modules = LuaCoreModules.GlobalConsts | LuaCoreModules.Basic,
                StandardOutput = output,
            };

            LuaValue fixtureResult;
            using (LuaEngine lua = LuaEngine.Create(options))
            {
                fixtureResult = RunCallbackFixture(lua);
            }

            await Assert.That(fixtureResult.AsBoolean()).IsTrue().ConfigureAwait(false);
            await Assert
                .That(ReadNormalizedText(output))
                .IsEqualTo("no io\tnil\n")
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task DisposeFlushesBufferedStandardOutput(LuaCompatibilityVersion version)
        {
            using MemoryStream output = new MemoryStream();
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
                StandardOutput = output,
            };

            LuaEngine lua = LuaEngine.Create(options);
            LuaValue fixtureResult = RunCallbackFixture(lua);
            long bufferedLength = output.Length;
            lua.Dispose();
            lua.Dispose();

            await Assert.That(fixtureResult.AsBoolean()).IsTrue().ConfigureAwait(false);
            await Assert.That(bufferedLength).IsEqualTo(0L).ConfigureAwait(false);
            await Assert
                .That(Encoding.UTF8.GetString(output.ToArray()))
                .IsEqualTo("buffered")
                .ConfigureAwait(false);
            await Assert.That(output.CanWrite).IsTrue().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task DisposeClosesBufferedScriptOpenedFile(LuaCompatibilityVersion version)
        {
            using TempFileScope temp = TempFileScope.CreateEmpty();
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
            };

            LuaEngine lua = LuaEngine.Create(options);
            lua.Globals["path"] = temp.FilePath;
            LuaValue fixtureResult = RunCallbackFixture(lua);
            long bufferedLength = new FileInfo(temp.FilePath).Length;
            lua.Dispose();

            await Assert.That(fixtureResult.AsBoolean()).IsTrue().ConfigureAwait(false);
            await Assert.That(bufferedLength).IsEqualTo(0L).ConfigureAwait(false);
            await Assert
                .That(await File.ReadAllTextAsync(temp.FilePath).ConfigureAwait(false))
                .IsEqualTo("buffered file")
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task DisposeClosesReplacedDefaultOutputFile(LuaCompatibilityVersion version)
        {
            using TempFileScope temp = TempFileScope.CreateEmpty();
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
            };

            LuaEngine lua = LuaEngine.Create(options);
            lua.Globals["path"] = temp.FilePath;
            LuaValue fixtureResult = RunCallbackFixture(lua);
            long bufferedLength = new FileInfo(temp.FilePath).Length;
            lua.Dispose();

            await Assert.That(fixtureResult.AsBoolean()).IsTrue().ConfigureAwait(false);
            await Assert.That(bufferedLength).IsEqualTo(0L).ConfigureAwait(false);
            await Assert
                .That(await File.ReadAllTextAsync(temp.FilePath).ConfigureAwait(false))
                .IsEqualTo("default output")
                .ConfigureAwait(false);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task Bit32CompatibilityWarningWritesStandardError(
            LuaCompatibilityVersion version
        )
        {
            using MemoryStream output = new MemoryStream();
            using MemoryStream error = new MemoryStream();
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
                StandardOutput = output,
                StandardError = error,
            };

            LuaValue fixtureResult;
            using (LuaEngine lua = LuaEngine.Create(options))
            {
                fixtureResult = RunCallbackFixture(lua);
            }

            string errorText = ReadNormalizedText(error);
            await Assert.That(fixtureResult.AsBoolean()).IsTrue().ConfigureAwait(false);
            await Assert
                .That(ReadNormalizedText(output))
                .IsEqualTo(string.Empty)
                .ConfigureAwait(false);
            await Assert.That(errorText).Contains("require('bit32')").ConfigureAwait(false);
            await Assert
                .That(errorText.Split("require('bit32')").Length - 1)
                .IsEqualTo(1)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task DebugDebugReadsStandardInputAndWritesErrorsToStandardError(
            LuaCompatibilityVersion version
        )
        {
            using MemoryStream input = new MemoryStream(
                Encoding.UTF8.GetBytes("error('boom')\n"),
                writable: false
            );
            using MemoryStream output = new MemoryStream();
            using MemoryStream error = new MemoryStream();
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
                StandardInput = input,
                StandardOutput = output,
                StandardError = error,
            };
            options.Modules |= LuaCoreModules.Debug;

            LuaValue fixtureResult;
            using (LuaEngine lua = LuaEngine.Create(options))
            {
                fixtureResult = RunCallbackFixture(lua);
            }

            string errorText = ReadNormalizedText(error);
            await Assert.That(fixtureResult.IsNil).IsTrue().ConfigureAwait(false);
            await Assert
                .That(ReadNormalizedText(output))
                .IsEqualTo(string.Empty)
                .ConfigureAwait(false);
            await Assert.That(errorText).Contains("lua_debug> ").ConfigureAwait(false);
            await Assert.That(errorText).Contains("boom").ConfigureAwait(false);
            await Assert.That(input.CanRead).IsTrue().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task DebugDebugWritesPromptToStandardErrorWithoutStandardInput(
            LuaCompatibilityVersion version
        )
        {
            using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                new WallstopStudios.NovaSharp.Interpreter.Platforms.LimitedPlatformAccessor()
            );
            using MemoryStream error = new MemoryStream();
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
                StandardError = error,
            };
            options.Modules |= LuaCoreModules.Debug;

            LuaValue fixtureResult;
            string promptBeforeDispose;
            using (LuaEngine lua = LuaEngine.Create(options))
            {
                fixtureResult = RunCallbackFixture(lua);
                promptBeforeDispose = ReadNormalizedText(error);
            }

            await Assert.That(fixtureResult.IsNil).IsTrue().ConfigureAwait(false);
            await Assert.That(promptBeforeDispose).IsEqualTo("lua_debug> ").ConfigureAwait(false);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task WarnSharesBufferedStandardErrorOrder(LuaCompatibilityVersion version)
        {
            using MemoryStream error = new MemoryStream();
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
                StandardError = error,
            };

            LuaValue fixtureResult;
            using (LuaEngine lua = LuaEngine.Create(options))
            {
                fixtureResult = RunCallbackFixture(lua);

                // Warnings flush the shared stderr buffer so hosts observe them before disposal.
                await Assert
                    .That(ReadNormalizedText(error))
                    .IsEqualTo("beforeLua warning: after\n")
                    .ConfigureAwait(false);
            }

            await Assert.That(fixtureResult.AsBoolean()).IsTrue().ConfigureAwait(false);
            await Assert
                .That(ReadNormalizedText(error))
                .IsEqualTo("beforeLua warning: after\n")
                .ConfigureAwait(false);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task WarnWritesToStandardError(LuaCompatibilityVersion version)
        {
            using MemoryStream error = new MemoryStream();
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
                StandardError = error,
            };

            LuaValue fixtureResult;
            using (LuaEngine lua = LuaEngine.Create(options))
            {
                fixtureResult = RunCallbackFixture(lua);
            }

            await Assert.That(fixtureResult.AsBoolean()).IsTrue().ConfigureAwait(false);
            await Assert
                .That(ReadNormalizedText(error))
                .IsEqualTo("Lua warning: hot dog\n")
                .ConfigureAwait(false);
            await Assert.That(error.CanWrite).IsTrue().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task LoadfileReadsStandardInput(LuaCompatibilityVersion version)
        {
            using MemoryStream input = new MemoryStream(Encoding.UTF8.GetBytes("return 40 + 2"));
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
                StandardInput = input,
            };

            LuaValue fixtureResult;
            using (LuaEngine lua = LuaEngine.Create(options))
            {
                fixtureResult = RunCallbackFixture(lua);
            }

            await Assert.That(fixtureResult.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
            await Assert.That(input.CanRead).IsTrue().ConfigureAwait(false);
        }

        [Test]
        public async Task CreateRejectsUnusableStandardStreams()
        {
            MemoryStream closed = new MemoryStream();
            closed.Dispose();
            using MemoryStream readOnly = new MemoryStream(new byte[1], writable: false);

            ArgumentException input = Assert.Throws<ArgumentException>(() =>
                LuaEngine.Create(new LuaEngineOptions { StandardInput = closed })
            );
            ArgumentException output = Assert.Throws<ArgumentException>(() =>
                LuaEngine.Create(new LuaEngineOptions { StandardOutput = readOnly })
            );
            ArgumentException error = Assert.Throws<ArgumentException>(() =>
                LuaEngine.Create(new LuaEngineOptions { StandardError = readOnly })
            );

            await Assert
                .That(input.Message)
                .Contains("LuaEngineOptions.StandardInput must be readable.")
                .ConfigureAwait(false);
            await Assert
                .That(output.Message)
                .Contains("LuaEngineOptions.StandardOutput must be writable.")
                .ConfigureAwait(false);
            await Assert
                .That(error.Message)
                .Contains("LuaEngineOptions.StandardError must be writable.")
                .ConfigureAwait(false);
            await Assert.That(input.ParamName).IsEqualTo("options").ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task CallbackHostExceptionKeepsHostMessage(LuaCompatibilityVersion version)
        {
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
                Sandbox = new LuaSandboxOptions { MaxInstructions = 10_000 },
            };
            using LuaEngine lua = LuaEngine.Create(options);
            lua.Globals["wrapNested"] = lua.CreateCallback(
                (context, args) =>
                {
                    try
                    {
                        return context.Engine.Run(args[0].AsString(), "nestedchunk");
                    }
                    catch (LuaException exception)
                    {
                        throw new LuaRuntimeException("config invalid", exception.InnerException);
                    }
                },
                "wrapNested"
            );

            LuaValue fixtureResult = RunCallbackFixture(lua);
            LuaRuntimeException uncaughtViolation = Assert.Throws<LuaRuntimeException>(() =>
                lua.Run("wrapNested('while true do end')")
            );

            await Assert.That(fixtureResult.AsBoolean()).IsTrue().ConfigureAwait(false);
            await Assert
                .That(uncaughtViolation.GetType())
                .IsEqualTo(typeof(LuaRuntimeException))
                .ConfigureAwait(false);
            await Assert
                .That(uncaughtViolation.Message)
                .Contains("config invalid")
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task CallbackNestedSyntaxErrorOmitsCompatibilitySuffix(
            LuaCompatibilityVersion version
        )
        {
            using LuaEngine lua = CreateEngine(version);
            lua.Globals["runNested"] = lua.CreateCallback(
                (context, args) => context.Engine.Run(args[0].AsString(), "nestedchunk"),
                "runNested"
            );

            LuaValue fixtureResult = RunCallbackFixture(lua);
            LuaSyntaxException direct = Assert.Throws<LuaSyntaxException>(() => lua.Run("x = = 1"));
            LuaRuntimeException relayed = Assert.Throws<LuaRuntimeException>(() =>
                lua.Run("runNested('x = = 1')")
            );

            await Assert.That(fixtureResult.AsBoolean()).IsTrue().ConfigureAwait(false);
            await Assert
                .That(CountOccurrences(direct.Message, "[compatibility:"))
                .IsEqualTo(1)
                .ConfigureAwait(false);
            await Assert
                .That(CountOccurrences(relayed.Message, "[compatibility:"))
                .IsEqualTo(1)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task CallbackKeepsNestedSandboxViolation(LuaCompatibilityVersion version)
        {
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
                Sandbox = new LuaSandboxOptions { MaxInstructions = 10_000 },
            };
            using LuaEngine lua = LuaEngine.Create(options);
            RegisterRelay(lua);
            LuaFunction relay = lua.Globals["relay"].AsFunction();
            LuaValue[] relays =
            {
                lua.Globals["relay"],
                lua.CreateCallback(
                    (context, args) =>
                        context.Engine.CreateCoroutine(args[0].AsFunction()).Resume(),
                    "relayCoroutine"
                ),
                lua.CreateCallback(
                    (context, args) => context.Engine.Call(relay, args[0]),
                    "relayTwice"
                ),
                lua.CreateCallback(
                    (context, args) => args[0].AsFunction().Call(),
                    "relayFunctionCall"
                ),
                lua.CreateCallback(
                    (context, args) =>
                        context.Engine.Compile("local spin = ...; return spin()").Run(args[0]),
                    "relayChunk"
                ),
            };

            foreach (LuaValue relayUnderTest in relays)
            {
                lua.Globals["relayUnderTest"] = relayUnderTest;
                LuaSandboxException violation = Assert.Throws<LuaSandboxException>(() =>
                    RunCallbackFixture(lua)
                );

                await Assert
                    .That(violation.ViolationKind)
                    .IsEqualTo(LuaSandboxViolationKind.InstructionLimitExceeded)
                    .ConfigureAwait(false);
                await Assert
                    .That(violation.ConfiguredLimit)
                    .IsEqualTo(10_000)
                    .ConfigureAwait(false);
                await Assert
                    .That(CountOccurrences(violation.Message, "[compatibility:"))
                    .IsEqualTo(1)
                    .ConfigureAwait(false);
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task CompileReturnsReusableChunkAcrossAllVersions(
            LuaCompatibilityVersion version
        )
        {
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
            };
            using LuaEngine lua = LuaEngine.Create(options);
            LuaChunk chunk = lua.Compile("local value = ...; return value * 2");

            LuaValue first = chunk.Run(21);
            LuaValue second = chunk.Run(12);

            await Assert.That(first.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
            await Assert.That(second.AsInteger()).IsEqualTo(24).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task ExecutionReturnsFirstResultAcrossAllVersions(
            LuaCompatibilityVersion version
        )
        {
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
            };
            using LuaEngine lua = LuaEngine.Create(options);
            LuaFunction function = lua.Run("return function() return 42, 99 end").AsFunction();
            LuaChunk chunk = lua.Compile("return 42, 99");
            LuaFunction countArguments = lua.Run("return function(...) return select('#', ...) end")
                .AsFunction();
            LuaValue noResult = lua.Run("return");

            await Assert
                .That(lua.Run("return 42, 99").AsInteger())
                .IsEqualTo(42)
                .ConfigureAwait(false);
            await Assert.That(lua.Call(function).AsInteger()).IsEqualTo(42).ConfigureAwait(false);
            await Assert.That(chunk.Run().AsInteger()).IsEqualTo(42).ConfigureAwait(false);
            await Assert.That(noResult.IsNil).IsTrue().ConfigureAwait(false);
            await Assert
                .That(lua.Call(countArguments, noResult).AsInteger())
                .IsEqualTo(1)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task GlobalsAndCreatedTableRoundTripAcrossAllVersions(
            LuaCompatibilityVersion version
        )
        {
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
            };
            using LuaEngine lua = LuaEngine.Create(options);
            LuaTable table = lua.CreateTable();
            table["speed"] = 7;
            table[1] = "front";
            lua.Globals["config"] = table.ToValue();

            LuaTable returned = lua.Run("config.answer = config.speed * 6; return config")
                .AsTable();

            await Assert.That(returned["answer"].AsInteger()).IsEqualTo(42).ConfigureAwait(false);
            await Assert.That(returned["speed"].AsInteger()).IsEqualTo(7).ConfigureAwait(false);
            await Assert.That(returned[1].AsString()).IsEqualTo("front").ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task TryGetNextTraversesTablesWithoutSnapshots(LuaCompatibilityVersion version)
        {
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
            };
            using LuaEngine lua = LuaEngine.Create(options);
            LuaTable table = lua.CreateTable();
            table["first"] = 1;
            table["second"] = 2;
            table[3] = 3;

            int count = 0;
            long sum = 0;
            LuaValue cursor = LuaValue.Nil;
            while (table.TryGetNext(cursor, out LuaValue key, out LuaValue value))
            {
                if (key.IsNil)
                {
                    break;
                }

                count++;
                sum += value.AsInteger();
                cursor = key;
            }

            bool rejected = table.TryGetNext(LuaValue.FromString("missing"), out _, out _);
            await Assert.That(count).IsEqualTo(3).ConfigureAwait(false);
            await Assert.That(sum).IsEqualTo(6L).ConfigureAwait(false);
            await Assert.That(rejected).IsFalse().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task CoroutineResumesYieldedValuesAcrossAllVersions(
            LuaCompatibilityVersion version
        )
        {
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
            };
            using LuaEngine lua = LuaEngine.Create(options);
            LuaFunction function = lua.Run(
                    "return function(value) coroutine.yield(value + 1); return value + 2 end"
                )
                .AsFunction();
            LuaCoroutine coroutine = lua.CreateCoroutine(function);
            LuaCoroutine roundTrippedCoroutine = coroutine.ToValue().AsCoroutine();

            LuaValue yielded = roundTrippedCoroutine.Resume(40);
            LuaValue completed = roundTrippedCoroutine.Resume();

            await Assert.That(yielded.AsInteger()).IsEqualTo(41).ConfigureAwait(false);
            await Assert.That(completed.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
            await Assert
                .That(roundTrippedCoroutine.State)
                .IsEqualTo(LuaCoroutineState.Dead)
                .ConfigureAwait(false);
        }

        [Test]
        [Arguments(LuaCompatibilityVersion.Lua54)]
        [Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task CoroutineClosePreservesErrorTuple(LuaCompatibilityVersion version)
        {
            LuaEngineOptions options = new LuaEngineOptions
            {
                Version = LuaVersionData.ToFacadeVersion(version),
            };
            using LuaEngine lua = LuaEngine.Create(options);
            LuaFunction function = lua.Run(
                    @"
                    local function new_closable()
                        local resource = {}
                        return setmetatable(resource, {
                            __close = function(_, err)
                                error('close failure', 0)
                            end
                        })
                    end

                    return function()
                        local resource <close> = new_closable()
                        coroutine.yield('pause')
                    end
                "
                )
                .AsFunction();
            LuaCoroutine coroutine = lua.CreateCoroutine(function);

            LuaValue yielded = coroutine.Resume();
            LuaValue closeResult = coroutine.Close();
            LuaValue[] closeValues = closeResult.AsTuple();

            await Assert.That(yielded.AsString()).IsEqualTo("pause").ConfigureAwait(false);
            await Assert.That(closeValues[0].AsBoolean()).IsFalse().ConfigureAwait(false);
            await Assert
                .That(closeValues[1].AsString())
                .Contains("close failure")
                .ConfigureAwait(false);
            await Assert.That(closeResult.OwnerScript).IsNull().ConfigureAwait(false);
            await Assert.That(closeValues[0].OwnerScript).IsNull().ConfigureAwait(false);
            await Assert.That(closeValues[1].OwnerScript).IsNull().ConfigureAwait(false);

            closeValues[0] = LuaValue.FromBoolean(true);

            await Assert.That(closeResult.AsTuple()[0].AsBoolean()).IsFalse().ConfigureAwait(false);

            lua.Dispose();

            await Assert.That(closeResult.AsTuple().Length).IsEqualTo(2).ConfigureAwait(false);
        }

        [Test]
        public async Task ScalarEqualityUsesLuaValueSemantics()
        {
            LuaValue integer = LuaValue.FromInteger(256);
            LuaValue equivalentInteger = LuaValue.FromInteger(256);
            LuaValue differentInteger = LuaValue.FromInteger(257);
            LuaValue text = LuaValue.FromString("same");
            object boxedInteger = equivalentInteger;
            LuaValue implicitBoolean = true;
            LuaValue implicitInteger = 42;
            LuaValue implicitLong = 43L;
            LuaValue implicitNumber = 1.5d;
            LuaValue implicitString = "text";
            LuaValue? absent = default;
            string nullString = null;
            LuaValue handledNullString = nullString;

            await Assert.That(integer == equivalentInteger).IsTrue().ConfigureAwait(false);
            await Assert.That(text == LuaValue.FromString("same")).IsTrue().ConfigureAwait(false);
            await Assert
                .That(LuaValue.FromInteger(42) == LuaValue.FromNumber(42.0))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(integer.Equals(equivalentInteger)).IsTrue().ConfigureAwait(false);
            await Assert.That(integer.Equals(boxedInteger)).IsTrue().ConfigureAwait(false);
            await Assert
                .That(integer.GetHashCode())
                .IsEqualTo(LuaValue.FromNumber(256d).GetHashCode())
                .ConfigureAwait(false);
            await Assert.That(integer != differentInteger).IsTrue().ConfigureAwait(false);
            await Assert.That(default(LuaValue) == LuaValue.Nil).IsTrue().ConfigureAwait(false);
            await Assert.That(LuaValue.Nil.IsNil).IsTrue().ConfigureAwait(false);
            await Assert.That(integer.ToString()).IsEqualTo("256").ConfigureAwait(false);
            await Assert.That(integer.IsNil).IsFalse().ConfigureAwait(false);
            await Assert.That(integer.IsNumber).IsTrue().ConfigureAwait(false);
            await Assert.That(integer.IsString).IsFalse().ConfigureAwait(false);
            await Assert.That(integer.IsTable).IsFalse().ConfigureAwait(false);
            await Assert.That(integer.IsFunction).IsFalse().ConfigureAwait(false);
            await Assert.That(text.IsNil).IsFalse().ConfigureAwait(false);
            await Assert.That(text.IsNumber).IsFalse().ConfigureAwait(false);
            await Assert.That(text.IsString).IsTrue().ConfigureAwait(false);
            await Assert.That(text.IsTable).IsFalse().ConfigureAwait(false);
            await Assert.That(text.IsFunction).IsFalse().ConfigureAwait(false);
            await Assert.That(implicitBoolean.AsBoolean()).IsTrue().ConfigureAwait(false);
            await Assert.That(implicitInteger.AsInteger()).IsEqualTo(42L).ConfigureAwait(false);
            await Assert.That(implicitLong.AsInteger()).IsEqualTo(43L).ConfigureAwait(false);
            await Assert.That(implicitNumber.AsNumber()).IsEqualTo(1.5d).ConfigureAwait(false);
            await Assert.That(implicitString.AsString()).IsEqualTo("text").ConfigureAwait(false);
            await Assert.That(absent.HasValue).IsFalse().ConfigureAwait(false);
            await Assert.That(handledNullString.IsNil).IsTrue().ConfigureAwait(false);
        }

        [Test]
        public async Task ScalarResultsDoNotCaptureEngineOwner()
        {
            using LuaEngine lua = LuaEngine.Create();
            LuaValue integer = lua.Run("return 42");
            LuaValue boolean = lua.Run("return true");
            LuaValue text = lua.Run("return 'scalar'");
            LuaTable table = lua.Run("return { value = 42 }").AsTable();
            LuaValue tableScalar = table["value"];
            LuaValue function = lua.Run("return function() return 42 end");
            LuaValue tableValue = table.ToValue();

            await Assert.That(integer.OwnerScript).IsNull().ConfigureAwait(false);
            await Assert.That(boolean.OwnerScript).IsNull().ConfigureAwait(false);
            await Assert.That(text.OwnerScript).IsNull().ConfigureAwait(false);
            await Assert.That(tableScalar.OwnerScript).IsNull().ConfigureAwait(false);
            await Assert
                .That(function.OwnerScript)
                .IsSameReferenceAs(lua.Script)
                .ConfigureAwait(false);
            await Assert
                .That(tableValue.OwnerScript)
                .IsSameReferenceAs(lua.Script)
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AsIntegerRejectsNonIntegralNumbers()
        {
            using LuaEngine lua = LuaEngine.Create();
            LuaValue value = lua.Run("return 1.5");
            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() =>
                LuaValue.FromString("not an integer").AsInteger()
            );
            InvalidOperationException numberException = Assert.Throws<InvalidOperationException>(
                () =>
                    LuaValue.FromString("not a number").AsNumber()
            );

            await Assert.That(value.Kind).IsEqualTo(LuaKind.Float).ConfigureAwait(false);
            await Assert.That(value.AsNumber()).IsEqualTo(1.5d).ConfigureAwait(false);
            await Assert
                .That(() => value.AsInteger())
                .Throws<InvalidOperationException>()
                .ConfigureAwait(false);
            await Assert
                .That(exception.Message)
                .Contains("integer-representable number")
                .ConfigureAwait(false);
            await Assert
                .That(numberException.Message)
                .Contains("requires Number")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task AsIntegerConvertsIntegralFloats()
        {
            // Lua 5.1/5.2 numbers are always floats, so exact integral values convert
            using LuaEngine lua = LuaEngine.Create(
                new LuaEngineOptions
                {
                    Version = LuaVersionData.ToFacadeVersion(LuaCompatibilityVersion.Lua51),
                }
            );
            LuaValue value = lua.Run("return 42");
            LuaValue negativeZero = lua.Run("return -0.0");

            await Assert.That(value.Kind).IsEqualTo(LuaKind.Float).ConfigureAwait(false);
            await Assert.That(value.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
            // Negative zero converts to zero like math.tointeger
            await Assert.That(negativeZero.AsInteger()).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task TryReadReturnsFalseForConversionFailures()
        {
            bool converted = LuaValue.FromString("not an integer").TryRead(out int value);

            await Assert.That(converted).IsFalse().ConfigureAwait(false);
            await Assert.That(value).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task DisposedEngineRejectsResourceValueReads()
        {
            LuaEngine lua = LuaEngine.Create();
            LuaValue scalar = lua.Run("return 42");
            LuaValue table = lua.Run("return { value = 42 }");

            lua.Dispose();

            await Assert.That(scalar.Read<int>()).IsEqualTo(42).ConfigureAwait(false);
            await Assert
                .That(() => table.Read<object>())
                .Throws<ObjectDisposedException>()
                .ConfigureAwait(false);
            await Assert
                .That(() => table.TryRead<object>(out _))
                .Throws<ObjectDisposedException>()
                .ConfigureAwait(false);
        }

        [Test]
        public async Task DisposedEngineRejectsFacadeHandles()
        {
            LuaEngine lua = LuaEngine.Create();
            LuaTable table = lua.CreateTable();
            LuaFunction function = lua.Run("return function() return 1 end").AsFunction();

            lua.Dispose();

            await Assert
                .That(() => function.Call())
                .Throws<ObjectDisposedException>()
                .ConfigureAwait(false);
            await Assert
                .That(() => table.ToValue())
                .Throws<ObjectDisposedException>()
                .ConfigureAwait(false);
        }

        [Test]
        public async Task ForeignEngineResourcesAreRejected()
        {
            using LuaEngine first = LuaEngine.Create();
            using LuaEngine second = LuaEngine.Create();
            LuaFunction function = first
                .Run("return function(value) return value end")
                .AsFunction();
            LuaFunction secondFunction = second
                .Run("return function(value) return value end")
                .AsFunction();
            LuaValue table = first.Run("return { value = 42 }");

            await Assert
                .That(() => second.Call(function))
                .Throws<InvalidOperationException>()
                .ConfigureAwait(false);
            await Assert
                .That(() => second.Call(secondFunction, table))
                .Throws<InvalidOperationException>()
                .ConfigureAwait(false);
            await Assert
                .That(() => secondFunction.Call(table))
                .Throws<InvalidOperationException>()
                .ConfigureAwait(false);
        }

        [Test]
        public async Task CreateTableReservesRequestedCapacity()
        {
            using LuaEngine lua = LuaEngine.Create();
            string[] keys = new string[16];
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i] = "key" + i.ToString(CultureInfo.InvariantCulture);
            }

            // Warm up the fill paths so the measurement sees only table storage growth.
            FillTable(lua.CreateTable(64, keys.Length), 64, keys);
            LuaTable table = lua.CreateTable(64, keys.Length);

            long before = GC.GetAllocatedBytesForCurrentThread();
            FillTable(table, 64, keys);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            await Assert
                .That(allocated)
                .IsEqualTo(0)
                .Because("filling a table within its requested capacity must not resize it")
                .ConfigureAwait(false);
            await Assert.That(table.Length).IsEqualTo(64).ConfigureAwait(false);
            await Assert.That(table.Get("key15").AsInteger()).IsEqualTo(15).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task CreateObjectExposesHandWrittenValueTypeAcrossAllVersions(
            LuaCompatibilityVersion version
        )
        {
            using LuaEngine lua = CreateEngine(version);
            lua.Globals.Set("bound", lua.CreateObject(new ScoreObject(42)));

            LuaValue score = RunCallbackFixture(lua);

            await Assert.That(score.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
        }

        [Test]
        public async Task CreateObjectRejectsNullDisposedAndForeignValues()
        {
            using LuaEngine first = LuaEngine.Create();
            using LuaEngine second = LuaEngine.Create();
            LuaEngine disposed = LuaEngine.Create();
            disposed.Dispose();

            await Assert
                .That(() => first.CreateObject<ILuaObject>(null))
                .Throws<ArgumentNullException>()
                .ConfigureAwait(false);
            await Assert
                .That(() => second.CreateObject(new ForeignObject(first)))
                .Throws<InvalidOperationException>()
                .ConfigureAwait(false);
            await Assert
                .That(() => disposed.CreateObject(new ScoreObject(1)))
                .Throws<ObjectDisposedException>()
                .ConfigureAwait(false);
        }

        [Test]
        public async Task SourceGeneratorAttributesExposeStableMetadata()
        {
            SourceGeneratorAttributeProbe probe = new SourceGeneratorAttributeProbe { Value = 42 };
            Type objectType = typeof(SourceGeneratorAttributeProbe);
            LuaObjectAttribute objectAttribute =
                objectType.GetCustomAttribute<LuaObjectAttribute>();
            PropertyInfo valueProperty = objectType.GetProperty(
                nameof(SourceGeneratorAttributeProbe.Value)
            );
            MethodInfo renamedMethod = objectType.GetMethod(
                nameof(SourceGeneratorAttributeProbe.Renamed)
            );
            MethodInfo addMethod = objectType.GetMethod(nameof(SourceGeneratorAttributeProbe.Add));
            MethodInfo indexedMethod = objectType.GetMethod(
                nameof(SourceGeneratorAttributeProbe.Indexed)
            );
            MethodInfo ignoredMethod = objectType.GetMethod(
                nameof(SourceGeneratorAttributeProbe.Ignored)
            );

            await Assert.That(objectAttribute).IsNotNull().ConfigureAwait(false);
            await Assert.That(valueProperty).IsNotNull().ConfigureAwait(false);
            await Assert.That(renamedMethod).IsNotNull().ConfigureAwait(false);
            await Assert.That(addMethod).IsNotNull().ConfigureAwait(false);
            await Assert.That(indexedMethod).IsNotNull().ConfigureAwait(false);
            await Assert.That(ignoredMethod).IsNotNull().ConfigureAwait(false);

            LuaMemberAttribute memberAttribute =
                valueProperty.GetCustomAttribute<LuaMemberAttribute>();
            LuaMemberAttribute renamedAttribute =
                renamedMethod.GetCustomAttribute<LuaMemberAttribute>();
            LuaMetamethodAttribute addAttribute =
                addMethod.GetCustomAttribute<LuaMetamethodAttribute>();
            string[] indexedMetamethodNames = indexedMethod
                .GetCustomAttributes<LuaMetamethodAttribute>()
                .Select(static attribute => attribute.Name)
                .OrderBy(static name => name, StringComparer.Ordinal)
                .ToArray();

            await Assert.That(memberAttribute).IsNotNull().ConfigureAwait(false);
            await Assert.That(renamedAttribute).IsNotNull().ConfigureAwait(false);
            await Assert.That(addAttribute).IsNotNull().ConfigureAwait(false);
            await Assert.That(memberAttribute.Name).IsNull().ConfigureAwait(false);
            await Assert.That(objectAttribute.Name).IsEqualTo("GameApi").ConfigureAwait(false);
            await Assert.That(renamedAttribute.Name).IsEqualTo("renamed").ConfigureAwait(false);
            await Assert
                .That(addAttribute.Kind)
                .IsEqualTo(LuaMetamethodKind.Add)
                .ConfigureAwait(false);
            await Assert.That(addAttribute.Name).IsEqualTo("__add").ConfigureAwait(false);
            await Assert.That(indexedMetamethodNames.Length).IsEqualTo(2).ConfigureAwait(false);
            await Assert
                .That(indexedMetamethodNames[0])
                .IsEqualTo("__custom")
                .ConfigureAwait(false);
            await Assert.That(indexedMetamethodNames[1]).IsEqualTo("__index").ConfigureAwait(false);
            await Assert
                .That(ignoredMethod.IsDefined(typeof(LuaIgnoreAttribute), false))
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(probe.Renamed()).IsEqualTo(42).ConfigureAwait(false);
        }

        [Test]
        public async Task SourceGeneratorAttributesRejectEmptyNames()
        {
            ArgumentException objectException = Assert.Throws<ArgumentException>(() =>
                GC.KeepAlive(new LuaObjectAttribute(" "))
            );
            ArgumentException memberException = Assert.Throws<ArgumentException>(() =>
                GC.KeepAlive(new LuaMemberAttribute(string.Empty))
            );
            ArgumentException metamethodException = Assert.Throws<ArgumentException>(() =>
                GC.KeepAlive(new LuaMetamethodAttribute(LuaMetamethodKind.Custom))
            );

            await Assert.That(objectException.ParamName).IsEqualTo("name").ConfigureAwait(false);
            await Assert.That(memberException.ParamName).IsEqualTo("name").ConfigureAwait(false);
            await Assert
                .That(metamethodException.ParamName)
                .IsEqualTo("kind")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task LuaMetamethodKindValuesMatchPublicContract()
        {
            (LuaMetamethodKind Kind, int Value)[] expected =
            {
                (LuaMetamethodKind.Custom, 0),
                (LuaMetamethodKind.Add, 1),
                (LuaMetamethodKind.Subtract, 2),
                (LuaMetamethodKind.Multiply, 3),
                (LuaMetamethodKind.Modulo, 4),
                (LuaMetamethodKind.Power, 5),
                (LuaMetamethodKind.Divide, 6),
                (LuaMetamethodKind.FloorDivide, 7),
                (LuaMetamethodKind.BitwiseAnd, 8),
                (LuaMetamethodKind.BitwiseOr, 9),
                (LuaMetamethodKind.BitwiseXor, 10),
                (LuaMetamethodKind.BitwiseNot, 11),
                (LuaMetamethodKind.ShiftLeft, 12),
                (LuaMetamethodKind.ShiftRight, 13),
                (LuaMetamethodKind.UnaryMinus, 14),
                (LuaMetamethodKind.Concat, 15),
                (LuaMetamethodKind.Length, 16),
                (LuaMetamethodKind.Equal, 17),
                (LuaMetamethodKind.LessThan, 18),
                (LuaMetamethodKind.LessThanOrEqual, 19),
                (LuaMetamethodKind.Index, 20),
                (LuaMetamethodKind.NewIndex, 21),
                (LuaMetamethodKind.Call, 22),
                (LuaMetamethodKind.Close, 23),
                (LuaMetamethodKind.GarbageCollect, 24),
                (LuaMetamethodKind.Mode, 25),
                (LuaMetamethodKind.Name, 26),
                (LuaMetamethodKind.Pairs, 27),
                (LuaMetamethodKind.ToString, 28),
            };

            foreach ((LuaMetamethodKind kind, int value) in expected)
            {
                await Assert.That((int)kind).IsEqualTo(value).ConfigureAwait(false);
            }
        }

        [Test]
        public async Task SourceGeneratorAttributeTargetsMatchPublicContract()
        {
            AttributeUsageAttribute objectUsage =
                typeof(LuaObjectAttribute).GetCustomAttribute<AttributeUsageAttribute>();
            AttributeUsageAttribute memberUsage =
                typeof(LuaMemberAttribute).GetCustomAttribute<AttributeUsageAttribute>();
            AttributeUsageAttribute metamethodUsage =
                typeof(LuaMetamethodAttribute).GetCustomAttribute<AttributeUsageAttribute>();
            AttributeUsageAttribute ignoreUsage =
                typeof(LuaIgnoreAttribute).GetCustomAttribute<AttributeUsageAttribute>();

            await Assert.That(objectUsage).IsNotNull().ConfigureAwait(false);
            await Assert.That(memberUsage).IsNotNull().ConfigureAwait(false);
            await Assert.That(metamethodUsage).IsNotNull().ConfigureAwait(false);
            await Assert.That(ignoreUsage).IsNotNull().ConfigureAwait(false);

            await Assert
                .That(objectUsage.ValidOn)
                .IsEqualTo(AttributeTargets.Class | AttributeTargets.Struct)
                .ConfigureAwait(false);
            await Assert.That(objectUsage.Inherited).IsFalse().ConfigureAwait(false);
            await Assert
                .That(memberUsage.ValidOn)
                .IsEqualTo(
                    AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Field
                )
                .ConfigureAwait(false);
            await Assert.That(memberUsage.Inherited).IsFalse().ConfigureAwait(false);
            await Assert
                .That(metamethodUsage.ValidOn)
                .IsEqualTo(AttributeTargets.Method)
                .ConfigureAwait(false);
            await Assert.That(metamethodUsage.AllowMultiple).IsTrue().ConfigureAwait(false);
            await Assert.That(metamethodUsage.Inherited).IsFalse().ConfigureAwait(false);
            await Assert
                .That(ignoreUsage.ValidOn)
                .IsEqualTo(
                    AttributeTargets.Class
                        | AttributeTargets.Struct
                        | AttributeTargets.Enum
                        | AttributeTargets.Constructor
                        | AttributeTargets.Method
                        | AttributeTargets.Property
                        | AttributeTargets.Field
                )
                .ConfigureAwait(false);
            await Assert.That(ignoreUsage.Inherited).IsFalse().ConfigureAwait(false);
        }

        [Test]
        public async Task PublicFacadeExportsExpectedCoreSurface()
        {
            string path = Path.Combine(AppContext.BaseDirectory, "NovaSharpFacade.PublicAPI.txt");
            string expected = NormalizeLineEndings(
                await File.ReadAllTextAsync(path).ConfigureAwait(false)
            );
            string actual = string.Join("\n", EnumerateFacadeApi()) + "\n";
            Type[] facadeTypes = EnumerateFacadeTypes();

            await Assert.That(actual).IsEqualTo(expected).ConfigureAwait(false);
            await Assert.That(facadeTypes.Length).IsLessThanOrEqualTo(40).ConfigureAwait(false);
        }

        [Test]
        public async Task PublicApiFormatterDistinguishesRefAndOutParameters()
        {
            MethodInfo method = typeof(RefOutProbe).GetMethod(nameof(RefOutProbe.Use));
            MethodInfo refReturnMethod = typeof(RefOutProbe).GetMethod(nameof(RefOutProbe.Return));
            ParameterInfo[] parameters = method.GetParameters();

            await Assert
                .That(FormatParameter(parameters[0]))
                .IsEqualTo("ref System.Int32 input")
                .ConfigureAwait(false);
            await Assert
                .That(FormatParameter(parameters[1]))
                .IsEqualTo("out System.Int32 output")
                .ConfigureAwait(false);
            await Assert
                .That(FormatTypeName(refReturnMethod.ReturnType))
                .IsEqualTo("ref System.Int32")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task SandboxRestrictionCollectionsAreSnapshots()
        {
            LuaSandboxOptions options = new LuaSandboxOptions()
                .RestrictModule("io")
                .RestrictFunction("load");
            IReadOnlyCollection<string> modules = options.RestrictedModules;
            IReadOnlyCollection<string> functions = options.RestrictedFunctions;

            await Assert.That(modules is HashSet<string>).IsFalse().ConfigureAwait(false);
            await Assert.That(functions is HashSet<string>).IsFalse().ConfigureAwait(false);

            ((string[])modules)[0] = "os";
            ((string[])functions)[0] = "loadfile";

            await Assert.That(options.IsModuleRestricted("io")).IsTrue().ConfigureAwait(false);
            await Assert.That(options.IsModuleRestricted("os")).IsFalse().ConfigureAwait(false);
            await Assert.That(options.IsFunctionRestricted("load")).IsTrue().ConfigureAwait(false);
            await Assert
                .That(options.IsFunctionRestricted("loadfile"))
                .IsFalse()
                .ConfigureAwait(false);
        }

        [Test]
        public async Task MemoryStatisticsReportsApproximateRetainedState()
        {
            LuaEngineOptions options = new LuaEngineOptions
            {
                EnableScriptCaching = true,
                ScriptCacheMaxEntries = 4,
            };
            using LuaEngine lua = LuaEngine.Create(options);

            lua.Run("return 42", "memory_stats.lua");
            LuaMemoryStatistics before = lua.GetMemoryStatistics();
            lua.TrimMemory(LuaMemoryTrimLevel.Critical);
            LuaMemoryStatistics after = lua.GetMemoryStatistics();

            await Assert.That(before.EstimatedRetainedBytes).IsGreaterThan(0).ConfigureAwait(false);
            await Assert
                .That(before.PeakRetainedBytes)
                .IsGreaterThanOrEqualTo(before.EstimatedRetainedBytes)
                .ConfigureAwait(false);
            await Assert
                .That(after.TrimCount)
                .IsGreaterThanOrEqualTo(before.TrimCount)
                .ConfigureAwait(false);
            await Assert.That(after.EstimatedRetainedBytes).IsGreaterThan(0).ConfigureAwait(false);
            await Assert
                .That(after.PeakRetainedBytes)
                .IsGreaterThanOrEqualTo(after.EstimatedRetainedBytes)
                .ConfigureAwait(false);
        }

        [Test]
        public async Task MemoryPressureTrimClearsCompilationCacheEntriesOnly()
        {
            LuaEngineOptions options = new LuaEngineOptions
            {
                EnableScriptCaching = true,
                ScriptCacheMaxEntries = 4,
            };
            using LuaEngine lua = LuaEngine.Create(options);

            lua.Run("return 42", "memory_cache_entry.lua");
            LuaMemoryStatistics before = lua.GetMemoryStatistics();

            lua.TrimMemory(LuaMemoryTrimLevel.MemoryPressure);

            LuaMemoryStatistics after = lua.GetMemoryStatistics();
            await Assert.That(before.CompilationCacheEntryCount).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(after.CompilationCacheEntryCount).IsEqualTo(0).ConfigureAwait(false);
            await Assert.That(after.EstimatedRetainedBytes).IsGreaterThan(0).ConfigureAwait(false);
        }

        [Test]
        public async Task MemoryStatisticsRemainWellFormedAcrossCoroutineLifecycle()
        {
            using LuaEngine lua = LuaEngine.Create();
            LuaFunction function = lua.Run("return function() coroutine.yield(1); return 2 end")
                .AsFunction();

            LuaMemoryStatistics before = lua.GetMemoryStatistics();
            LuaCoroutine coroutine = lua.CreateCoroutine(function);
            LuaMemoryStatistics afterCreate = lua.GetMemoryStatistics();

            coroutine.Resume();
            LuaMemoryStatistics afterYield = lua.GetMemoryStatistics();

            await Assert
                .That(afterCreate.PeakRetainedBytes)
                .IsGreaterThanOrEqualTo(before.PeakRetainedBytes)
                .ConfigureAwait(false);
            await Assert
                .That(afterYield.PeakRetainedBytes)
                .IsGreaterThanOrEqualTo(afterCreate.PeakRetainedBytes)
                .ConfigureAwait(false);
            await Assert
                .That(afterCreate.PeakRetainedBytes)
                .IsGreaterThanOrEqualTo(afterCreate.EstimatedRetainedBytes)
                .ConfigureAwait(false);
            await Assert
                .That(afterYield.PeakRetainedBytes)
                .IsGreaterThanOrEqualTo(afterYield.EstimatedRetainedBytes)
                .ConfigureAwait(false);
            GC.KeepAlive(coroutine);
        }

        private static string[] EnumerateFacadeApi()
        {
            return EnumerateFacadeTypes()
                .SelectMany(GetApiLines)
                .OrderBy(static line => line, StringComparer.Ordinal)
                .ToArray();
        }

        private static Type[] EnumerateFacadeTypes()
        {
            return typeof(LuaEngine)
                .Assembly.GetExportedTypes()
                .Where(static type => type.Namespace == "NovaSharp")
                .OrderBy(static type => type.FullName, StringComparer.Ordinal)
                .ToArray();
        }

        private static string[] GetApiLines(Type type)
        {
            return type.IsEnum ? GetEnumApiLines(type) : GetTypeApiLines(type);
        }

        private static string[] GetEnumApiLines(Type type)
        {
            string[] names = Enum.GetNames(type);
            string[] lines = new string[names.Length + 1];
            lines[0] = type.FullName;
            for (int i = 0; i < names.Length; i++)
            {
                lines[i + 1] = string.Concat(type.FullName, ".", names[i]);
            }

            return lines;
        }

        private static string[] GetTypeApiLines(Type type)
        {
            ConstructorInfo[] constructors = type.GetConstructors(
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly
            );
            MethodInfo[] methods = type.GetMethods(
                BindingFlags.Public
                    | BindingFlags.Instance
                    | BindingFlags.Static
                    | BindingFlags.DeclaredOnly
            );
            PropertyInfo[] properties = type.GetProperties(
                BindingFlags.Public
                    | BindingFlags.Instance
                    | BindingFlags.Static
                    | BindingFlags.DeclaredOnly
            );
            string[] lines = new string[
                1 + constructors.Length + methods.Length + properties.Length
            ];
            lines[0] = type.FullName;
            int index = 1;
            foreach (ConstructorInfo constructor in constructors)
            {
                lines[index] = FormatConstructor(type, constructor);
                index++;
            }

            foreach (MethodInfo method in methods)
            {
                if (
                    method.IsSpecialName && !method.Name.StartsWith("op_", StringComparison.Ordinal)
                )
                {
                    continue;
                }

                lines[index] = FormatMethod(type, method);
                index++;
            }

            foreach (PropertyInfo property in properties)
            {
                lines[index] = FormatProperty(type, property);
                index++;
            }

            Array.Resize(ref lines, index);
            return lines;
        }

        private static string FormatConstructor(Type type, ConstructorInfo constructor)
        {
            ParameterInfo[] parameters = constructor.GetParameters();
            string parameterList = string.Join(", ", parameters.Select(FormatParameter));
            return string.Concat(type.FullName, "..ctor(", parameterList, ")");
        }

        private static string FormatMethod(Type type, MethodInfo method)
        {
            ParameterInfo[] parameters = method.GetParameters();
            string parameterList = string.Join(", ", parameters.Select(FormatParameter));
            return string.Concat(
                type.FullName,
                ".",
                method.Name,
                method.IsGenericMethodDefinition ? "<T>" : string.Empty,
                "(",
                parameterList,
                ") -> ",
                FormatTypeName(method.ReturnType)
            );
        }

        private static string FormatProperty(Type type, PropertyInfo property)
        {
            ParameterInfo[] indexParameters = property.GetIndexParameters();
            if (indexParameters.Length == 0)
            {
                return string.Concat(
                    type.FullName,
                    ".",
                    property.Name,
                    " -> ",
                    FormatTypeName(property.PropertyType)
                );
            }

            return string.Concat(
                type.FullName,
                ".",
                property.Name,
                "[",
                string.Join(", ", indexParameters.Select(FormatParameterWithoutName)),
                "] -> ",
                FormatTypeName(property.PropertyType)
            );
        }

        private static string FormatParameter(ParameterInfo parameter)
        {
            string line = string.Concat(FormatParameterTypeName(parameter), " ", parameter.Name);
            if (parameter.HasDefaultValue)
            {
                line = string.Concat(line, " = ", FormatDefaultValue(parameter));
            }

            return line;
        }

        private static string FormatParameterWithoutName(ParameterInfo parameter)
        {
            return FormatParameterTypeName(parameter);
        }

        private static string FormatParameterTypeName(ParameterInfo parameter)
        {
            if (!parameter.ParameterType.IsByRef)
            {
                return FormatTypeName(parameter.ParameterType);
            }

            string prefix = parameter.IsOut ? "out " : "ref ";
            return string.Concat(prefix, FormatTypeName(parameter.ParameterType.GetElementType()));
        }

        private static string FormatTypeName(Type type)
        {
            if (type.IsByRef)
            {
                return string.Concat("ref ", FormatTypeName(type.GetElementType()));
            }

            if (!type.IsGenericType)
            {
                return type.FullName ?? type.Name;
            }

            Type genericDefinition = type.GetGenericTypeDefinition();
            string fullName = genericDefinition.FullName;
            string name = fullName.Substring(0, fullName.IndexOf('`', StringComparison.Ordinal));
            return string.Concat(
                name,
                "<",
                string.Join(", ", type.GetGenericArguments().Select(FormatTypeName)),
                ">"
            );
        }

        private static string FormatDefaultValue(ParameterInfo parameter)
        {
            if (parameter.ParameterType == typeof(CancellationToken))
            {
                return "default";
            }

            if (parameter.DefaultValue == null)
            {
                return "null";
            }

            return Convert.ToString(
                parameter.DefaultValue,
                System.Globalization.CultureInfo.InvariantCulture
            );
        }

        private static string NormalizeLineEndings(string value)
        {
            return value
                .Replace("\r\n", "\n", StringComparison.Ordinal)
                .Replace("\r", "\n", StringComparison.Ordinal);
        }

        private static LuaEngine CreateEngine(LuaCompatibilityVersion version)
        {
            return LuaEngine.Create(
                new LuaEngineOptions { Version = LuaVersionData.ToFacadeVersion(version) }
            );
        }

        private static void RegisterRelay(LuaEngine lua)
        {
            lua.Globals["relay"] = lua.CreateCallback(
                (context, args) => context.Engine.Call(args[0].AsFunction()),
                "relay"
            );
        }

        private static LuaValue RunCallbackFixture(
            LuaEngine lua,
            [CallerMemberName] string testMethodName = null
        )
        {
            LuaFixtureHelper fixture = new LuaFixtureHelper(
                nameof(NovaSharpFacadeSmokeTUnitTests),
                testMethodName
            );
            return lua.Run(fixture.LoadFixtureContent(), testMethodName);
        }

        private sealed class FailingWriteStream : MemoryStream
        {
            private readonly bool _denyAccess;

            internal FailingWriteStream(bool denyAccess = false)
            {
                _denyAccess = denyAccess;
            }

            internal int WriteAttempts { get; private set; }

            public override void Write(byte[] buffer, int offset, int count)
            {
                Fail();
            }

            public override void Write(ReadOnlySpan<byte> buffer)
            {
                Fail();
            }

            private void Fail()
            {
                WriteAttempts++;
                if (_denyAccess)
                {
                    throw new UnauthorizedAccessException("host stdout denied");
                }

                throw new IOException("host stdout failed");
            }
        }

        private static string ReadNormalizedText(MemoryStream stream)
        {
            return Encoding
                .UTF8.GetString(stream.ToArray())
                .Replace("\r\n", "\n", StringComparison.Ordinal);
        }

        private static int CountOccurrences(string text, string value)
        {
            int count = 0;
            int index = text.IndexOf(value, StringComparison.Ordinal);
            while (index >= 0)
            {
                count++;
                index = text.IndexOf(value, index + value.Length, StringComparison.Ordinal);
            }

            return count;
        }

        private static void FillTable(LuaTable table, int sequenceCount, string[] keys)
        {
            for (int i = 1; i <= sequenceCount; i++)
            {
                table.Set(i, LuaValue.FromInteger(i));
            }

            for (int i = 0; i < keys.Length; i++)
            {
                table.Set(keys[i], LuaValue.FromInteger(i));
            }
        }

        private readonly struct ScoreObject : ILuaObject
        {
            private readonly int _score;

            public ScoreObject(int score)
            {
                _score = score;
            }

            public LuaValue CreateLuaValue(LuaEngine engine)
            {
                LuaTable table = engine.CreateTable(0, 1);
                table.Set("score", LuaValue.FromInteger(_score));
                return table.ToValue();
            }
        }

        private sealed class ForeignObject : ILuaObject
        {
            private readonly LuaEngine _owner;

            public ForeignObject(LuaEngine owner)
            {
                _owner = owner;
            }

            public LuaValue CreateLuaValue(LuaEngine engine)
            {
                return _owner.CreateTable().ToValue();
            }
        }

        private static class RefOutProbe
        {
            public static void Use(ref int input, out int output)
            {
                output = input;
            }

            public static ref int Return(ref int input)
            {
                return ref input;
            }
        }

        [LuaObject("GameApi")]
        private sealed class SourceGeneratorAttributeProbe
        {
            [LuaMember]
            public int Value { get; set; }

            [LuaMember("renamed")]
            public int Renamed()
            {
                return Value;
            }

            [LuaMetamethod(LuaMetamethodKind.Add)]
            public int Add(SourceGeneratorAttributeProbe other)
            {
                if (other == null)
                {
                    return Value;
                }

                return Value + other.Value;
            }

            [LuaMetamethod(LuaMetamethodKind.Index)]
            [LuaMetamethod("__custom")]
            public int Indexed(string key)
            {
                if (key == null)
                {
                    return Value;
                }

                return Value + key.Length;
            }

            [LuaIgnore]
            public void Ignored()
            {
                Value++;
            }
        }
    }
}
