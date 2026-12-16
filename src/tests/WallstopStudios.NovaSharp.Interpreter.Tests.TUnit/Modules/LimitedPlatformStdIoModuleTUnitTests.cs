namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Modules
{
    using System;
    using System.IO;
    using System.Reflection;
    using System.Text;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using global::TUnit.Core;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib.IO;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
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
                .IsEqualTo("out:first line\nlog:\tfirst line\n")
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
        public async Task LimitedPlatformEnablesStdIoForAnySingleHostStream(
            LuaCompatibilityVersion version
        )
        {
            using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                new LimitedPlatformAccessor()
            );

            for (int streamKind = 0; streamKind < 3; streamKind++)
            {
                using MemoryStream input = new(
                    streamKind == 0 ? Encoding.UTF8.GetBytes("return 40 + 2") : [],
                    writable: false
                );
                using MemoryStream output = new();
                using MemoryStream error = new();
                using LuaEngine lua = LuaEngine.Create(
                    new LuaEngineOptions
                    {
                        Version = LuaVersionData.ToFacadeVersion(version),
                        StandardInput = streamKind == 0 ? input : null,
                        StandardOutput = streamKind == 1 ? output : null,
                        StandardError = streamKind == 2 ? error : null,
                    }
                );

                LuaValue result = await lua.RunAsync(
                        "return type(io) .. '|' .. io.type(io.stdin) .. '|' .. io.type(io.stdout) .. '|' .. io.type(io.stderr)"
                    )
                    .ConfigureAwait(false);
                await Assert
                    .That(result.AsString())
                    .IsEqualTo("table|file|file|file")
                    .ConfigureAwait(false);
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformStandardInputEnablesLoadfile(
            LuaCompatibilityVersion version
        )
        {
            using MemoryStream input = new(Encoding.UTF8.GetBytes("return 40 + 2"));
            using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                new LimitedPlatformAccessor()
            );
            using LuaEngine lua = LuaEngine.Create(
                new LuaEngineOptions
                {
                    Version = LuaVersionData.ToFacadeVersion(version),
                    StandardInput = input,
                }
            );

            LuaValue result = await lua.RunAsync("local chunk = assert(loadfile()); return chunk()")
                .ConfigureAwait(false);

            await Assert.That(result.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformStandardInputEnablesDofile(LuaCompatibilityVersion version)
        {
            using MemoryStream input = new(Encoding.UTF8.GetBytes("return 42"));
            using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                new LimitedPlatformAccessor()
            );
            using LuaEngine lua = LuaEngine.Create(
                new LuaEngineOptions
                {
                    Version = LuaVersionData.ToFacadeVersion(version),
                    StandardInput = input,
                }
            );

            LuaValue result = await lua.RunAsync("return dofile()").ConfigureAwait(false);

            await Assert.That(result.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformIoReadSharesBufferedInputWithLoadfileAndDofile(
            LuaCompatibilityVersion version
        )
        {
            for (int useDofile = 0; useDofile < 2; useDofile++)
            {
                using NonSeekableStream input = new(
                    new MemoryStream(
                        Encoding.UTF8.GetBytes("first line\nreturn 42\n"),
                        writable: false
                    )
                );
                using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                    new LimitedPlatformAccessor()
                );
                using LuaEngine lua = LuaEngine.Create(
                    new LuaEngineOptions
                    {
                        Version = LuaVersionData.ToFacadeVersion(version),
                        StandardInput = input,
                    }
                );

                LuaValue result = await lua.RunAsync(
                        useDofile == 0
                            ? "local first = assert(io.read('*l')); assert(first == 'first line'); local chunk = assert(loadfile()); local value = chunk(); assert(value == 42); assert(io.read() == nil); local second = assert(loadfile()); assert(second() == nil); return value"
                            : "local first = assert(io.read('*l')); assert(first == 'first line'); local value = dofile(); assert(value == 42); assert(io.read() == nil); local second = assert(loadfile()); assert(second() == nil); return value"
                    )
                    .ConfigureAwait(false);

                await Assert.That(result.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
                await Assert.That(input.CanRead).IsTrue().ConfigureAwait(false);
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformNonSeekableUtf16BomStdinLoadsThroughLoadfile(
            LuaCompatibilityVersion version
        )
        {
            Encoding[] encodings = { Encoding.Unicode, Encoding.BigEndianUnicode, Encoding.UTF32 };
            for (int encodingIndex = 0; encodingIndex < encodings.Length; encodingIndex++)
            {
                Encoding encoding = encodings[encodingIndex];
                byte[] preamble = encoding.GetPreamble();
                byte[] body = encoding.GetBytes("first line\nreturn 42\n");
                byte[] inputBytes = new byte[preamble.Length + body.Length];
                Buffer.BlockCopy(preamble, 0, inputBytes, 0, preamble.Length);
                Buffer.BlockCopy(body, 0, inputBytes, preamble.Length, body.Length);
                using NonSeekableStream input = new(new MemoryStream(inputBytes, writable: false));
                using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                    new LimitedPlatformAccessor()
                );
                using LuaEngine lua = LuaEngine.Create(
                    new LuaEngineOptions
                    {
                        Version = LuaVersionData.ToFacadeVersion(version),
                        StandardInput = input,
                    }
                );

                LuaValue result = await lua.RunAsync(
                        "local first = assert(io.read('*l')); assert(first == 'first line'); local chunk = assert(loadfile()); return chunk()"
                    )
                    .ConfigureAwait(false);

                await Assert.That(result.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
                await Assert.That(input.CanRead).IsTrue().ConfigureAwait(false);
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformSurrogateSplitKeepsFollowingLoadfileAligned(
            LuaCompatibilityVersion version
        )
        {
            string[] inputs = { "😀return 42\n", "first😀\nreturn 42\n" };
            string[] scripts =
            {
                "local c = assert(io.read(1)); assert(#c == 1); local chunk = assert(loadfile()); return chunk()",
                "local line = assert(io.read('*l')); assert(#line == 7); local chunk = assert(loadfile()); return chunk()",
            };
            for (int i = 0; i < inputs.Length; i++)
            {
                for (int nonSeekable = 0; nonSeekable < 2; nonSeekable++)
                {
                    byte[] inputBytes = Encoding.UTF8.GetBytes(inputs[i]);
                    using MemoryStream inner = new(inputBytes, writable: false);
                    using Stream input =
                        nonSeekable == 0 ? (Stream)inner : new NonSeekableStream(inner);
                    using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                        new LimitedPlatformAccessor()
                    );
                    using LuaEngine lua = LuaEngine.Create(
                        new LuaEngineOptions
                        {
                            Version = LuaVersionData.ToFacadeVersion(version),
                            StandardInput = input,
                        }
                    );

                    LuaValue result = await lua.RunAsync(scripts[i]).ConfigureAwait(false);

                    await Assert.That(result.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
                }
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformSeekClearsPendingLowSurrogate(
            LuaCompatibilityVersion version
        )
        {
            string[] scripts =
            {
                "local first = assert(io.read(1)); assert(#first == 1); assert(io.stdin:seek('set', 0) == 0); local again = assert(io.read(1)); local low = assert(io.read(1)); local rest = assert(io.read('*a')); return first == again and low ~= again and rest == 'abc'",
                "local first = assert(io.read(1)); local pos = assert(io.stdin:seek('cur', 0)); local same = assert(io.stdin:seek()); local rest = assert(io.read('*a')); return pos == 4 and same == 4 and #rest == 4 and rest:sub(2) == 'abc'",
                "local first = assert(io.read(1)); local n = io.read('*n'); local rest = assert(io.read('*a')); return n == nil and #rest == 4 and rest:sub(2) == 'abc'",
            };
            for (int i = 0; i < scripts.Length; i++)
            {
                using MemoryStream input = new(Encoding.UTF8.GetBytes("😀abc"), writable: false);
                using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                    new LimitedPlatformAccessor()
                );
                using LuaEngine lua = LuaEngine.Create(
                    new LuaEngineOptions
                    {
                        Version = LuaVersionData.ToFacadeVersion(version),
                        StandardInput = input,
                    }
                );

                LuaValue result = await lua.RunAsync(scripts[i]).ConfigureAwait(false);

                await Assert.That(result.Boolean).IsTrue().ConfigureAwait(false);
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformInvalidUtf8LineKeepsFollowingLoadfileInput(
            LuaCompatibilityVersion version
        )
        {
            byte[][] inputs = { new byte[] { 0xFF, (byte)'\n' }, new byte[] { 0xC2 } };
            string[] scripts =
            {
                "local line = assert(io.read('*l')); local chunk = assert(loadfile()); return chunk()",
                "local c = assert(io.read(1)); local chunk = assert(loadfile()); return chunk()",
            };
            byte[] script = Encoding.UTF8.GetBytes("return 42\n");
            for (int i = 0; i < inputs.Length; i++)
            {
                for (int nonSeekable = 0; nonSeekable < 2; nonSeekable++)
                {
                    byte[] inputBytes = new byte[inputs[i].Length + script.Length];
                    Buffer.BlockCopy(inputs[i], 0, inputBytes, 0, inputs[i].Length);
                    Buffer.BlockCopy(script, 0, inputBytes, inputs[i].Length, script.Length);
                    using MemoryStream inner = new(inputBytes, writable: false);
                    using Stream input =
                        nonSeekable == 0 ? (Stream)inner : new NonSeekableStream(inner);
                    using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                        new LimitedPlatformAccessor()
                    );
                    using LuaEngine lua = LuaEngine.Create(
                        new LuaEngineOptions
                        {
                            Version = LuaVersionData.ToFacadeVersion(version),
                            StandardInput = input,
                        }
                    );

                    LuaValue result = await lua.RunAsync(scripts[i]).ConfigureAwait(false);

                    await Assert.That(result.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
                }
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformConsecutiveInvalidBytesKeepPendingByte(
            LuaCompatibilityVersion version
        )
        {
            byte[][] prefixes =
            {
                new byte[] { 0xC2, 0xC2 },
                new byte[] { 0xE0, 0xC2 },
                new byte[] { 0xC2, 0xE0 },
                new byte[] { 0xF0, 0x90, 0xC2 },
                new byte[] { 0xE0, 0x80, 0x80, 0xC2 },
            };
            byte[] script = Encoding.UTF8.GetBytes("return 42\n");
            for (int prefixIndex = 0; prefixIndex < prefixes.Length; prefixIndex++)
            {
                byte[] prefix = prefixes[prefixIndex];
                byte[] bytes = new byte[prefix.Length + script.Length];
                Buffer.BlockCopy(prefix, 0, bytes, 0, prefix.Length);
                Buffer.BlockCopy(script, 0, bytes, prefix.Length, script.Length);
                string decoded = Encoding.UTF8.GetString(bytes);
                char first = decoded[0];
                int firstLength =
                    char.IsHighSurrogate(first)
                    && decoded.Length > 1
                    && char.IsLowSurrogate(decoded[1])
                        ? 2
                        : 1;
                string expectedRemainder = decoded.Substring(firstLength);
                for (int nonSeekable = 0; nonSeekable < 2; nonSeekable++)
                {
                    using MemoryStream inner = new(bytes, writable: false);
                    using Stream input =
                        nonSeekable == 0 ? (Stream)inner : new NonSeekableStream(inner);
                    using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                        new LimitedPlatformAccessor()
                    );
                    using LuaEngine lua = LuaEngine.Create(
                        new LuaEngineOptions
                        {
                            Version = LuaVersionData.ToFacadeVersion(version),
                            StandardInput = input,
                        }
                    );

                    LuaValue result = await lua.RunAsync(
                            "local c = assert(io.read(1)); return assert(io.read('*a'))"
                        )
                        .ConfigureAwait(false);

                    await Assert
                        .That(result.AsString())
                        .IsEqualTo(expectedRemainder)
                        .ConfigureAwait(false);
                }

                for (int nonSeekable = 0; nonSeekable < 2; nonSeekable++)
                {
                    using MemoryStream inner = new(bytes, writable: false);
                    using Stream input =
                        nonSeekable == 0 ? (Stream)inner : new NonSeekableStream(inner);
                    using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                        new LimitedPlatformAccessor()
                    );
                    using LuaEngine lua = LuaEngine.Create(
                        new LuaEngineOptions
                        {
                            Version = LuaVersionData.ToFacadeVersion(version),
                            StandardInput = input,
                        }
                    );

                    LuaValue result = await lua.RunAsync(
                            "local c = assert(io.read(1)); local chunk = loadfile(); return chunk and chunk() or -1"
                        )
                        .ConfigureAwait(false);

                    await Assert.That(result.AsInteger()).IsEqualTo(-1).ConfigureAwait(false);
                }
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformUtf16LoneSurrogateKeepsFollowingLoadfileAligned(
            LuaCompatibilityVersion version
        )
        {
            Encoding encoding = Encoding.Unicode;
            byte[] preamble = encoding.GetPreamble();
            byte[] invalid = { 0x00, 0xD8 };
            byte[] body = encoding.GetBytes("return 42\n");
            byte[] inputBytes = new byte[preamble.Length + invalid.Length + body.Length];
            Buffer.BlockCopy(preamble, 0, inputBytes, 0, preamble.Length);
            Buffer.BlockCopy(invalid, 0, inputBytes, preamble.Length, invalid.Length);
            Buffer.BlockCopy(body, 0, inputBytes, preamble.Length + invalid.Length, body.Length);
            for (int nonSeekable = 0; nonSeekable < 2; nonSeekable++)
            {
                using MemoryStream inner = new(inputBytes, writable: false);
                using Stream input =
                    nonSeekable == 0 ? (Stream)inner : new NonSeekableStream(inner);
                using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                    new LimitedPlatformAccessor()
                );
                using LuaEngine lua = LuaEngine.Create(
                    new LuaEngineOptions
                    {
                        Version = LuaVersionData.ToFacadeVersion(version),
                        StandardInput = input,
                    }
                );

                LuaValue result = await lua.RunAsync(
                        "local c = assert(io.read(1)); assert(#c == 1); local chunk = assert(loadfile()); return chunk()"
                    )
                    .ConfigureAwait(false);

                await Assert.That(result.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformShortReadBomDetectionPreservesInput(
            LuaCompatibilityVersion version
        )
        {
            Encoding[] encodings =
            {
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
                Encoding.Unicode,
                Encoding.BigEndianUnicode,
                Encoding.UTF32,
                new UTF32Encoding(bigEndian: true, byteOrderMark: true),
            };
            bool[] testNonSeekable = { true, true, true, true, false };
            for (int encodingIndex = 0; encodingIndex < encodings.Length; encodingIndex++)
            {
                Encoding encoding = encodings[encodingIndex];
                byte[] preamble = encoding.GetPreamble();
                byte[] body = encoding.GetBytes("xreturn 42\n");
                byte[] inputBytes = new byte[preamble.Length + body.Length];
                Buffer.BlockCopy(preamble, 0, inputBytes, 0, preamble.Length);
                Buffer.BlockCopy(body, 0, inputBytes, preamble.Length, body.Length);
                int nonSeekableModes = testNonSeekable[encodingIndex] ? 2 : 1;
                for (int nonSeekable = 0; nonSeekable < nonSeekableModes; nonSeekable++)
                {
                    using MemoryStream inner = new(inputBytes, writable: false);
                    using ShortReadStream shortInput = new(inner);
                    using Stream input =
                        nonSeekable == 0 ? (Stream)shortInput : new NonSeekableStream(shortInput);
                    using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                        new LimitedPlatformAccessor()
                    );
                    using LuaEngine lua = LuaEngine.Create(
                        new LuaEngineOptions
                        {
                            Version = LuaVersionData.ToFacadeVersion(version),
                            StandardInput = input,
                        }
                    );

                    LuaValue result = await lua.RunAsync(
                            "local c = assert(io.read(1)); local chunk = assert(loadfile()); return chunk()"
                        )
                        .ConfigureAwait(false);

                    await Assert.That(result.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
                }
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformSeekableBomStdinLoadsThroughLoadfile(
            LuaCompatibilityVersion version
        )
        {
            Encoding[] encodings =
            {
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
                Encoding.Unicode,
                Encoding.BigEndianUnicode,
                Encoding.UTF32,
            };
            string[] scripts =
            {
                "local c = assert(io.read(1)); local chunk = assert(loadfile()); return chunk()",
                "local c = assert(io.read(1)); assert(io.stdin:seek('set', 0) == 0); local again = assert(io.read(1)); return again == c",
                "local c = assert(io.read(1)); local chunk = assert(loadfile()); assert(chunk() == 42); assert(io.stdin:seek('set', 0) == 0); local again = assert(io.read(1)); return again == c",
                "assert(io.stdin:seek('set', 0) == 0); assert(io.stdin:seek('cur', 0) == 0); assert(io.stdin:seek('set', 1) == 1); assert(io.stdin:seek('cur', 0) == 1); assert(io.stdin:seek('set', 0) == 0); local c = assert(io.read(1)); return c == 'x'",
                "local c = assert(io.read(1)); local first = assert(loadfile()); assert(first() == 42); assert(io.stdin:seek('set', 0) == 0); local again = assert(io.read(1)); assert(again == c); local second = assert(loadfile()); return second() == 42",
            };
            for (int encodingIndex = 0; encodingIndex < encodings.Length; encodingIndex++)
            {
                Encoding encoding = encodings[encodingIndex];
                byte[] preamble = encoding.GetPreamble();
                byte[] body = encoding.GetBytes("xreturn 42\n");
                byte[] inputBytes = new byte[preamble.Length + body.Length];
                Buffer.BlockCopy(preamble, 0, inputBytes, 0, preamble.Length);
                Buffer.BlockCopy(body, 0, inputBytes, preamble.Length, body.Length);
                for (int scriptIndex = 0; scriptIndex < scripts.Length; scriptIndex++)
                {
                    using MemoryStream input = new(inputBytes, writable: false);
                    using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                        new LimitedPlatformAccessor()
                    );
                    using LuaEngine lua = LuaEngine.Create(
                        new LuaEngineOptions
                        {
                            Version = LuaVersionData.ToFacadeVersion(version),
                            StandardInput = input,
                        }
                    );

                    LuaValue result = await lua.RunAsync(scripts[scriptIndex])
                        .ConfigureAwait(false);

                    if (scriptIndex == 0)
                    {
                        await Assert.That(result.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
                    }
                    else
                    {
                        await Assert.That(result.Boolean).IsTrue().ConfigureAwait(false);
                    }
                }
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformBufferedStdInputPreservesBinaryDump(
            LuaCompatibilityVersion version
        )
        {
            Script dumpSource = new(version);
            LuaValue chunk = dumpSource.LoadString("return 42");
            using MemoryStream dumpStream = new();
            dumpSource.Dump(chunk, dumpStream);
            byte[] prefix = Encoding.UTF8.GetBytes("first line\n");
            byte[] dump = dumpStream.ToArray();
            byte[] inputBytes = new byte[prefix.Length + dump.Length];
            Buffer.BlockCopy(prefix, 0, inputBytes, 0, prefix.Length);
            Buffer.BlockCopy(dump, 0, inputBytes, prefix.Length, dump.Length);

            for (int nonSeekable = 0; nonSeekable < 2; nonSeekable++)
            {
                using MemoryStream inner = new(inputBytes, writable: false);
                using Stream input =
                    nonSeekable == 0 ? (Stream)inner : new NonSeekableStream(inner);
                using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                    new LimitedPlatformAccessor()
                );
                using LuaEngine lua = LuaEngine.Create(
                    new LuaEngineOptions
                    {
                        Version = LuaVersionData.ToFacadeVersion(version),
                        StandardInput = input,
                    }
                );

                LuaValue result = await lua.RunAsync(
                        "local first = assert(io.read('*l')); assert(first == 'first line'); local chunk = assert(loadfile()); return chunk()"
                    )
                    .ConfigureAwait(false);

                await Assert.That(result.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformBinaryDumpPreservesTrailingBomAsData(
            LuaCompatibilityVersion version
        )
        {
            Script dumpSource = new(version);
            LuaValue chunk = dumpSource.LoadString("return 42");
            using MemoryStream dumpStream = new();
            dumpSource.Dump(chunk, dumpStream);
            byte[] inputBytes = ConcatBytes(
                dumpStream.ToArray(),
                Encoding.UTF8.GetPreamble(),
                Encoding.UTF8.GetBytes("TAIL")
            );
            for (int nonSeekable = 0; nonSeekable < 2; nonSeekable++)
            {
                using MemoryStream inner = new(inputBytes, writable: false);
                using Stream input =
                    nonSeekable == 0 ? (Stream)inner : new NonSeekableStream(inner);
                using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                    new LimitedPlatformAccessor()
                );
                using LuaEngine lua = LuaEngine.Create(
                    new LuaEngineOptions
                    {
                        Version = LuaVersionData.ToFacadeVersion(version),
                        StandardInput = input,
                    }
                );

                LuaValue result = await lua.RunAsync(
                        "local f = assert(loadfile()); local v = f(); local tail = assert(io.read('*a')); return v == 42 and #tail == 5 and tail:sub(2) == 'TAIL'"
                    )
                    .ConfigureAwait(false);

                await Assert.That(result.Boolean).IsTrue().ConfigureAwait(false);
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformDirectLoadfileSkipsBomBeforeBinaryDump(
            LuaCompatibilityVersion version
        )
        {
            Script dumpSource = new(version);
            LuaValue chunk = dumpSource.LoadString("return 42");
            using MemoryStream dumpStream = new();
            dumpSource.Dump(chunk, dumpStream);
            byte[] dump = dumpStream.ToArray();
            byte[] preamble = Encoding.UTF8.GetPreamble();
            byte[] trailing = Encoding.UTF8.GetBytes("TAIL");
            byte[][] inputs =
            {
                ConcatBytes(preamble, dump),
                ConcatBytes(preamble, dump, trailing),
                ConcatBytes(preamble, dump, trailing),
            };
            string[] scripts =
            {
                "local f = assert(loadfile()); return f()",
                "local f = assert(loadfile()); local v = f(); local tail = assert(io.read('*a')); return v .. ':' .. tail",
                "assert(io.read(0)); local f = assert(loadfile()); local v = f(); local tail = assert(io.read('*a')); return v .. ':' .. tail",
            };
            for (int inputIndex = 0; inputIndex < inputs.Length; inputIndex++)
            {
                for (int nonSeekable = 0; nonSeekable < 2; nonSeekable++)
                {
                    using MemoryStream inner = new(inputs[inputIndex], writable: false);
                    using Stream input =
                        nonSeekable == 0 ? (Stream)inner : new NonSeekableStream(inner);
                    using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                        new LimitedPlatformAccessor()
                    );
                    using LuaEngine lua = LuaEngine.Create(
                        new LuaEngineOptions
                        {
                            Version = LuaVersionData.ToFacadeVersion(version),
                            StandardInput = input,
                        }
                    );

                    LuaValue result = await lua.RunAsync(scripts[inputIndex]).ConfigureAwait(false);

                    if (inputIndex == 0)
                    {
                        await Assert.That(result.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
                    }
                    else
                    {
                        await Assert
                            .That(result.AsString())
                            .IsEqualTo("42:TAIL")
                            .ConfigureAwait(false);
                    }
                }
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformSeekableDoubleBomKeepsSecondAsData(
            LuaCompatibilityVersion version
        )
        {
            Encoding[] encodings =
            {
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
                Encoding.Unicode,
                Encoding.BigEndianUnicode,
                Encoding.UTF32,
            };
            for (int encodingIndex = 0; encodingIndex < encodings.Length; encodingIndex++)
            {
                Encoding encoding = encodings[encodingIndex];
                byte[] preamble = encoding.GetPreamble();
                byte[] inputBytes = ConcatBytes(preamble, preamble, encoding.GetBytes("A"));
                using MemoryStream input = new(inputBytes, writable: false);
                using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                    new LimitedPlatformAccessor()
                );
                using LuaEngine lua = LuaEngine.Create(
                    new LuaEngineOptions
                    {
                        Version = LuaVersionData.ToFacadeVersion(version),
                        StandardInput = input,
                    }
                );

                LuaValue result = await lua.RunAsync(
                        "local c = assert(io.read(1)); local pos = assert(io.stdin:seek()); local rest = assert(io.read('*a')); return #c == 1 and c ~= 'A' and rest == 'A' and pos == "
                            + (preamble.Length * 2).ToString(
                                System.Globalization.CultureInfo.InvariantCulture
                            )
                    )
                    .ConfigureAwait(false);

                await Assert.That(result.Boolean).IsTrue().ConfigureAwait(false);
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformSeekableBomSeekLineAndNumberReads(
            LuaCompatibilityVersion version
        )
        {
            Encoding[] encodings =
            {
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: true),
                Encoding.Unicode,
                Encoding.UTF32,
            };
            string[] bodies = { "xreturn 42\n", "123abc" };
            string[] scripts =
            {
                "assert(io.read(1) == 'x'); assert(io.stdin:seek('set', 0) == 0); local line = assert(io.read('*l')); return line == 'xreturn 42'",
                "assert(io.read(1) == '1'); assert(io.stdin:seek('set', 0) == 0); local n = assert(io.read('*n')); return n == 123",
            };
            for (int encodingIndex = 0; encodingIndex < encodings.Length; encodingIndex++)
            {
                Encoding encoding = encodings[encodingIndex];
                byte[] preamble = encoding.GetPreamble();
                for (int inputIndex = 0; inputIndex < bodies.Length; inputIndex++)
                {
                    byte[] body = encoding.GetBytes(bodies[inputIndex]);
                    byte[] inputBytes = ConcatBytes(preamble, body);
                    using MemoryStream input = new(inputBytes, writable: false);
                    using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                        new LimitedPlatformAccessor()
                    );
                    using LuaEngine lua = LuaEngine.Create(
                        new LuaEngineOptions
                        {
                            Version = LuaVersionData.ToFacadeVersion(version),
                            StandardInput = input,
                        }
                    );

                    LuaValue result = await lua.RunAsync(scripts[inputIndex]).ConfigureAwait(false);

                    await Assert.That(result.Boolean).IsTrue().ConfigureAwait(false);
                }
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformBinaryDumpPreservesTrailingStdInput(
            LuaCompatibilityVersion version
        )
        {
            Script dumpSource = new(version);
            LuaValue chunk = dumpSource.LoadString("return 42");
            using MemoryStream dumpStream = new();
            dumpSource.Dump(chunk, dumpStream);
            byte[] dump = dumpStream.ToArray();
            byte[] trailing = Encoding.UTF8.GetBytes("TAIL");
            byte[] preamble = Encoding.UTF8.GetPreamble();
            byte[] line = Encoding.UTF8.GetBytes("first line\n");
            byte[] plainInput = ConcatBytes(dump, trailing);
            byte[] bomInput = ConcatBytes(preamble, line, dump, trailing);
            byte[][] inputs = { plainInput, bomInput, bomInput };
            string firstScript =
                "local chunk = assert(loadfile()); local value = chunk(); local tail = assert(io.read('*a')); return value .. ':' .. tail";
            string lineScript =
                "local first = assert(io.read('*l')); assert(first == 'first line'); local chunk = assert(loadfile()); local value = chunk(); local tail = assert(io.read('*a')); return value .. ':' .. tail";
            for (int i = 0; i < inputs.Length; i++)
            {
                bool nonSeekable = i < 2;
                using MemoryStream inner = new(inputs[i], writable: false);
                using Stream input = nonSeekable ? new NonSeekableStream(inner) : (Stream)inner;
                using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                    new LimitedPlatformAccessor()
                );
                using LuaEngine lua = LuaEngine.Create(
                    new LuaEngineOptions
                    {
                        Version = LuaVersionData.ToFacadeVersion(version),
                        StandardInput = input,
                    }
                );

                LuaValue result = await lua.RunAsync(i == 0 ? firstScript : lineScript)
                    .ConfigureAwait(false);

                await Assert.That(result.AsString()).IsEqualTo("42:TAIL").ConfigureAwait(false);
            }

            using StrictEndOfInputStream strictInput = new(dump);
            using ScriptPlatformScope strictPlatform = ScriptPlatformScope.Override(
                new LimitedPlatformAccessor()
            );
            using LuaEngine strictLua = LuaEngine.Create(
                new LuaEngineOptions
                {
                    Version = LuaVersionData.ToFacadeVersion(version),
                    StandardInput = strictInput,
                }
            );

            LuaValue strictResult = await strictLua
                .RunAsync("local chunk = assert(loadfile()); return chunk()")
                .ConfigureAwait(false);

            await Assert.That(strictResult.AsInteger()).IsEqualTo(42).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformNonSeekableBomEncodingSurvivesHandoff(
            LuaCompatibilityVersion version
        )
        {
            Script dumpSource = new(version);
            LuaValue chunk = dumpSource.LoadString("return 42");
            using MemoryStream dumpStream = new();
            dumpSource.Dump(chunk, dumpStream);
            byte[] dump = dumpStream.ToArray();
            Encoding encoding = Encoding.Unicode;
            byte[] preamble = encoding.GetPreamble();
            byte[] prefix = encoding.GetBytes("header\n");
            byte[] trailingText = encoding.GetBytes("tail");
            byte[] trailingScript = encoding.GetBytes("return 24\n");
            byte[][] inputs =
            {
                ConcatBytes(preamble, prefix, dump, trailingText),
                ConcatBytes(preamble, prefix, dump, trailingScript),
            };
            string[] scripts =
            {
                "local line = assert(io.read('*l')); assert(line == 'header'); local chunk = assert(loadfile()); assert(chunk() == 42); local tail = assert(io.read('*a')); return tail == 'tail'",
                "local line = assert(io.read('*l')); assert(line == 'header'); local first = assert(loadfile()); assert(first() == 42); local second = assert(loadfile()); return second() == 24",
            };
            for (int i = 0; i < inputs.Length; i++)
            {
                using NonSeekableStream input = new(new MemoryStream(inputs[i], writable: false));
                using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                    new LimitedPlatformAccessor()
                );
                using LuaEngine lua = LuaEngine.Create(
                    new LuaEngineOptions
                    {
                        Version = LuaVersionData.ToFacadeVersion(version),
                        StandardInput = input,
                    }
                );

                LuaValue result = await lua.RunAsync(scripts[i]).ConfigureAwait(false);

                await Assert.That(result.Boolean).IsTrue().ConfigureAwait(false);
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformBomProbeStopsWhenPrefixRuledOut(
            LuaCompatibilityVersion version
        )
        {
            byte[] inputBytes = { 0xEF, 0x80, 0x80 };
            using StrictEndOfInputStream input = new(inputBytes);
            using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                new LimitedPlatformAccessor()
            );
            using LuaEngine lua = LuaEngine.Create(
                new LuaEngineOptions
                {
                    Version = LuaVersionData.ToFacadeVersion(version),
                    StandardInput = input,
                }
            );

            LuaValue result = await lua.RunAsync("local c = assert(io.read(1)); return #c")
                .ConfigureAwait(false);

            await Assert.That(result.AsInteger()).IsEqualTo(1).ConfigureAwait(false);

            using StrictSeekableInputStream seekableInput = new(Encoding.UTF8.GetBytes("x"));
            using ScriptPlatformScope seekablePlatform = ScriptPlatformScope.Override(
                new LimitedPlatformAccessor()
            );
            using LuaEngine seekableLua = LuaEngine.Create(
                new LuaEngineOptions
                {
                    Version = LuaVersionData.ToFacadeVersion(version),
                    StandardInput = seekableInput,
                }
            );

            LuaValue seekableResult = await seekableLua
                .RunAsync("return io.read(1) == 'x'")
                .ConfigureAwait(false);

            await Assert.That(seekableResult.Boolean).IsTrue().ConfigureAwait(false);

            using StrictEndOfInputStream nulInput = new(new byte[] { 0x00 });
            using ScriptPlatformScope nulPlatform = ScriptPlatformScope.Override(
                new LimitedPlatformAccessor()
            );
            using LuaEngine nulLua = LuaEngine.Create(
                new LuaEngineOptions
                {
                    Version = LuaVersionData.ToFacadeVersion(version),
                    StandardInput = nulInput,
                }
            );

            LuaValue nulResult = await nulLua
                .RunAsync("return #assert(io.read(1))")
                .ConfigureAwait(false);

            await Assert.That(nulResult.AsInteger()).IsEqualTo(1).ConfigureAwait(false);
        }

        [Test]
        public async Task RecordingPrefixStreamsFlattenAcrossHandoffs()
        {
            using NonSeekableStream host = new(new MemoryStream(new byte[16], writable: false));
            using RecordingReadStream recording = new(host);
            FieldInfo innerField = typeof(RecordingReadStream).GetField(
                "_inner",
                BindingFlags.Instance | BindingFlags.NonPublic
            );

            for (int i = 0; i < 500; i++)
            {
                Stream inner = (Stream)innerField.GetValue(recording);
                using RecordingReadStream.HandoffStream handoff = new(
                    inner,
                    new byte[] { 1, 2, 3, 4 },
                    0
                );
                handoff.ReadByte();
                recording.RestoreFromHandoff(handoff);
            }

            Stream current = (Stream)innerField.GetValue(recording);
            int depth = 0;
            while (current != null && current.GetType().Name == "PrefixedReadStream")
            {
                depth++;
                FieldInfo tailField = current
                    .GetType()
                    .GetField("_tail", BindingFlags.Instance | BindingFlags.NonPublic);
                current = (Stream)tailField.GetValue(current);
            }

            await Assert.That(depth).IsLessThanOrEqualTo(1).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformLoadfileSynchronizesConsumedStdin(
            LuaCompatibilityVersion version
        )
        {
            string[] inputs = { "header\nreturn 42\n", "header\nreturn = = 1\n" };
            for (int inputIndex = 0; inputIndex < inputs.Length; inputIndex++)
            {
                using MemoryStream input = new(
                    Encoding.UTF8.GetBytes(inputs[inputIndex]),
                    writable: false
                );
                using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                    new LimitedPlatformAccessor()
                );
                using LuaEngine lua = LuaEngine.Create(
                    new LuaEngineOptions
                    {
                        Version = LuaVersionData.ToFacadeVersion(version),
                        StandardInput = input,
                    }
                );

                LuaValue result = await lua.RunAsync(
                        inputIndex == 0
                            ? "local line = assert(io.read('*l')); assert(line == 'header'); local first = assert(loadfile()); assert(first() == 42); local second = assert(loadfile()); return second() == nil"
                            : "local line = assert(io.read('*l')); assert(line == 'header'); local failed = loadfile(); assert(failed == nil); local second = assert(loadfile()); return second() == nil"
                    )
                    .ConfigureAwait(false);

                await Assert.That(result.Boolean).IsTrue().ConfigureAwait(false);
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task LimitedPlatformMissingStandardInputMakesLoadfileCatchable(
            LuaCompatibilityVersion version
        )
        {
            using MemoryStream output = new();
            using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                new LimitedPlatformAccessor()
            );
            using LuaEngine lua = LuaEngine.Create(
                new LuaEngineOptions
                {
                    Version = LuaVersionData.ToFacadeVersion(version),
                    StandardOutput = output,
                }
            );

            LuaValue result = await lua.RunAsync(
                    "local okLoad, errLoad = pcall(loadfile)\n"
                        + "local okDo, errDo = pcall(dofile)\n"
                        + "local message = 'stdin stream is not available'\n"
                        + "return not okLoad and tostring(errLoad):find(message, 1, true) ~= nil and not okDo and tostring(errDo):find(message, 1, true) ~= nil"
                )
                .ConfigureAwait(false);

            await Assert.That(result.Boolean).IsTrue().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task PlatformWithoutStdIoCapabilityKeepsIoAbsent(
            LuaCompatibilityVersion version
        )
        {
            using MemoryStream output = new();
            using ScriptPlatformScope platform = ScriptPlatformScope.Override(
                new FilteringPlatformAccessor()
            );
            using LuaEngine lua = LuaEngine.Create(
                new LuaEngineOptions
                {
                    Version = LuaVersionData.ToFacadeVersion(version),
                    StandardOutput = output,
                }
            );

            LuaValue result = await lua.RunAsync("return type(io)").ConfigureAwait(false);

            await Assert.That(result.AsString()).IsEqualTo("nil").ConfigureAwait(false);
        }

        [Test]
        public async Task StdIoCallbacksAreRootedForUnityLinker()
        {
            MethodInfo[] methods = typeof(StdIoModule).GetMethods(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static
            );
            int rooted = 0;

            for (int i = 0; i < methods.Length; i++)
            {
                MethodInfo method = methods[i];
                bool discovered =
                    method.Name == "NovaSharpInit"
                    || method.GetCustomAttribute<NovaSharpModuleMethodAttribute>() != null;
                if (!discovered)
                {
                    continue;
                }

                rooted++;
                await Assert
                    .That(method.GetCustomAttribute<PreserveAttribute>())
                    .IsNotNull()
                    .Because(
                        $"StdIoModule.{method.Name} is discovered by reflection and must stay rooted under IL2CPP"
                    );
            }

            await Assert.That(rooted).IsEqualTo(9).ConfigureAwait(false);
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

        private static byte[] ConcatBytes(params byte[][] parts)
        {
            int total = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                total += parts[i].Length;
            }

            byte[] combined = new byte[total];
            int offset = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                Buffer.BlockCopy(parts[i], 0, combined, offset, parts[i].Length);
                offset += parts[i].Length;
            }

            return combined;
        }

        private sealed class StrictSeekableInputStream : Stream
        {
            private readonly byte[] _data;
            private int _position;

            internal StrictSeekableInputStream(byte[] data)
            {
                _data = data;
            }

            public override bool CanRead => true;

            public override bool CanSeek => true;

            public override bool CanWrite => false;

            public override long Length => _data.Length;

            public override long Position
            {
                get => _position;
                set => _position = (int)value;
            }

            public override void Flush() { }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (_position >= _data.Length)
                {
                    throw new InvalidOperationException(
                        "Read past the available input; the stream is still live."
                    );
                }

                int toCopy = Math.Min(count, _data.Length - _position);
                Buffer.BlockCopy(_data, _position, buffer, offset, toCopy);
                _position += toCopy;
                return toCopy;
            }

            public override long Seek(long offset, SeekOrigin origin)
            {
                long target = origin switch
                {
                    SeekOrigin.Begin => offset,
                    SeekOrigin.Current => _position + offset,
                    SeekOrigin.End => _data.Length + offset,
                    _ => throw new ArgumentOutOfRangeException(nameof(origin)),
                };
                _position = (int)target;
                return _position;
            }

            public override void SetLength(long value)
            {
                throw new NotSupportedException();
            }

            public override void Write(byte[] buffer, int offset, int count)
            {
                throw new NotSupportedException();
            }
        }

        private sealed class StrictEndOfInputStream : Stream
        {
            private readonly byte[] _data;
            private int _position;

            internal StrictEndOfInputStream(byte[] data)
            {
                _data = data;
            }

            public override bool CanRead => true;

            public override bool CanSeek => false;

            public override bool CanWrite => false;

            public override long Length => throw new NotSupportedException();

            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            public override void Flush() { }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (_position >= _data.Length)
                {
                    throw new InvalidOperationException(
                        "Read past the available input; the stream is still live."
                    );
                }

                int toCopy = Math.Min(count, _data.Length - _position);
                Buffer.BlockCopy(_data, _position, buffer, offset, toCopy);
                _position += toCopy;
                return toCopy;
            }

            public override long Seek(long offset, SeekOrigin origin)
            {
                throw new NotSupportedException();
            }

            public override void SetLength(long value)
            {
                throw new NotSupportedException();
            }

            public override void Write(byte[] buffer, int offset, int count)
            {
                throw new NotSupportedException();
            }
        }

        private sealed class FilteringPlatformAccessor : LimitedPlatformAccessor
        {
            public override CoreModules FilterSupportedCoreModules(CoreModules coreModules)
            {
                return coreModules & ~CoreModules.Io;
            }
        }

        private sealed class ShortReadStream : Stream
        {
            private readonly Stream _inner;

            internal ShortReadStream(Stream inner)
            {
                _inner = inner;
            }

            public override bool CanRead => _inner.CanRead;

            public override bool CanSeek => _inner.CanSeek;

            public override bool CanWrite => _inner.CanWrite;

            public override long Length => _inner.Length;

            public override long Position
            {
                get => _inner.Position;
                set => _inner.Position = value;
            }

            public override void Flush() { }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (count <= 0)
                {
                    return 0;
                }

                return _inner.Read(buffer, offset, 1);
            }

            public override long Seek(long offset, SeekOrigin origin)
            {
                return _inner.Seek(offset, origin);
            }

            public override void SetLength(long value)
            {
                _inner.SetLength(value);
            }

            public override void Write(byte[] buffer, int offset, int count)
            {
                _inner.Write(buffer, offset, count);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    _inner.Dispose();
                }

                base.Dispose(disposing);
            }
        }

        private sealed class NonSeekableStream : Stream
        {
            private readonly Stream _inner;

            internal NonSeekableStream(Stream inner)
            {
                _inner = inner;
            }

            public override bool CanRead => _inner.CanRead;

            public override bool CanSeek => false;

            public override bool CanWrite => false;

            public override long Length => throw new NotSupportedException();

            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            public override void Flush() { }

            public override int Read(byte[] buffer, int offset, int count)
            {
                return _inner.Read(buffer, offset, count);
            }

            public override long Seek(long offset, SeekOrigin origin)
            {
                throw new NotSupportedException();
            }

            public override void SetLength(long value)
            {
                throw new NotSupportedException();
            }

            public override void Write(byte[] buffer, int offset, int count)
            {
                throw new NotSupportedException();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    _inner.Dispose();
                }

                base.Dispose(disposing);
            }
        }
    }
}
