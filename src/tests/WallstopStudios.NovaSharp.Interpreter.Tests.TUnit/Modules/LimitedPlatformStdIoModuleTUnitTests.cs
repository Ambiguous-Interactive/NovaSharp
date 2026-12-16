namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Modules
{
    using System.IO;
    using System.Text;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using global::TUnit.Core;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.Platforms;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.LuaFixtures;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.Scopes;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    [ScriptGlobalOptionsIsolation]
    internal sealed class LimitedPlatformStdIoModuleTUnitTests
    {
        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformWithHostStreamsExposesStdIo(
            LuaCompatibilityVersion version
        )
        {
            using MemoryStream input = new(
                Encoding.UTF8.GetBytes("first line\nsecond line\n"),
                writable: false
            );
            using MemoryStream output = new();
            using MemoryStream error = new();
            LuaValue result;

            using (
                ScriptPlatformScope platform = ScriptPlatformScope.Override(
                    new LimitedPlatformAccessor()
                )
            )
            using (
                LuaEngine lua = LuaEngine.Create(
                    new LuaEngineOptions
                    {
                        Version = LuaVersionData.ToFacadeVersion(version),
                        StandardInput = input,
                        StandardOutput = output,
                        StandardError = error,
                    }
                )
            )
            {
                result = await RunFixture(lua, nameof(LimitedPlatformWithHostStreamsExposesStdIo))
                    .ConfigureAwait(false);
            }

            await Assert.That(result.Boolean).IsTrue().ConfigureAwait(false);
            await Assert
                .That(ReadNormalizedText(output))
                .IsEqualTo("out:first line\n")
                .ConfigureAwait(false);
            await Assert
                .That(ReadNormalizedText(error))
                .IsEqualTo("err:second line\n")
                .ConfigureAwait(false);
            await Assert.That(input.CanRead).IsTrue().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformWithoutHostStreamsKeepsIoAbsent(
            LuaCompatibilityVersion version
        )
        {
            using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                new LimitedPlatformAccessor()
            );
            using LuaEngine lua = LuaEngine.Create(
                new LuaEngineOptions { Version = LuaVersionData.ToFacadeVersion(version) }
            );

            LuaValue result = await lua.RunAsync("return type(io)").ConfigureAwait(false);

            await Assert.That(result.AsString()).IsEqualTo("nil").ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformHonorsExplicitIoModuleSelection(
            LuaCompatibilityVersion version
        )
        {
            using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                new LimitedPlatformAccessor()
            );

            using MemoryStream output = new();
            using (
                LuaEngine withoutIo = LuaEngine.Create(
                    new LuaEngineOptions
                    {
                        Version = LuaVersionData.ToFacadeVersion(version),
                        Modules = LuaCoreModules.GlobalConsts | LuaCoreModules.Basic,
                        StandardOutput = output,
                    }
                )
            )
            {
                LuaValue result = await withoutIo.RunAsync("return type(io)").ConfigureAwait(false);
                await Assert.That(result.AsString()).IsEqualTo("nil").ConfigureAwait(false);
            }

            using (
                LuaEngine withIo = LuaEngine.Create(
                    new LuaEngineOptions
                    {
                        Version = LuaVersionData.ToFacadeVersion(version),
                        Modules =
                            LuaCoreModules.GlobalConsts | LuaCoreModules.Basic | LuaCoreModules.Io,
                        StandardOutput = output,
                    }
                )
            )
            {
                LuaValue result = await withIo
                    .RunAsync(
                        "return type(io) .. '|' .. tostring(io.open) .. '|' .. io.type(io.stdout)"
                    )
                    .ConfigureAwait(false);
                await Assert
                    .That(result.AsString())
                    .IsEqualTo("table|nil|file")
                    .ConfigureAwait(false);
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformMissingHostStreamsUseEmptyStreams(
            LuaCompatibilityVersion version
        )
        {
            using MemoryStream output = new();
            using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                new LimitedPlatformAccessor()
            );

            using (
                LuaEngine lua = LuaEngine.Create(
                    new LuaEngineOptions
                    {
                        Version = LuaVersionData.ToFacadeVersion(version),
                        StandardOutput = output,
                    }
                )
            )
            {
                LuaValue result = await lua.RunAsync(
                        "local stdin = io.stdin\n"
                            + "local stderr = io.stderr\n"
                            + "io.stderr:write('ignored')\n"
                            + "local eof = io.read() == nil\n"
                            + "io.write('ok')\n"
                            + "return io.type(stdin) .. '|' .. io.type(stderr) .. '|' .. tostring(eof)"
                    )
                    .ConfigureAwait(false);
                await Assert
                    .That(result.AsString())
                    .IsEqualTo("file|file|true")
                    .ConfigureAwait(false);
            }

            await Assert.That(ReadNormalizedText(output)).IsEqualTo("ok").ConfigureAwait(false);
        }

        private static async Task<LuaValue> RunFixture(LuaEngine lua, string testMethodName)
        {
            LuaFixtureHelper fixture = new(
                nameof(LimitedPlatformStdIoModuleTUnitTests),
                testMethodName
            );
            return await lua.RunAsync(fixture.LoadFixtureContent(), testMethodName)
                .ConfigureAwait(false);
        }

        private static string ReadNormalizedText(MemoryStream stream)
        {
            return Encoding
                .UTF8.GetString(stream.ToArray())
                .Replace("\r\n", "\n", System.StringComparison.Ordinal);
        }
    }
}
