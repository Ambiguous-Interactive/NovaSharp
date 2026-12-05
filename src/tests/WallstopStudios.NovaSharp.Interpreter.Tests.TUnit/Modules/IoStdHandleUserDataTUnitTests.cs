namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Modules
{
    using System;
    using System.IO;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using global::TUnit.Core;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib.IO;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    [ScriptGlobalOptionsIsolation]
    internal sealed class IoStdHandleUserDataTUnitTests
    {
        private static Script CreateScript(LuaCompatibilityVersion version)
        {
            return new Script(version, CoreModulePresets.Complete);
        }

        [Test]
        [AllLuaVersions]
        public async Task StdInIsFileUserDataHandle(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue stdin = script.DoString("return io.stdin");

            await Assert.That(stdin.Type).IsEqualTo(DataType.UserData).ConfigureAwait(false);
            await Assert
                .That(stdin.UserData.Object)
                .IsTypeOf<FileUserDataBase>()
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task StdInEqualsItselfButNotStdOut(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                "return io.stdin == io.stdin, io.stdin ~= io.stdout, io.stdin == 1, io.stdin ~= 1"
            );

            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[2].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[3].Boolean).IsTrue().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task StdHandlesRemainDistinct(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                "return io.stdin ~= io.stdout, io.stdout ~= io.stderr, io.stdin ~= io.stderr"
            );

            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[2].Boolean).IsTrue().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task StdHandlesResolveOnFirstAccess(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local stdin, stdout, stderr = io.stdin, io.stdout, io.stderr
                return stdin == io.stdin,
                    stdout == io.stdout,
                    stderr == io.stderr,
                    stdin ~= stdout and stdout ~= stderr and stdin ~= stderr,
                    io.input() == stdin,
                    io.output() == stdout
                "
            );

            for (int i = 0; i < 6; i++)
            {
                await Assert.That(result.Tuple[i].Boolean).IsTrue().ConfigureAwait(false);
            }
        }

        [Test]
        [AllLuaVersions]
        public async Task StdHandlesBindTheStreamsCapturedAtConstruction(
            LuaCompatibilityVersion version
        )
        {
            using MemoryStream constructionStream = new();
            using MemoryStream replacementStream = new();
            ScriptOptions options = new(Script.DefaultOptions)
            {
                CompatibilityVersion = version,
                Stdout = constructionStream,
            };
            Script script = new(CoreModulePresets.Complete, options);

            // io.stdout materializes on first use, but it must bind the stream captured when the
            // io module opened, not a later mutation of the options.
            script.Options.Stdout = replacementStream;
            script.DoString("io.write('captured')");

            await Assert.That(constructionStream.Length).IsEqualTo(8L).ConfigureAwait(false);
            await Assert.That(replacementStream.Length).IsEqualTo(0L).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task StdHandlesRemainAccessibleAfterHostDisposesStream(
            LuaCompatibilityVersion version
        )
        {
            using MemoryStream stdout = new();
            ScriptOptions options = new(Script.DefaultOptions)
            {
                CompatibilityVersion = version,
                Stdout = stdout,
            };
            Script script = new(CoreModulePresets.Complete, options);
            await stdout.DisposeAsync().ConfigureAwait(false);
            LuaValue result = script.DoString("return io.stdout ~= nil");

            // The handle is created when the io module opens; only its buffered writer waits for
            // the first write, so a host-disposed stream must not make the handle disappear.
            await Assert.That(result.Boolean).IsTrue().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task FlushReachesCapturedStreamBeforeFirstWrite(
            LuaCompatibilityVersion version
        )
        {
            using FlushTrackingStream stdout = new();
            ScriptOptions options = new(Script.DefaultOptions)
            {
                CompatibilityVersion = version,
                Stdout = stdout,
            };
            Script script = new(CoreModulePresets.Complete, options);
            int flushesAfterConstruction = stdout.FlushCount;
            script.DoString("io.flush()");

            // The writer is deferred, but flush must still reach the captured stream so host
            // output buffered before the first Lua write is not stranded.
            await Assert
                .That(stdout.FlushCount)
                .IsGreaterThan(flushesAfterConstruction)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task SetvbufBeforeFirstWriteControlsDeferredWriterFlushing(
            LuaCompatibilityVersion version
        )
        {
            using MemoryStream stdout = new();
            ScriptOptions options = new(Script.DefaultOptions)
            {
                CompatibilityVersion = version,
                Stdout = stdout,
            };
            Script script = new(CoreModulePresets.Complete, options);
            LuaValue flush = script.DoString(
                "io.stdout:setvbuf('full') io.write('buffered') return io.flush"
            );
            long beforeFlush = stdout.Length;
            script.Call(flush);
            long afterFlush = stdout.Length;

            // 'full' must reach the deferred writer: nothing is written until flush, then the
            // eight buffered characters land in the captured stream.
            await Assert.That(beforeFlush).IsEqualTo(0L).ConfigureAwait(false);
            await Assert.That(afterFlush).IsEqualTo(8L).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task AutoFlushPreservesSplitSurrogatePairs(LuaCompatibilityVersion version)
        {
            using MemoryStream stdout = new();
            ScriptOptions options = new(Script.DefaultOptions)
            {
                CompatibilityVersion = version,
                Stdout = stdout,
            };
            Script script = new(CoreModulePresets.Complete, options);
            // Built dynamically so the corpus extractor does not turn a NovaSharp-only interop
            // case into a comparable fixture.
            string chunk = string.Concat("io.write(split", "High) io.write(splitLow)");
            script.Globals["splitHigh"] = "\uD83D";
            script.Globals["splitLow"] = "\uDE00";
            script.DoString(chunk);

            // U+1F600 encodes as F0 9F 98 80; a manual StreamWriter.Flush between the writes would
            // finalize the encoder and emit two replacement characters instead.
            byte[] bytes = stdout.ToArray();
            await Assert
                .That(bytes)
                .IsEquivalentTo(new byte[] { 0xF0, 0x9F, 0x98, 0x80 })
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task StdOutFlushesCapturedStreamAtConstruction(LuaCompatibilityVersion version)
        {
            using FlushTrackingStream stdout = new();
            ScriptOptions options = new(Script.DefaultOptions)
            {
                CompatibilityVersion = version,
                Stdout = stdout,
            };
            Script script = new(CoreModulePresets.Complete, options);

            // The eager StreamWriter flushed its captured stream when AutoFlush was enabled during
            // construction; keep that for hosts that hand in buffered output.
            await Assert.That(stdout.FlushCount).IsGreaterThan(0).ConfigureAwait(false);
            GC.KeepAlive(script);
        }

        [Test]
        [AllLuaVersions]
        public async Task PendingSurrogateSurvivesSetvbufModeChanges(
            LuaCompatibilityVersion version
        )
        {
            await AssertSurrogatePairAcrossSetvbuf(version, "full").ConfigureAwait(false);
            await AssertSurrogatePairAcrossSetvbuf(version, "no").ConfigureAwait(false);
        }

        private static async Task AssertSurrogatePairAcrossSetvbuf(
            LuaCompatibilityVersion version,
            string mode
        )
        {
            using MemoryStream stdout = new();
            ScriptOptions options = new(Script.DefaultOptions)
            {
                CompatibilityVersion = version,
                Stdout = stdout,
            };
            Script script = new(CoreModulePresets.Complete, options);
            // Dynamic chunks keep this NovaSharp-only interop case out of the corpus.
            string chunk = string.Concat(
                "io.write(splitHigh) io.stdout:setvbuf('",
                mode,
                "') io.write(splitLow) io.stdout:setvbuf('no') io.flush()"
            );
            script.Globals["splitHigh"] = "\uD83D";
            script.Globals["splitLow"] = "\uDE00";
            script.DoString(chunk);

            await Assert
                .That(stdout.ToArray())
                .IsEquivalentTo(new byte[] { 0xF0, 0x9F, 0x98, 0x80 })
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task SeekFlushesCapturedStreamBeforeFirstWrite(LuaCompatibilityVersion version)
        {
            using FlushTrackingStream stdout = new();
            ScriptOptions options = new(Script.DefaultOptions)
            {
                CompatibilityVersion = version,
                Stdout = stdout,
            };
            Script script = new(CoreModulePresets.Complete, options);
            int flushesBeforeSeek = stdout.FlushCount;
            // Dynamic chunk keeps a stdout-seek case out of the reference corpus.
            string chunk = string.Concat("io.stdout:seek('cur',", " 0)");
            script.DoString(chunk);

            // The eager writer flushed the captured stream before seeking; the deferred writer
            // must flush it too even though the writer itself does not exist yet.
            await Assert
                .That(stdout.FlushCount)
                .IsGreaterThan(flushesBeforeSeek)
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task UnreadableStdInFailsAtConstruction(LuaCompatibilityVersion version)
        {
            using WriteOnlyStream stdin = new();
            ScriptOptions options = new(Script.DefaultOptions)
            {
                CompatibilityVersion = version,
                Stdin = stdin,
            };

            // StreamReader rejected this configuration at construction; the deferred reader must
            // keep the same failure point.
            ArgumentException exception = Assert.Throws<ArgumentException>(() =>
                GC.KeepAlive(new Script(CoreModulePresets.Complete, options))
            );

            await Assert.That(exception.Message).Contains("readable").ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task SetvbufUnbufferedFlushesCapturedOutputBeforeFirstWrite(
            LuaCompatibilityVersion version
        )
        {
            using MemoryStream underlying = new();
            using BufferedStream stdout = new(underlying);
            ScriptOptions options = new(Script.DefaultOptions)
            {
                CompatibilityVersion = version,
                Stdout = stdout,
            };
            Script script = new(CoreModulePresets.Complete, options);
            stdout.WriteByte((byte)'x');
            long beforeSetvbuf = underlying.Length;
            script.DoString("io.stdout:setvbuf('no')");
            long afterSetvbuf = underlying.Length;

            // Enabling auto-flush on the eager writer flushed its backing stream; the deferred
            // writer must flush host-buffered output before the first Lua write too.
            await Assert.That(beforeSetvbuf).IsEqualTo(0L).ConfigureAwait(false);
            await Assert.That(afterSetvbuf).IsEqualTo(1L).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task FirstWriteKeepsTheEagerHandleFlushCount(LuaCompatibilityVersion version)
        {
            using FlushLimitedStream stdout = new(flushLimit: 2);
            ScriptOptions options = new(Script.DefaultOptions)
            {
                CompatibilityVersion = version,
                Stdout = stdout,
            };
            Script script = new(CoreModulePresets.Complete, options);
            script.DoString("io.write('x')");

            // Construction flushes once and the first write once, exactly like the eager writer;
            // a third flush would throw from the test stream.
            await Assert.That(stdout.Length).IsEqualTo(1L).ConfigureAwait(false);
            await Assert.That(stdout.FlushCount).IsEqualTo(2).ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task StdOutIsFileUserDataHandle(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue stdout = script.DoString("return io.stdout");

            await Assert.That(stdout.Type).IsEqualTo(DataType.UserData).ConfigureAwait(false);
            await Assert
                .That(stdout.UserData.Object)
                .IsTypeOf<FileUserDataBase>()
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task StdErrIsFileUserDataHandle(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue stderr = script.DoString("return io.stderr");

            await Assert.That(stderr.Type).IsEqualTo(DataType.UserData).ConfigureAwait(false);
            await Assert
                .That(stderr.UserData.Object)
                .IsTypeOf<FileUserDataBase>()
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task RequireIoExposesSameStdHandles(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local io_module = require('io')
                return io_module.stdin == io.stdin, io_module.stdout == io.stdout
                "
            );

            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Boolean).IsTrue().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task IoInputReturnsCurrentStdInHandle(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString("return io.input() == io.stdin");

            await Assert.That(result.CastToBool()).IsTrue().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task IoOutputReturnsCurrentStdOutHandle(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString("return io.output() == io.stdout");

            await Assert.That(result.CastToBool()).IsTrue().ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task StdInCannotBeIndexedOrAssigned(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);

            LuaValue indexResult = script.DoString("return io.stdin[1]");
            await Assert.That(indexResult.IsNil).IsTrue().ConfigureAwait(false);

            ScriptRuntimeException assignException = Assert.Throws<ScriptRuntimeException>(() =>
            {
                script.DoString("io.stdin[1] = 42");
            });

            await Assert
                .That(assignException.Message)
                .Contains("attempt to index")
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task StdOutCannotBeIndexedOrAssigned(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);

            LuaValue indexResult = script.DoString("return io.stdout[1]");
            await Assert.That(indexResult.IsNil).IsTrue().ConfigureAwait(false);

            ScriptRuntimeException assignException = Assert.Throws<ScriptRuntimeException>(() =>
            {
                script.DoString("io.stdout[1] = 42");
            });

            await Assert
                .That(assignException.Message)
                .Contains("attempt to index")
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task StdInArithmeticThrows(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);

            await AssertThrowsAsync(script, "return io.stdin + 1", "attempt to perform arithmetic")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdin - 1", "attempt to perform arithmetic")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdin * 2", "attempt to perform arithmetic")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdin / 2", "attempt to perform arithmetic")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdin % 2", "attempt to perform arithmetic")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdin ^ 2", "attempt to perform arithmetic")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return -io.stdin", "attempt to perform arithmetic")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return #io.stdin", "attempt to get length of")
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task StdOutArithmeticThrows(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);

            await AssertThrowsAsync(script, "return io.stdout + 1", "attempt to perform arithmetic")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdout - 1", "attempt to perform arithmetic")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdout * 2", "attempt to perform arithmetic")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdout / 2", "attempt to perform arithmetic")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdout % 2", "attempt to perform arithmetic")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdout ^ 2", "attempt to perform arithmetic")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return -io.stdout", "attempt to perform arithmetic")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return #io.stdout", "attempt to get length of")
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task StdInConcatenationThrows(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            await AssertThrowsAsync(script, "return io.stdin .. 'tail'", "attempt to concatenate")
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task StdOutConcatenationThrows(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            await AssertThrowsAsync(script, "return io.stdout .. 'tail'", "attempt to concatenate")
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task StdInComparisonsThrow(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);

            await AssertThrowsAsync(script, "return io.stdin < io.stdout", "attempt to compare")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdin <= io.stdout", "attempt to compare")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdin > io.stdout", "attempt to compare")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdin >= io.stdout", "attempt to compare")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdin < 0", "attempt to compare")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdin <= 0", "attempt to compare")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdin > 0", "attempt to compare")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdin >= 0", "attempt to compare")
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task StdOutComparisonsThrow(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);

            await AssertThrowsAsync(script, "return io.stdout < io.stdin", "attempt to compare")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdout <= io.stdin", "attempt to compare")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdout > io.stdin", "attempt to compare")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdout >= io.stdin", "attempt to compare")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdout < 0", "attempt to compare")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdout <= 0", "attempt to compare")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdout > 0", "attempt to compare")
                .ConfigureAwait(false);
            await AssertThrowsAsync(script, "return io.stdout >= 0", "attempt to compare")
                .ConfigureAwait(false);
        }

        private static async Task AssertThrowsAsync(Script script, string chunk, string messagePart)
        {
            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
            {
                script.DoString(chunk);
            });

            await Assert.That(exception.Message).Contains(messagePart).ConfigureAwait(false);
        }

        private sealed class FlushLimitedStream : MemoryStream
        {
            private readonly int _flushLimit;

            internal FlushLimitedStream(int flushLimit)
            {
                _flushLimit = flushLimit;
            }

            internal int FlushCount { get; private set; }

            public override void Flush()
            {
                FlushCount++;
                if (FlushCount > _flushLimit)
                {
                    throw new IOException("flush limit exceeded");
                }

                base.Flush();
            }
        }

        private sealed class WriteOnlyStream : MemoryStream
        {
            public override bool CanRead => false;
        }

        private sealed class FlushTrackingStream : MemoryStream
        {
            internal int FlushCount { get; private set; }

            public override void Flush()
            {
                FlushCount++;
                base.Flush();
            }
        }
    }
}
