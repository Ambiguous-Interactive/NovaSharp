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
}
-- A failed number keeps a lone sign consumed. Lua 5.1 and 5.2 read numbers with fscanf, and
-- BSD libc pushes the sign back, so there only NovaSharp's glibc result is checked.
exact = show(f:read('*n')) .. ' ' .. show(f:read('*l'))
out[#out + 1] = (_VERSION == 'Lua 5.1' or _VERSION == 'Lua 5.2') and 'fscanf' or exact
out[#out + 1] = show(f:read('*l', 10, 0))
out[#out + 1] = show(f:read(0))
out[#out + 1] = show(f:read('*a', '*a'))
f:close()
local summary = table.concat(out, ' ')
print(summary)
return summary
"
                )
                .String;
            LuaValue exactValue = script.Globals.Get("exact");
            string exact = exactValue.IsNil ? "nil" : exactValue.String;

            // A failed number keeps what it consumed: the space before 'abc' and the lone '+'.
            string expected = LuaVersionDefaults.Resolve(version) switch
            {
                LuaCompatibilityVersion.Lua51 or LuaCompatibilityVersion.Lua52 =>
                    "2,12,nil 1,abc fscanf 2,last,nil 1,nil 2,,",
                _ => "2,12,nil 1,abc 1,nil 1, 2,last,nil 1,nil 2,,",
            };
            string expectedExact = "1,nil 1,";
            await Assert.That(summary).IsEqualTo(expected).ConfigureAwait(false);
            await Assert.That(exact).IsEqualTo(expectedExact).ConfigureAwait(false);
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
-- Reading to the end closes the file io.lines opened, so the file can be removed on Windows.
local function countAndDrain(iterator, ...)
  for _ in iterator do
  end
  return select('#', ...) + 1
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
out[#out + 1] = countAndDrain(io.lines(name))
out[#out + 1] = tostring(os.remove(name))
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
                    "function;1;FILE* expected, got nil;file;string;string;0;file is already closed;1;true",
                LuaCompatibilityVersion.Lua52 or LuaCompatibilityVersion.Lua53 =>
                    "function;1;number;number;0;file;number;number;0;file is already closed;1;true",
                _ =>
                    "function;1;number;number;0;file;number;number;0;file is already closed;4;true",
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
local handle, iterator
local function owned()
  local it, state, control, closing = io.lines(name)
  handle, iterator = closing, it
  return it, state, control, closing
end
for line in owned() do
  out[#out + 1] = line
  break
end
out[#out + 1] = handle and io.type(handle) or 'no handle'
-- Before 5.4 the break leaves the file open; reading to the end closes it, so the file can
-- be removed on Windows.
if not handle then
  for _ in iterator do
  end
end
out[#out + 1] = tostring(os.remove(name))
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
                LuaCompatibilityVersion.Lua51 => "1;file;true:2;file;3;1;no handle;true",
                LuaCompatibilityVersion.Lua52 or LuaCompatibilityVersion.Lua53 =>
                    "1;file;false:invalid format;file;2;1;no handle;true",
                _ => "1;file;false:invalid format;file;2;1;closed file;true",
            };
            await Assert.That(summary).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ReadNumbersStopWhereReadNumberStops(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            string summary = script
                .DoString(
                    @"
local function open(text)
  local f = io.tmpfile()
  f:write(text)
  f:seek('set')
  return f
end
local out = {}
local f = open('0x1p1f')
-- Lua 5.1 and 5.2 read hex numerals only where the C library's fscanf does, so there only
-- NovaSharp's glibc result is checked.
exact = tostring(f:read('*n')) .. '+' .. f:read('*a')
out[#out + 1] = (_VERSION == 'Lua 5.1' or _VERSION == 'Lua 5.2') and 'fscanf' or exact
f:close()
f = open('\160' .. '5 \t\v\f\r\n7')
out[#out + 1] = tostring(f:read('*n')) .. '/' .. tostring(f:read('*n'))
f:close()
f = open(string.rep('1', 200) .. ' ' .. string.rep('2', 201) .. 'x')
local first = f:read('*n')
out[#out + 1] = (first and 'ok' or 'nil') .. '/' .. tostring(f:read('*n')) .. '/' .. #f:read('*a')
f:close()
local summary = table.concat(out, ';')
print(summary)
return summary
"
                )
                .String;
            LuaValue exactValue = script.Globals.Get("exact");
            string exact = exactValue.IsNil ? "nil" : exactValue.String;

            // A hex exponent takes decimal digits, only C whitespace precedes a numeral, and from Lua 5.3 a
            // numeral longer than 200 characters fails and leaves the rest unread.
            string expected = LuaVersionDefaults.Resolve(version) switch
            {
                LuaCompatibilityVersion.Lua51 or LuaCompatibilityVersion.Lua52 =>
                    "fscanf;nil/nil;ok/2.2222222222222e+200/1",
                _ => "2.0+f;nil/nil;ok/nil/2",
            };
            string expectedExact = LuaVersionDefaults.Resolve(version) switch
            {
                LuaCompatibilityVersion.Lua51 or LuaCompatibilityVersion.Lua52 => "2+f",
                _ => "2.0+f",
            };
            await Assert.That(summary).IsEqualTo(expected).ConfigureAwait(false);
            await Assert.That(exact).IsEqualTo(expectedExact).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ReadAndSeekArgumentsFollowTheVersion(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            string summary = script
                .DoString(
                    @"
local function message(err)
  return string.match(tostring(err), '%(([^()]*)%)$') or (string.gsub(tostring(err), '^.*: ', ''))
end
local function try(...)
  local ok, value = pcall(...)
  return ok and tostring(value) or 'error:' .. message(value)
end
local f = io.tmpfile()
f:write('abcdef')
f:seek('set')
local out = {
  try(f.read, f, {}),
  try(f.read, f, true),
  try(f.read, f, 2.7),
  try(f.read, f, -0.7),
  try(f.read, f, -1),
  try(f.seek, f, 'set', 1.5),
  try(f.seek, f, 'set', 2),
  try(f.setvbuf, f, 'no', 'x'),
  try(f.setvbuf, f, 'no', 1.5),
  -- Numeral strings convert as lua_tonumber does, hexadecimal and padded ones included.
  try(f.seek, f, 'set', '0x2'),
  try(f.seek, f, 'cur', ' 1 '),
  try(f.setvbuf, f, 'no', '0x10'),
  -- Other strings fail even where .NET would parse them, as lua_tonumber rejects them.
  try(f.seek, f, 'set', '1,0'),
  try(f.seek, f, 'set', '(1)'),
  try(f.setvbuf, f, 'no', '1-'),
}
f:close()
local summary = table.concat(out, ';')
print(summary)
return summary
"
                )
                .String;

            // Lua 5.1 and 5.2 call any non-string format an invalid option and truncate float counts; a
            // negative count raises the allocator's error from 5.2; seek offsets must be integers from 5.2.
            string expected = LuaVersionDefaults.Resolve(version) switch
            {
                LuaCompatibilityVersion.Lua51 =>
                    "error:invalid option;error:invalid option;ab;;cdef;1;2;error:number expected, got string;true;2;3;true;error:number expected, got string;error:number expected, got string;error:number expected, got string",
                LuaCompatibilityVersion.Lua52 =>
                    "error:invalid option;error:invalid option;ab;;error:block too big;error:not an integer in proper range;2;error:number expected, got string;true;2;3;true;error:number expected, got string;error:number expected, got string;error:number expected, got string",
                LuaCompatibilityVersion.Lua53 =>
                    "error:string expected, got table;error:string expected, got boolean;error:number has no integer representation;error:number has no integer representation;error:not enough memory for buffer allocation;error:number has no integer representation;2;error:number expected, got string;error:number has no integer representation;2;3;true;error:number expected, got string;error:number expected, got string;error:number expected, got string",
                LuaCompatibilityVersion.Lua54 =>
                    "error:string expected, got table;error:string expected, got boolean;error:number has no integer representation;error:number has no integer representation;error:not enough memory;error:number has no integer representation;2;error:number expected, got string;error:number has no integer representation;2;3;true;error:number expected, got string;error:number expected, got string;error:number expected, got string",
                _ =>
                    "error:string expected, got table;error:string expected, got boolean;error:number has no integer representation;error:number has no integer representation;error:resulting string too large;error:number has no integer representation;2;error:number expected, got string;error:number has no integer representation;2;3;true;error:number expected, got string;error:number expected, got string;error:number expected, got string",
            };
            await Assert.That(summary).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task FilesThatCannotBeReadReportErrors(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            string summary = script
                .DoString(
                    @"
local function message(err)
  return string.match(tostring(err), '%(([^()]*)%)$') or (string.gsub(tostring(err), '^.*: ', ''))
end
-- The message and number of a failed read come from the C library (MSVC's leaves errno
-- unset), so the comparison checks the result's shape and exact keeps NovaSharp's values.
local shapes, details = {}, {}
local function try(...)
  local ok, a, b, c = pcall(...)
  if not ok then
    shapes[#shapes + 1] = 'error'
    details[#details + 1] = 'error:' .. message(a)
  else
    shapes[#shapes + 1] = type(a) .. '|' .. type(b) .. '|' .. type(c)
    details[#details + 1] = tostring(a) .. '|' .. tostring(b) .. '|' .. tostring(c)
  end
end
local name = os.tmpname()
local w = assert(io.open(name, 'w'))
try(w.read, w, '*a')
try(w.read, w, 5)
try(w.read, w, 0)
try(w.read, w, '*l')
try(w.read, w)
try(w:lines())
-- Reading everything succeeds, so the formats after it are still checked.
local _, bad = pcall(w.read, w, '*a', 'x')
bad = (string.gsub(tostring(bad), ""to '[^']*'"", ""to 'F'""))
shapes[#shapes + 1] = bad
details[#details + 1] = bad
-- Lua 5.1 and 5.2 read numbers with fscanf, which glibc fails without setting the error flag,
-- so these return only nil and the 5.2 line iterator just ends.
local legacy = #shapes
try(w.read, w, '*n')
try(w.read, w, '*n', '*l')
try(w.read, w, '*a', '*n')
try(function()
  local n = 0
  for _ in w:lines('*n') do
    n = n + 1
  end
  return n
end)
if _VERSION == 'Lua 5.1' or _VERSION == 'Lua 5.2' then
  for i = legacy + 1, #shapes do
    shapes[i] = 'fscanf'
  end
end
w:close()
os.remove(name)
local _, missing = pcall(io.lines, name)
shapes[#shapes + 1] = (string.gsub(message(missing), (string.gsub(name, '%p', '%%%0')), 'NAME'))
exact = table.concat(details, ';')
local summary = table.concat(shapes, ';')
print(summary)
return summary
"
                )
                .String;
            LuaValue exactValue = script.Globals.Get("exact");
            string exact = exactValue.IsNil ? "nil" : exactValue.String;

            // Reading a file opened for writing fails with the error number, and its line iterator raises the
            // message; io.lines reports a file it cannot open as each version does. Reading
            // everything still succeeds, so later formats are checked. The exact results are glibc's:
            // its 5.1/5.2 fscanf fails a number without setting the error flag.
            string expected = LuaVersionDefaults.Resolve(version) switch
            {
                LuaCompatibilityVersion.Lua51 =>
                    "nil|string|number;nil|string|number;nil|string|number;nil|string|number;nil|string|number;error;bad argument #3 to 'F' (invalid option);fscanf;fscanf;fscanf;fscanf;NAME: No such file or directory",
                LuaCompatibilityVersion.Lua52 =>
                    "nil|string|number;nil|string|number;nil|string|number;nil|string|number;nil|string|number;error;bad argument #3 to 'F' (invalid option);fscanf;fscanf;fscanf;fscanf;No such file or directory",
                _ =>
                    "nil|string|number;nil|string|number;nil|string|number;nil|string|number;nil|string|number;error;bad argument #3 to 'F' (invalid format);nil|string|number;nil|string|number;nil|string|number;error;No such file or directory",
            };
            string expectedExact = LuaVersionDefaults.Resolve(version) switch
            {
                LuaCompatibilityVersion.Lua51 =>
                    "nil|Bad file descriptor|9;nil|Bad file descriptor|9;nil|Bad file descriptor|9;nil|Bad file descriptor|9;nil|Bad file descriptor|9;error:Bad file descriptor;bad argument #3 to 'F' (invalid option);nil|nil|nil;nil|nil|nil;nil|Bad file descriptor|9;error:Bad file descriptor",
                LuaCompatibilityVersion.Lua52 =>
                    "nil|Bad file descriptor|9;nil|Bad file descriptor|9;nil|Bad file descriptor|9;nil|Bad file descriptor|9;nil|Bad file descriptor|9;error:Bad file descriptor;bad argument #3 to 'F' (invalid option);nil|nil|nil;nil|nil|nil;nil|Bad file descriptor|9;0|nil|nil",
                _ =>
                    "nil|Bad file descriptor|9;nil|Bad file descriptor|9;nil|Bad file descriptor|9;nil|Bad file descriptor|9;nil|Bad file descriptor|9;error:Bad file descriptor;bad argument #3 to 'F' (invalid format);nil|Bad file descriptor|9;nil|Bad file descriptor|9;nil|Bad file descriptor|9;error:Bad file descriptor",
            };
            await Assert.That(summary).IsEqualTo(expected).ConfigureAwait(false);
            await Assert.That(exact).IsEqualTo(expectedExact).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task LinesLimitFormatsAndMethodsNameABadSelf(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            string summary = script
                .DoString(
                    @"
local unpack = table.unpack or unpack
local f = io.tmpfile()
local out = {}
local function count(n, method)
  local formats = {}
  for i = 1, n do formats[i] = '*l' end
  local ok, err
  if method then
    ok, err = pcall(function() return f:lines(unpack(formats)) end)
  else
    ok, err = pcall(f.lines, f, unpack(formats))
  end
  return ok and 'ok' or (string.match(tostring(err), 'bad argument #%d+') .. ' ' .. string.match(tostring(err), '%(([^()]*)%)$'))
end
for _, n in ipairs({ 17, 18, 250, 251 }) do
  out[#out + 1] = n .. '=' .. count(n, false) .. '/' .. count(n, true)
end
local ok, err = pcall(function() local o = { read = f.read } return o:read() end)
out[#out + 1] = string.match(tostring(err), ""calling '%w+' on bad self %b()"")
ok, err = pcall(function() local o = { seek = f.seek } return o.seek(o) end)
out[#out + 1] = string.match(tostring(err), ""bad argument #%d+ to '%w+' %b()"") or tostring(err)
f:close()
local summary = table.concat(out, ';')
print(summary)
return summary
"
                )
                .String;

            // Lua 5.2 allows 17 line formats and 5.3 allows 250, naming one argument less for a method
            // call; a method called on another value reports a bad self.
            string expected = LuaVersionDefaults.Resolve(version) switch
            {
                LuaCompatibilityVersion.Lua51 =>
                    "17=ok/ok;18=ok/ok;250=ok/ok;251=ok/ok;calling 'read' on bad self (FILE* expected, got table);bad argument #1 to 'seek' (FILE* expected, got table)",
                LuaCompatibilityVersion.Lua52 =>
                    "17=ok/ok;18=bad argument #17 too many options/bad argument #16 too many options;250=bad argument #17 too many options/bad argument #16 too many options;251=bad argument #17 too many options/bad argument #16 too many options;calling 'read' on bad self (FILE* expected, got table);bad argument #1 to 'seek' (FILE* expected, got table)",
                _ =>
                    "17=ok/ok;18=ok/ok;250=ok/ok;251=bad argument #252 too many arguments/bad argument #251 too many arguments;calling 'read' on bad self (FILE* expected, got table);bad argument #1 to 'seek' (FILE* expected, got table)",
            };
            await Assert.That(summary).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ReadCountErrorsFollowEachAllocator(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            string summary = script
                .DoString(
                    @"
local f = io.tmpfile()
f:write('abc')
local legacy = _VERSION == 'Lua 5.1' or _VERSION == 'Lua 5.2'
local out = {}
local function attempt(n)
  f:seek('set')
  local ok, err = pcall(function() return f:read(n) end)
  if ok then
    return 'ok:' .. tostring(err)
  end
  err = tostring(err)
  local positioned = string.find(err, ':%(?%d') ~= nil
  return tostring(positioned) .. ':' .. (string.match(err, '%(([^()]*)%)$') or string.gsub(err, '^.*:%(?[%d,%-]+%)?: ', ''))
end
-- Lua 5.2 and later allocate a count's whole buffer before reading. No 64-bit Linux, Windows, or
-- macOS process can allocate 2^52 bytes or more, so those counts fail on every platform.
local counts = { -1, -42, -43, 0 / 0, 1 / 0, 2 ^ 52, 2 ^ 62, math.maxinteger or 2 ^ 53, (math.maxinteger or 2 ^ 53) - 1 }
for _, n in ipairs(counts) do
  local result = attempt(n)
  -- Lua 5.1 and 5.2 convert NaN to an integer as the CPU does (the smallest integer on x86-64,
  -- zero on ARM64), so there only NovaSharp's x86-64 result is checked.
  if n ~= n and legacy then
    exact = result
    result = 'cpu'
  end
  out[#out + 1] = result
end
-- Whether reference Lua can allocate less than the 2^47-byte address space depends on the
-- machine's memory and overcommit policy, so only NovaSharp's boundary is checked.
boundary = attempt(2 ^ 47 - 1) .. ';' .. attempt(2 ^ 47)
f:close()
local summary = table.concat(out, ';')
print(summary)
return summary
"
                )
                .String;
            LuaValue exactValue = script.Globals.Get("exact");
            string exact = exactValue.IsNil ? "nil" : exactValue.String;
            string boundary = script.Globals.Get("boundary").String;

            // Lua 5.1 reads in chunks, so any count reads to the end. 5.2 reports a request
            // within 42 bytes of SIZE_MAX as too big and anything else as out of memory; 5.3
            // raises its allocator error with a position, and 5.2 and 5.4 without one. 5.5
            // rejects a size of LUA_MAXINTEGER or more with a position before allocating, and
            // reports a failed allocation without one.
            string expected = LuaVersionDefaults.Resolve(version) switch
            {
                LuaCompatibilityVersion.Lua51 =>
                    "ok:abc;ok:abc;ok:abc;cpu;ok:abc;ok:abc;ok:abc;ok:abc;ok:abc",
                LuaCompatibilityVersion.Lua52 =>
                    "false:memory allocation error: block too big;false:memory allocation error: block too big;false:not enough memory;cpu;false:not enough memory;false:not enough memory;false:not enough memory;false:not enough memory;false:not enough memory",
                LuaCompatibilityVersion.Lua53 =>
                    "true:not enough memory for buffer allocation;true:not enough memory for buffer allocation;true:not enough memory for buffer allocation;true:number has no integer representation;true:number has no integer representation;true:not enough memory for buffer allocation;true:not enough memory for buffer allocation;true:not enough memory for buffer allocation;true:not enough memory for buffer allocation",
                LuaCompatibilityVersion.Lua54 =>
                    "false:not enough memory;false:not enough memory;false:not enough memory;true:number has no integer representation;true:number has no integer representation;false:not enough memory;false:not enough memory;false:not enough memory;false:not enough memory",
                _ =>
                    "true:resulting string too large;true:resulting string too large;true:resulting string too large;true:number has no integer representation;true:number has no integer representation;false:not enough memory;false:not enough memory;true:resulting string too large;false:not enough memory",
            };
            string expectedExact = LuaVersionDefaults.Resolve(version) switch
            {
                LuaCompatibilityVersion.Lua51 => "ok:abc",
                LuaCompatibilityVersion.Lua52 => "false:not enough memory",
                _ => "nil",
            };

            // NovaSharp fails only the counts that no 64-bit platform can allocate.
            string expectedBoundary = LuaVersionDefaults.Resolve(version) switch
            {
                LuaCompatibilityVersion.Lua51 => "ok:abc;ok:abc",
                LuaCompatibilityVersion.Lua52 => "ok:abc;false:not enough memory",
                LuaCompatibilityVersion.Lua53 =>
                    "ok:abc;true:not enough memory for buffer allocation",
                _ => "ok:abc;false:not enough memory",
            };
            await Assert.That(summary).IsEqualTo(expected).ConfigureAwait(false);
            await Assert.That(exact).IsEqualTo(expectedExact).ConfigureAwait(false);
            await Assert.That(boundary).IsEqualTo(expectedBoundary).ConfigureAwait(false);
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
