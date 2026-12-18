namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Modules
{
    using System;
    using System.IO;
    using System.Text;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Interpreter.Platforms;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.Scopes;

    /// <summary>
    /// Pins <c>io.open</c> modes to C <c>fopen</c> semantics for both shipped platform accessors
    /// and every Lua version. Each script prints a portable summary so its extracted fixture is
    /// compared against the reference interpreters.
    /// </summary>
    [ScriptGlobalOptionsIsolation]
    internal sealed class IoOpenModeTUnitTests
    {
        private const string CanonicalModesSummary =
            "r:nil:abcdef|w:open:XY|a:open:abcdefXY|r+:nil:XYcdef|w+:open:XY|a+:open:abcdefXY|rb:nil:abcdef|wb:open:XY|ab:open:abcdefXY|r+b:nil:XYcdef|w+b:open:XY|a+b:open:abcdefXY|a:seek=2:abcdefZ|a+:seek=2:abcdefZ|ab:seek=2:abcdefZ|a+b:seek=2:abcdefZ";

        private const string InvalidModesSummary =
            "rw=err:invalid mode|rb+=err:invalid mode|r++=err:invalid mode|rt=err:invalid mode|x=err:invalid mode|<empty>=err:invalid mode";

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task OpenModesFollowFopenSemantics(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            string summary = script
                .DoString(
                    @"
local modes = {'r','w','a','r+','w+','a+','rb','wb','ab','r+b','w+b','a+b'}
local out = {}
local function readAll(path)
  local f = assert(io.open(path, 'rb'))
  local content = f:read('*a')
  f:close()
  return content
end
for _, mode in ipairs(modes) do
  local missing = os.tmpname()
  os.remove(missing)
  local created = io.open(missing, mode)
  local missingResult = created ~= nil and 'open' or 'nil'
  if created then created:close() end
  os.remove(missing)

  local existing = os.tmpname()
  local seed = assert(io.open(existing, 'wb'))
  seed:write('abcdef')
  seed:close()
  local opened = io.open(existing, mode)
  local existingResult
  if not opened then
    existingResult = 'nil'
  else
    opened:write('XY')
    opened:close()
    existingResult = readAll(existing)
  end
  os.remove(existing)
  out[#out + 1] = mode .. ':' .. missingResult .. ':' .. existingResult
end
for _, mode in ipairs({'a','a+','ab','a+b'}) do
  local existing = os.tmpname()
  local seed = assert(io.open(existing, 'wb'))
  seed:write('abcdef')
  seed:close()
  local opened = assert(io.open(existing, mode))
  local seekResult = opened:seek('set', 2)
  opened:write('Z')
  opened:close()
  out[#out + 1] = mode .. ':seek=' .. tostring(seekResult) .. ':' .. readAll(existing)
  os.remove(existing)
end
local summary = table.concat(out, '|')
print(summary)
return summary
"
                )
                .String;

            await Assert.That(summary).IsEqualTo(CanonicalModesSummary).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task InvalidModesAreRejectedWithInvalidMode(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            string summary = script
                .DoString(
                    @"
local out = {}
for _, mode in ipairs({'rw','rb+','r++','rt','x',''}) do
  local name = os.tmpname()
  local seed = assert(io.open(name, 'wb'))
  seed:write('abcdef')
  seed:close()
  local ok, file = pcall(io.open, name, mode)
  local label = mode == '' and '<empty>' or mode
  if ok and file then
    file:close()
    out[#out + 1] = label .. '=open'
  elseif ok then
    out[#out + 1] = label .. '=nil'
  else
    out[#out + 1] = label .. '=err:' .. tostring(file:match('%((.-)%)$'))
  end
  os.remove(name)
end
local summary = table.concat(out, '|')
print(summary)
return summary
"
                )
                .String;

            await Assert.That(summary).IsEqualTo(InvalidModesSummary).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task BothPlatformAccessorsOpenEveryCanonicalModeLikeFopen()
        {
            IPlatformAccessor[] accessors =
            {
                new DotNetCorePlatformAccessor(),
                new StandardPlatformAccessor(),
            };
            string[] modes =
            {
                "r",
                "w",
                "a",
                "r+",
                "w+",
                "a+",
                "rb",
                "wb",
                "ab",
                "r+b",
                "w+b",
                "a+b",
            };

            foreach (IPlatformAccessor accessor in accessors)
            {
                foreach (string mode in modes)
                {
                    await AssertAccessorModeAsync(accessor, mode).ConfigureAwait(false);
                }
            }
        }

        private static async Task AssertAccessorModeAsync(IPlatformAccessor accessor, string mode)
        {
            bool plus = mode.Contains('+', StringComparison.Ordinal);

            using (TempFileScope missingScope = TempFileScope.Create(extension: ".txt"))
            {
                File.Delete(missingScope.FilePath);
                if (mode[0] != 'r')
                {
                    using Stream created = accessor.OpenFile(
                        script: null,
                        missingScope.FilePath,
                        Encoding.UTF8,
                        mode
                    );
                    await Assert.That(created.CanRead).IsEqualTo(plus).ConfigureAwait(false);
                    await Assert.That(created.CanWrite).IsTrue().ConfigureAwait(false);
                }
                else
                {
                    Assert.Throws<FileNotFoundException>(() =>
                    {
                        using Stream missing = accessor.OpenFile(
                            script: null,
                            missingScope.FilePath,
                            Encoding.UTF8,
                            mode
                        );
                    });
                }
            }

            using TempFileScope existingScope = TempFileScope.CreateWithText("abcdef");
            using (
                Stream stream = accessor.OpenFile(
                    script: null,
                    existingScope.FilePath,
                    Encoding.UTF8,
                    mode
                )
            )
            {
                await Assert
                    .That(stream.CanRead)
                    .IsEqualTo(mode[0] == 'r' || plus)
                    .ConfigureAwait(false);
                await Assert
                    .That(stream.CanWrite)
                    .IsEqualTo(mode[0] != 'r' || plus)
                    .ConfigureAwait(false);
                if (mode[0] == 'a' && !plus)
                {
                    await Assert.That(stream.Position).IsEqualTo(6L).ConfigureAwait(false);
                }
                else
                {
                    await Assert.That(stream.Position).IsEqualTo(0L).ConfigureAwait(false);
                }

                if (stream.CanWrite)
                {
                    byte[] payload = Encoding.UTF8.GetBytes("XY");
                    await stream.WriteAsync(payload.AsMemory()).ConfigureAwait(false);
                }
            }

            string expectedContent = mode[0] switch
            {
                'w' => "XY",
                'a' => "abcdefXY",
                _ when plus => "XYcdef",
                _ => "abcdef",
            };
            string content = await File.ReadAllTextAsync(existingScope.FilePath)
                .ConfigureAwait(false);
            await Assert.That(content).IsEqualTo(expectedContent).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RepeatedBinaryModifiersFollowCheckmodeVersion(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScript(version);
            string summary = script
                .DoString(
                    @"
local out = {}
for _, mode in ipairs({'rbb','wbb','r+bb'}) do
  local name = os.tmpname()
  local seed = assert(io.open(name, 'wb'))
  seed:write('x')
  seed:close()
  local ok, file = pcall(io.open, name, mode)
  if ok and file then
    file:close()
    out[#out + 1] = mode .. '=open'
  elseif ok then
    out[#out + 1] = mode .. '=nil'
  else
    out[#out + 1] = mode .. '=err:' .. tostring(file:match('%((.-)%)$'))
  end
  os.remove(name)
end
local summary = table.concat(out, '|')
print(summary)
return summary
"
                )
                .String;

            string expected = LuaVersionDefaults.Resolve(version) switch
            {
                LuaCompatibilityVersion.Lua52 =>
                    "rbb=err:invalid mode|wbb=err:invalid mode|r+bb=err:invalid mode",
                _ => "rbb=open|wbb=open|r+bb=open",
            };
            await Assert.That(summary).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments("rw", true)]
        [global::TUnit.Core.Arguments("rb+", true)]
        [global::TUnit.Core.Arguments("r++", true)]
        [global::TUnit.Core.Arguments("rt", true)]
        [global::TUnit.Core.Arguments("r b", true)]
        [global::TUnit.Core.Arguments("rbb", true)]
        [global::TUnit.Core.Arguments("x", false)]
        [global::TUnit.Core.Arguments("", false)]
        [global::TUnit.Core.Arguments("R", false)]
        public async Task LegacyModesOnlyValidateTheStarterCharacter(string mode, bool expected)
        {
            bool parsed = LuaFileOpenMode.TryParse(mode, LuaFileOpenModeGrammar.Legacy51, out _);

            await Assert.That(parsed).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments("r", true)]
        [global::TUnit.Core.Arguments("r+", true)]
        [global::TUnit.Core.Arguments("w", true)]
        [global::TUnit.Core.Arguments("w+", true)]
        [global::TUnit.Core.Arguments("a", true)]
        [global::TUnit.Core.Arguments("a+", true)]
        [global::TUnit.Core.Arguments("rb", true)]
        [global::TUnit.Core.Arguments("r+b", true)]
        [global::TUnit.Core.Arguments("rbb", false)]
        [global::TUnit.Core.Arguments("r+bb", false)]
        [global::TUnit.Core.Arguments("wb", true)]
        [global::TUnit.Core.Arguments("wb+", false)]
        [global::TUnit.Core.Arguments("rw", false)]
        [global::TUnit.Core.Arguments("rb+", false)]
        [global::TUnit.Core.Arguments("r++", false)]
        [global::TUnit.Core.Arguments("rt", false)]
        [global::TUnit.Core.Arguments("r b", false)]
        [global::TUnit.Core.Arguments("R", false)]
        [global::TUnit.Core.Arguments("x", false)]
        [global::TUnit.Core.Arguments("", false)]
        public async Task Lua52ModesUseSingleBinaryModifierGrammar(string mode, bool expected)
        {
            bool parsed = LuaFileOpenMode.TryParse(mode, LuaFileOpenModeGrammar.Lua52, out _);

            await Assert.That(parsed).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments("r", true)]
        [global::TUnit.Core.Arguments("r+", true)]
        [global::TUnit.Core.Arguments("w", true)]
        [global::TUnit.Core.Arguments("w+", true)]
        [global::TUnit.Core.Arguments("a", true)]
        [global::TUnit.Core.Arguments("a+", true)]
        [global::TUnit.Core.Arguments("rb", true)]
        [global::TUnit.Core.Arguments("r+b", true)]
        [global::TUnit.Core.Arguments("rbb", true)]
        [global::TUnit.Core.Arguments("r+bb", true)]
        [global::TUnit.Core.Arguments("rbb+", false)]
        [global::TUnit.Core.Arguments("wb", true)]
        [global::TUnit.Core.Arguments("wb+", false)]
        [global::TUnit.Core.Arguments("rw", false)]
        [global::TUnit.Core.Arguments("rb+", false)]
        [global::TUnit.Core.Arguments("r++", false)]
        [global::TUnit.Core.Arguments("rt", false)]
        [global::TUnit.Core.Arguments("r b", false)]
        [global::TUnit.Core.Arguments("R", false)]
        [global::TUnit.Core.Arguments("x", false)]
        [global::TUnit.Core.Arguments("", false)]
        public async Task Lua53PlusModesAllowRepeatedBinaryModifiers(string mode, bool expected)
        {
            bool parsed = LuaFileOpenMode.TryParse(mode, LuaFileOpenModeGrammar.Lua53Plus, out _);

            await Assert.That(parsed).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task EmbeddedNulTruncatesModeLikeCString()
        {
            await Assert
                .That(
                    LuaFileOpenMode.TryParse(
                        "r\0+",
                        LuaFileOpenModeGrammar.Legacy51,
                        out LuaFileOpenMode legacy
                    )
                )
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(legacy.CanWrite).IsFalse().ConfigureAwait(false);

            await Assert
                .That(
                    LuaFileOpenMode.TryParse(
                        "r\0x",
                        LuaFileOpenModeGrammar.Lua52,
                        out LuaFileOpenMode strict
                    )
                )
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(strict.IsBinary).IsFalse().ConfigureAwait(false);

            await Assert
                .That(
                    LuaFileOpenMode.TryParse(
                        "r\0b",
                        LuaFileOpenModeGrammar.Lua53Plus,
                        out LuaFileOpenMode binary
                    )
                )
                .IsTrue()
                .ConfigureAwait(false);
            await Assert.That(binary.IsBinary).IsFalse().ConfigureAwait(false);

            await Assert
                .That(LuaFileOpenMode.TryParse("\0r", LuaFileOpenModeGrammar.Legacy51, out _))
                .IsFalse()
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task AppendFileStreamWritesNonSeekableStreamsWithoutSeeking()
        {
            using NonSeekableWriteStream inner = new();
            using AppendFileStream append = new(inner);
            byte[] payload = Encoding.UTF8.GetBytes("hello");

            await append.WriteAsync(payload.AsMemory()).ConfigureAwait(false);
            append.WriteByte((byte)'!');
            byte[] written = inner.ToArray();

            await Assert
                .That(Encoding.UTF8.GetString(written))
                .IsEqualTo("hello!")
                .ConfigureAwait(false);
        }

        private static Script CreateScript(LuaCompatibilityVersion version)
        {
            ScriptOptions options = new(Script.DefaultOptions) { CompatibilityVersion = version };
            Script script = new(CoreModulePresets.Complete, options);
            script.Options.DebugPrint = _ => { };
            return script;
        }

        private sealed class NonSeekableWriteStream : Stream
        {
            private readonly MemoryStream _inner = new();

            public override bool CanRead => false;

            public override bool CanSeek => false;

            public override bool CanWrite => true;

            public override long Length => throw new NotSupportedException();

            public override long Position
            {
                get => throw new NotSupportedException();
                set => throw new NotSupportedException();
            }

            public byte[] ToArray()
            {
                return _inner.ToArray();
            }

            public override void Flush()
            {
                _inner.Flush();
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                throw new NotSupportedException();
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
                _inner.Write(buffer, offset, count);
            }

            public override void Write(ReadOnlySpan<byte> buffer)
            {
                _inner.Write(buffer);
            }

            public override void WriteByte(byte value)
            {
                _inner.WriteByte(value);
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
