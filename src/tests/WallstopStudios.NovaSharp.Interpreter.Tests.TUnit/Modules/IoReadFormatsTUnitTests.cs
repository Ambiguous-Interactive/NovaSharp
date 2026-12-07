namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Modules
{
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.Scopes;

    /// <summary>
    /// Pins <c>file:read</c>, <c>io.read</c>, <c>file:lines</c>, and <c>io.lines</c> to reference
    /// Lua's <c>g_read</c> and <c>io_readline</c>. Each script prints the summary it returns, so
    /// its extracted fixture compares the same text against the reference interpreters; the
    /// expected summaries are their output.
    /// </summary>
    [ScriptGlobalOptionsIsolation]
    internal sealed class IoReadFormatsTUnitTests
    {
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ReadFormatSpellingsFollowTheLuaVersion(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            string summary = script
                .DoString(
                    @"
local f = io.tmpfile()
f:write('7\nline\nrest')
local out = {}
for _, format in ipairs({ '*n', 'n', '*l', 'l', '*L', 'L', '*a', 'a', '*line', '*x', 'x', '' }) do
  f:seek('set')
  local ok, value = pcall(f.read, f, format)
  local shown = ok and string.gsub(tostring(value), '\n', '|') or string.match(tostring(value), '%((.-)%)$')
  out[#out + 1] = format .. '=' .. shown
end
f:close()
local summary = table.concat(out, ' ')
print(summary)
return summary
"
                )
                .String;

            string expected = LuaVersionDefaults.Resolve(version) switch
            {
                LuaCompatibilityVersion.Lua51 =>
                    "*n=7 n=invalid option *l=7 l=invalid option *L=invalid format L=invalid option *a=7|line|rest a=invalid option *line=7 *x=invalid format x=invalid option =invalid option",
                LuaCompatibilityVersion.Lua52 =>
                    "*n=7 n=invalid option *l=7 l=invalid option *L=7| L=invalid option *a=7|line|rest a=invalid option *line=7 *x=invalid format x=invalid option =invalid option",
                _ =>
                    "*n=7 n=7 *l=7 l=7 *L=7| L=7| *a=7|line|rest a=7|line|rest *line=7 *x=invalid format x=invalid format =invalid format",
            };
            await Assert.That(summary).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ReadStopsAtTheFirstFormatThatFails(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            string summary = script
                .DoString(
                    @"
local function show(...)
  local parts = { select('#', ...) }
  for i = 1, select('#', ...) do
    parts[#parts + 1] = tostring((select(i, ...)))
  end
  return table.concat(parts, ',')
end
local f = io.tmpfile()
f:write('12 abc\n+\nlast')
f:seek('set')
local out = {
  show(f:read('*n', '*n', '*l')),
  show(f:read('*l')),
  show(f:read('*n')),
  show(f:read('*l')),
  show(f:read('*l', 10, 0)),
  show(f:read(0)),
  show(f:read('*a', '*a')),
}
f:close()
local summary = table.concat(out, ' ')
print(summary)
return summary
"
                )
                .String;

            // A failed number keeps what it consumed: the space before 'abc' and the lone '+'.
            await Assert
                .That(summary)
                .IsEqualTo("2,12,nil 1,abc 1,nil 1, 2,last,nil 1,nil 2,,")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task FileLinesReturnsOneLazyFunctionThatLeavesTheFileOpen(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScript(version);
            string summary = script
                .DoString(
                    @"
local function message(err)
  return (string.gsub(tostring(err), '^.*: ', ''))
end
local f = io.tmpfile()
f:write('10\n20 30\nthree\n')
f:seek('set')
local out = { type(f:lines()), select('#', f:lines()) }
local it = f:lines()
out[#out + 1] = it()
out[#out + 1] = f:read('*l')
out[#out + 1] = it()
out[#out + 1] = select('#', it())
out[#out + 1] = io.type(f)
f:seek('set')
local values = {}
for a, b in f:lines('*n', '*n') do
  values[#values + 1] = tostring(a) .. '/' .. tostring(b)
end
out[#out + 1] = table.concat(values, ' ')
f:close()
out[#out + 1] = message(select(2, pcall(it)))
out[#out + 1] = message(select(2, pcall(f.lines, f)))
local summary = table.concat(out, ';')
print(summary)
return summary
"
                )
                .String;

            // Lua 5.1 ignores the formats and reads lines.
            string formats =
                LuaVersionDefaults.Resolve(version) == LuaCompatibilityVersion.Lua51
                    ? "10/nil 20 30/nil three/nil"
                    : "10/20 30/nil";
            await Assert
                .That(summary)
                .IsEqualTo(
                    "function;1;10;20 30;three;0;file;"
                        + formats
                        + ";file is already closed;attempt to use a closed file"
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task IoLinesReadsTheDefaultInputOrANamedFileWithFormats(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScript(version);
            string summary = script
                .DoString(
                    @"
local function message(err)
  return string.match(tostring(err), '%((.-)%)$') or (string.gsub(tostring(err), '^.*: ', ''))
end
local name = os.tmpname()
local file = assert(io.open(name, 'w'))
file:write('4\n5\n')
file:close()
local out = {}
io.input(name)
out[#out + 1] = type(io.lines())
out[#out + 1] = select('#', io.lines())
local ok, default = pcall(io.lines, nil, '*n')
if ok then
  out[#out + 1] = type(default())
  out[#out + 1] = type(default())
  out[#out + 1] = select('#', default())
else
  out[#out + 1] = message(default)
end
out[#out + 1] = io.type(io.input())
io.input():close()
local owned = io.lines(name, '*n')
out[#out + 1] = type(owned())
out[#out + 1] = type(owned())
out[#out + 1] = select('#', owned())
out[#out + 1] = message(select(2, pcall(owned)))
out[#out + 1] = select('#', io.lines(name))
os.remove(name)
local summary = table.concat(out, ';')
print(summary)
return summary
"
                )
                .String;

            // Lua 5.1 treats an explicit nil name as a bad file and ignores formats; 5.4 adds
            // the file as io.lines's fourth result.
            string expected = LuaVersionDefaults.Resolve(version) switch
            {
                LuaCompatibilityVersion.Lua51 =>
                    "function;1;FILE* expected, got nil;file;string;string;0;file is already closed;1",
                LuaCompatibilityVersion.Lua52 or LuaCompatibilityVersion.Lua53 =>
                    "function;1;number;number;0;file;number;number;0;file is already closed;1",
                _ => "function;1;number;number;0;file;number;number;0;file is already closed;4",
            };
            await Assert.That(summary).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task LineIteratorsKeepBorrowedFilesOpenAndCloseOwnedFilesOnBreak(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScript(version);
            string summary = script
                .DoString(
                    @"
local function message(err)
  return string.match(tostring(err), '%((.-)%)$') or (string.gsub(tostring(err), '^.*: ', ''))
end
local name = os.tmpname()
local w = assert(io.open(name, 'w'))
w:write('1\n2\n3\n')
w:close()
local out = {}
local f = assert(io.open(name))
for line in f:lines() do
  out[#out + 1] = line
  break
end
out[#out + 1] = io.type(f)
local ok, err = pcall(f:lines('*z'))
out[#out + 1] = tostring(ok) .. ':' .. message(err)
out[#out + 1] = io.type(f)
out[#out + 1] = f:read('*l')
f:close()
local handle
local function owned()
  local it, state, control, closing = io.lines(name)
  handle = closing
  return it, state, control, closing
end
for line in owned() do
  out[#out + 1] = line
  break
end
out[#out + 1] = handle and io.type(handle) or 'no handle'
os.remove(name)
local summary = table.concat(out, ';')
print(summary)
return summary
"
                )
                .String;

            // A break or an error leaves a borrowed file open. Lua 5.4 returns an owned file as
            // the generic for's closing value, so a break closes it.
            string expected = LuaVersionDefaults.Resolve(version) switch
            {
                LuaCompatibilityVersion.Lua51 => "1;file;true:2;file;3;1;no handle",
                LuaCompatibilityVersion.Lua52 or LuaCompatibilityVersion.Lua53 =>
                    "1;file;false:invalid format;file;2;1;no handle",
                _ => "1;file;false:invalid format;file;2;1;closed file",
            };
            await Assert.That(summary).IsEqualTo(expected).ConfigureAwait(false);
        }

        private static Script CreateScript(LuaCompatibilityVersion version)
        {
            ScriptOptions options = new(Script.DefaultOptions) { CompatibilityVersion = version };
            Script script = new(CoreModulePresets.Complete, options);
            script.Options.DebugPrint = _ => { };
            return script;
        }
    }
}
