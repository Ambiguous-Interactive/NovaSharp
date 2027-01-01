namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Modules
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Text;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib.IO;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Infrastructure.IO;
    using WallstopStudios.NovaSharp.Interpreter.Interop;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Interpreter.Platforms;
    using WallstopStudios.NovaSharp.Interpreter.Tests;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.Scopes;

    [ScriptGlobalOptionsIsolation]
    internal sealed class IoModuleTUnitTests
    {
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RegisteredIoCallbacksUseArgumentViews(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            Table ioTable = script.Globals.Get("io").Table;
            string[] callbackNames =
            {
                "close",
                "flush",
                "input",
                "output",
                "lines",
                "open",
                "type",
                "read",
                "write",
                "tmpfile",
                "popen",
            };

            for (int i = 0; i < callbackNames.Length; i++)
            {
                string callbackName = callbackNames[i];
                CallbackFunction callback = ioTable.Get(callbackName).Callback;
                await Assert
                    .That(callback.HasArgumentViewCallback)
                    .IsTrue()
                    .Because($"io.{callbackName} should use stack-only arguments")
                    .ConfigureAwait(false);
            }

            CallbackFunction indexCallback = ioTable.MetaTable.Get(Metamethods.Index).Callback;
            await Assert
                .That(indexCallback.HasArgumentViewCallback)
                .IsTrue()
                .Because("the io table index callback should use stack-only arguments")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RegisteredFileCallbacksUseArgumentViews(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            LuaValue fileCallbacks = script.DoString(
                @"
return io.stderr.close,
       io.stderr.flush,
       io.stderr.lines,
       io.stderr.read,
       io.stderr.seek,
       io.stderr.setvbuf,
       io.stderr.write
"
            );
            string[] fileCallbackNames =
            {
                "close",
                "flush",
                "lines",
                "read",
                "seek",
                "setvbuf",
                "write",
            };

            for (int i = 0; i < fileCallbackNames.Length; i++)
            {
                string callbackName = fileCallbackNames[i];
                CallbackFunction callback = fileCallbacks.Tuple[i].Callback;
                await Assert
                    .That(callback.HasArgumentViewCallback)
                    .IsTrue()
                    .Because($"file:{callbackName} should use stack-only arguments")
                    .ConfigureAwait(false);
            }
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task IoIteratorsUseArgumentViews(LuaCompatibilityVersion version)
        {
            using MemoryStream stdin = new(
                Encoding.UTF8.GetBytes("default input\n"),
                writable: false
            );
            ScriptOptions options = new(Script.DefaultOptions)
            {
                CompatibilityVersion = version,
                Stdin = stdin,
            };
            Script script = new(CoreModulePresets.Complete, options);
            LuaValue iterators = script.DoString(
                @"
local file = assert(io.tmpfile())
file:write('first\nsecond\n')
file:seek('set', 0)
local file_iterator = file:lines()
file:close()

local path = os.tmpname()
local output = assert(io.open(path, 'w'))
output:write('path input\n')
output:close()
local path_iterator = io.lines(path)
assert(path_iterator() == 'path input')
assert(path_iterator() == nil)
os.remove(path)

local default_iterator = io.lines()
return file_iterator, path_iterator, default_iterator
"
            );
            string[] iteratorNames = { "file:lines", "io.lines(path)", "io.lines()" };

            for (int i = 0; i < iteratorNames.Length; i++)
            {
                LuaValue iteratorCallback = iterators.Tuple[i];
                if (iteratorCallback.Type == DataType.UserData)
                {
                    UserData userData = iteratorCallback.UserData;
                    bool found = userData.Descriptor.TryMetaIndex(
                        script,
                        userData.Object,
                        Metamethods.Call,
                        out iteratorCallback
                    );
                    await Assert
                        .That(found)
                        .IsTrue()
                        .Because($"{iteratorNames[i]} should return a callable iterator")
                        .ConfigureAwait(false);
                }

                await Assert.That(iteratorCallback.Type).IsEqualTo(DataType.ClrFunction);
                await Assert
                    .That(iteratorCallback.Callback.HasArgumentViewCallback)
                    .IsTrue()
                    .Because($"{iteratorNames[i]} should use stack-only iterator arguments")
                    .ConfigureAwait(false);
            }
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task FilesThatCannotBeWrittenReportErrors(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            string summary = script
                .DoString(
                    @"
-- os.tmpname creates the file only on POSIX builds.
local name = os.tmpname()
assert(io.open(name, 'w')):close()
local r = assert(io.open(name, 'r'))
local function try(file, ...)
  local t = { pcall(file.write, file, ...) }
  if not t[1] then
    return 'error:' .. string.match(tostring(t[2]), 'bad argument #%d+')
  end
  return (rawequal(t[2], file) and 'file' or tostring(t[2])) .. '|' .. tostring(t[3]) .. '|' .. tostring(t[4])
end
local out = {
  try(r, 'a', {}),
  try(r, {}, 'a'),
  try(r, '', {}),
  try(r, 1, {}),
  try(r, ''),
  try(r),
  try(io.stdin, 'x'),
  r:read('*a'),
}
r:close()
os.remove(name)
local _, missing = io.open('/nonexistent-directory-for-novasharp/x.txt')
out[#out + 1] = missing
local summary = table.concat(out, ';')
print(summary)
return summary
"
                )
                .String;

            // A file not opened for writing fails each non-empty write with the error number
            // after checking the remaining arguments, except Lua 5.5, which stops at the first
            // failure; io.open reports a missing directory as a missing file.
            string expected = LuaVersionDefaults.Resolve(version) switch
            {
                LuaCompatibilityVersion.Lua51 =>
                    "error:bad argument #3;error:bad argument #2;error:bad argument #3;error:bad argument #3;true|nil|nil;true|nil|nil;nil|Bad file descriptor|9;;/nonexistent-directory-for-novasharp/x.txt: No such file or directory",
                LuaCompatibilityVersion.Lua52
                or LuaCompatibilityVersion.Lua53
                or LuaCompatibilityVersion.Lua54 =>
                    "error:bad argument #3;error:bad argument #2;error:bad argument #3;error:bad argument #3;file|nil|nil;file|nil|nil;nil|Bad file descriptor|9;;/nonexistent-directory-for-novasharp/x.txt: No such file or directory",
                _ =>
                    "nil|Bad file descriptor|9;error:bad argument #2;error:bad argument #3;nil|Bad file descriptor|9;file|nil|nil;file|nil|nil;nil|Bad file descriptor|9;;/nonexistent-directory-for-novasharp/x.txt: No such file or directory",
            };
            await Assert.That(summary).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task DefaultFilesReportFilesTheyCannotOpenOrWrite(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            string summary = script
                .DoString(
                    @"
local path = '/nonexistent-directory-for-novasharp/missing.txt'
-- io.output creates or truncates its file, so fail rather than touch a real one.
assert(not io.open(path), 'the reserved test path exists: ' .. path)
local function detail(...)
  local ok, err = pcall(...)
  if ok then
    return 'ok'
  end
  err = string.gsub(tostring(err), '^.*:%(?[%d,%-]+%)?: ', '')
  err = string.gsub(err, ""to '[^']*'"", ""to 'F'"")
  return (string.gsub(err, (string.gsub(path, '%p', '%%%0')), 'PATH'))
end
local function pack(...)
  return { n = select('#', ...), ... }
end
local out = { detail(io.input, path), detail(io.output, path) }
-- os.tmpname creates the file only on POSIX builds.
local name = os.tmpname()
assert(io.open(name, 'w')):close()
local r = assert(io.open(name, 'r'))
local method = pack(r:write('a'))
local empty = select('#', r:write())
io.output(r)
local module = pack(io.write('', 'a'))
io.output(io.stdout)
r:close()
os.remove(name)
out[#out + 1] = tostring(empty)
out[#out + 1] = method.n .. ':' .. tostring(method[2]) .. ':' .. tostring(method[3]) .. ':' .. tostring(method[4])
out[#out + 1] = module.n .. ':' .. tostring(module[2]) .. ':' .. tostring(module[3]) .. ':' .. tostring(module[4])
local summary = table.concat(out, ';')
print(summary)
return summary
"
                )
                .String;

            // io.input and io.output raise the version's open error for a file they cannot open, and
            // a failed write returns the bytes written as a fourth value from Lua 5.5.
            string expected = LuaVersionDefaults.Resolve(version) switch
            {
                LuaCompatibilityVersion.Lua51 =>
                    "bad argument #1 to 'F' (PATH: No such file or directory);bad argument #1 to 'F' (PATH: No such file or directory);1;3:Bad file descriptor:9:nil;3:Bad file descriptor:9:nil",
                LuaCompatibilityVersion.Lua52
                or LuaCompatibilityVersion.Lua53
                or LuaCompatibilityVersion.Lua54 =>
                    "cannot open file 'PATH' (No such file or directory);cannot open file 'PATH' (No such file or directory);1;3:Bad file descriptor:9:nil;3:Bad file descriptor:9:nil",
                _ =>
                    "cannot open file 'PATH' (No such file or directory);cannot open file 'PATH' (No such file or directory);1;4:Bad file descriptor:9:0;4:Bad file descriptor:9:0",
            };
            await Assert.That(summary).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task DefaultFilesAcceptOnlyOpenFilesAndNames(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            string summary = script
                .DoString(
                    @"
local function try(f, ...)
  local ok, err = pcall(f, ...)
  return ok and 'ok' or (string.gsub(tostring(err), ""to '[^']*'"", ""to 'F'""))
end
local name = os.tmpname()
local closed = assert(io.open(name, 'w'))
closed:close()
os.remove(name)
local input, output = io.input(), io.output()
local out = {
  try(io.input, closed),
  try(io.output, closed),
  try(io.close, closed),
  try(io.input, {}),
  try(io.output, true),
  try(io.close, 1),
  try(io.close, nil),
  try(io.input, 1234567),
  try(io.input, 1.5),
  try(io.flush, {}),
  tostring(io.input() == input and io.output() == output),
}
local summary = table.concat(out, ';')
print(summary)
return summary
"
                )
                .String;

            // Reference tofile reports a closed file before anything else and names FILE* for other
            // values; io.close takes nil as a bad argument, and only a missing one means the
            // default output. Numeric names convert as tostring does, and io.flush ignores its
            // arguments. A failed call leaves the default files unchanged.
            string expected = LuaVersionDefaults.Resolve(version) switch
            {
                LuaCompatibilityVersion.Lua51 =>
                    "attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;bad argument #1 to 'F' (FILE* expected, got table);bad argument #1 to 'F' (FILE* expected, got boolean);bad argument #1 to 'F' (FILE* expected, got number);bad argument #1 to 'F' (FILE* expected, got nil);bad argument #1 to 'F' (1234567: No such file or directory);bad argument #1 to 'F' (1.5: No such file or directory);ok;true",
                _ =>
                    "attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;bad argument #1 to 'F' (FILE* expected, got table);bad argument #1 to 'F' (FILE* expected, got boolean);bad argument #1 to 'F' (FILE* expected, got number);bad argument #1 to 'F' (FILE* expected, got nil);cannot open file '1234567' (No such file or directory);cannot open file '1.5' (No such file or directory);ok;true",
            };
            await Assert.That(summary).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task DetachedFileMethodsTakeTheFileFromArgumentOne(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            LuaValue result = script.DoString(
                @"
local file = assert(io.tmpfile())
local write = file.write
local seek = file.seek
local read = file.read
local flush = file.flush
local close = file.close

local ok, unbound = pcall(write, 'alpha\n')
write(file, 'alpha\n')
assert(flush(file) == true)
assert(seek(file, 'set', 0) == 0)
local detached = read(file, '*l')
assert(seek(file, 'set', 0) == 0)
local colon = file:read('*l')
assert(close(file) == true)
print(detached, colon, ok, string.match(unbound, '%(([^()]*)%)$'))
return detached, colon, ok, unbound
"
            );

            await Assert.That(result.Tuple[0].String).IsEqualTo("alpha").ConfigureAwait(false);
            await Assert.That(result.Tuple[1].String).IsEqualTo("alpha").ConfigureAwait(false);
            await Assert.That(result.Tuple[2].Boolean).IsFalse().ConfigureAwait(false);
            await Assert
                .That(result.Tuple[3].String)
                .Contains("bad argument #1 to 'write' (FILE* expected, got string)")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task OpenReturnsNilTupleWhenFileDoesNotExist(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            using TempFileScope missingFileScope = TempFileScope.Create(extension: ".txt");
            string path = missingFileScope.EscapedPath;

            LuaValue result = script.DoString($"return io.open('{path}', 'r')");

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple);
            await Assert.That(result.Tuple[0].IsNil).IsTrue();
            await Assert.That(result.Tuple[1].String).Contains("No such file");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task OpenFileNameStopsAtEmbeddedNul(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            string summary = script
                .DoString(
                    @"
local base = os.tmpname()
os.remove(base)
local nulName = base .. '\0suffix\0tail'

local writer = io.open(nulName, 'wb')
local wrote = writer ~= nil
if writer then
  writer:write('embedded')
  writer:close()
end
local reader = io.open(base, 'rb')
local content = reader and reader:read('*a') or 'nil'
if reader then reader:close() end
os.remove(base)

local missing, err = io.open(nulName, 'rb')
local missingOk = missing == nil
local errTruncated = type(err) == 'string'
  and string.sub(err, 1, #base) == base
  and string.find(err, 'suffix', 1, true) == nil
  and string.find(err, '\0', 1, true) == nil
if missing then missing:close() end

local normal = os.tmpname()
os.remove(normal)
local normalWriter = assert(io.open(normal, 'wb'))
normalWriter:write('normal')
normalWriter:close()
local normalReader = assert(io.open(normal, 'rb'))
local normalContent = normalReader:read('*a')
normalReader:close()
os.remove(normal)

local lineWriter = assert(io.open(base, 'wb'))
lineWriter:write('line1\nline2\n')
lineWriter:close()
local okLines, iterator = pcall(io.lines, nulName)
local line1 = 'nil'
if okLines and iterator then
  line1 = iterator()
  while iterator() do end
end
local linesOk = okLines and line1 == 'line1'
os.remove(base)

local okMissingLines, linesErr = pcall(io.lines, nulName)
local linesMissing = (not okMissingLines)
  and type(linesErr) == 'string'
  and string.find(linesErr, base, 1, true) ~= nil
  and string.find(linesErr, 'suffix', 1, true) == nil
  and string.find(linesErr, '\0', 1, true) == nil

local okMissingInput, inputErr = pcall(io.input, nulName)
local inputMissing = (not okMissingInput)
  and type(inputErr) == 'string'
  and string.find(inputErr, base, 1, true) ~= nil
  and string.find(inputErr, 'suffix', 1, true) == nil
  and string.find(inputErr, '\0', 1, true) == nil

local sep = base:match('[/\\]')
local outputMissingBase = base .. '_missing_dir' .. sep .. 'out.txt'
local okMissingOutput, outputErr = pcall(io.output, outputMissingBase .. '\0suffix')
local outputMissing = (not okMissingOutput)
  and type(outputErr) == 'string'
  and string.find(outputErr, outputMissingBase, 1, true) ~= nil
  and string.find(outputErr, 'suffix', 1, true) == nil
  and string.find(outputErr, '\0', 1, true) == nil

local inputWriter = assert(io.open(base, 'wb'))
inputWriter:write('input-data\n')
inputWriter:close()
local oldInput = io.input()
local okInput, inputFile = pcall(io.input, nulName)
local inputIsFile = okInput and io.type(inputFile) == 'file'
if inputIsFile then inputFile:close() end
io.input(oldInput)
os.remove(base)

local oldOutput = io.output()
local okOutput, outputFile = pcall(io.output, nulName)
local outputIsFile = okOutput and io.type(outputFile) == 'file'
if outputIsFile then
  outputFile:write('out')
  outputFile:close()
end
io.output(oldOutput)
local outputReader = io.open(base, 'rb')
local outputContent = outputReader and outputReader:read('*a') or 'nil'
if outputReader then outputReader:close() end
os.remove(base)

local summary = table.concat({
  'write=' .. tostring(wrote) .. ':' .. tostring(content),
  'missing=' .. tostring(missingOk) .. ':' .. tostring(errTruncated),
  'normal=' .. tostring(normalContent),
  'lines=' .. tostring(linesOk) .. ':' .. tostring(line1),
  'linesmissing=' .. tostring(linesMissing),
  'inputmissing=' .. tostring(inputMissing),
  'outputmissing=' .. tostring(outputMissing),
  'input=' .. tostring(inputIsFile),
  'output=' .. tostring(outputIsFile) .. ':' .. tostring(outputContent),
}, '|')
print(summary)
return summary
"
                )
                .String;

            await Assert
                .That(summary)
                .IsEqualTo(
                    "write=true:embedded|missing=true:true|normal=normal|lines=true:line1|linesmissing=true|inputmissing=true|outputmissing=true|input=true|output=true:out"
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task OpenFilePassesNulTruncatedNameToPlatformAccessor(
            LuaCompatibilityVersion version
        )
        {
            RecordingPlatformAccessor accessor = new(Script.GlobalOptions.Platform);
            string path;
            string diskContents;

            using (ScriptPlatformScope platformScope = ScriptPlatformScope.Override(accessor))
            {
                Script script = CreateScriptWithVersion(version);
                LuaValue result = script.DoString(
                    @"
local base = os.tmpname()
os.remove(base)
local f = assert(io.open(base .. '\0suffix', 'w'))
f:write('nul payload')
f:close()
local reader = assert(io.open(base, 'rb'))
local content = reader:read('*a')
reader:close()
os.remove(base)
print(content)
return base, content
"
                );
                path = result.Tuple[0].String;
                diskContents = result.Tuple[1].String;
            }

            await Assert.That(accessor.OpenCalls.Count).IsGreaterThan(0);
            await Assert.That(accessor.OpenCalls[0].FileName).IsEqualTo(path);
            await Assert.That(diskContents).IsEqualTo("nul payload");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task ReadNumberConsumesMultipleLinesFromStdin(LuaCompatibilityVersion version)
        {
            string stdinContent = "6.0     -3.23   15e12\n4.3     234     1000001\n";
            using MemoryStream stdinStream = new(
                Encoding.UTF8.GetBytes(stdinContent),
                writable: false
            );

            ScriptOptions options = new(Script.DefaultOptions)
            {
                Stdin = stdinStream,
                CompatibilityVersion = version,
            };
            List<string> outputs = new();
            options.DebugPrint = message =>
            {
                outputs.Add(message ?? string.Empty);
            };

            Script script = new(CoreModulePresets.Complete, options);
            string chunk =
                @"
while true do
    local n1, n2, n3 = io.read('*number', '*number', '*number')
    if not n1 then
        break
    end

    print(math.max(n1, n2, n3))
end
";
            script.DoString(chunk);

            await Assert.That(outputs.Count).IsEqualTo(2);
            await Assert
                .That(outputs[0])
                .IsEqualTo(
                    version >= LuaCompatibilityVersion.Lua53 ? "15000000000000.0" : "15000000000000"
                );
            await Assert.That(outputs[1]).IsEqualTo("1000001");
        }

        // Lua 5.2+ throws for invalid mode
        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task OpenThrowsForInvalidModeInLua52Plus(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(LuaCompatibilityVersion.Lua52);
            using TempFileScope missingFileScope = TempFileScope.Create(extension: ".txt");
            string path = missingFileScope.EscapedPath;

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
            {
                script.DoString($"return io.open('{path}', 'z')");
            });

            await Assert.That(exception.Message).Contains("invalid mode");
        }

        // Lua 5.1 returns (nil, error_message) for invalid mode
        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task OpenReturnsErrorTupleForInvalidModeInLua51(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(LuaCompatibilityVersion.Lua51);
            using TempFileScope tempScope = TempFileScope.Create(extension: ".txt");
            string path = tempScope.EscapedPath;

            LuaValue result = script.DoString($"return io.open('{path}', 'z')");

            await Assert.That(result.Tuple.Length).IsGreaterThan(1).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].IsNil).IsTrue().ConfigureAwait(false);
            await Assert
                .That(result.Tuple[1].String)
                .Contains("invalid mode")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task TypeReportsClosedFileAfterClose(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            using TempFileScope temp = TempFileScope.CreateEmpty();
            string path = temp.EscapedPath;

            LuaValue tuple = script.DoString(
                $@"
                local f = io.open('{path}', 'w')
                local openType = io.type(f)
                f:close()
                return openType, io.type(f)
                "
            );

            await Assert.That(tuple.Tuple[0].String).IsEqualTo("file");
            await Assert.That(tuple.Tuple[1].String).IsEqualTo("closed file");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task InputReadsFromReassignedDefaultStream(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            using TempFileScope temp = TempFileScope.CreateWithText("first\nsecond\n");
            string path = temp.EscapedPath;

            LuaValue read = script.DoString(
                $@"
                io.input('{path}')
                return io.read('*l')
                "
            );

            await Assert.That(read.String).IsEqualTo("first");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task OutputWritesToReassignedDefaultStream(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            using TempFileScope temp = TempFileScope.CreateEmpty();
            string path = temp.EscapedPath;

            script.DoString(
                $@"
                local f = io.open('{path}', 'w')
                io.output(f)
                io.write('abc', '123')
                io.output():close()
                "
            );

            string content = await File.ReadAllTextAsync(temp.FilePath).ConfigureAwait(false);
            await Assert.That(content).IsEqualTo("abc123");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task TmpFileCreatesWritableFile(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);

            LuaValue typeValue = script.DoString(
                @"
                local f = io.tmpfile()
                f:write('temp-data')
                f:seek('set', 0)
                return io.type(f), f:read('*a')
                "
            );

            await Assert.That(typeValue.Tuple[0].Type).IsEqualTo(DataType.String);
            await Assert.That(typeValue.Tuple[0].String).IsEqualTo("file");
            await Assert.That(typeValue.Tuple[1].String).IsEqualTo("temp-data");
        }

        // Lua 5.1 and 5.2 read numbers with fscanf, which glibc completes as 123 here; NovaSharp
        // does not yet follow it (#366), so only 5.3's read_number is checked.
        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task ReadNumberWithMissingExponentDigitsReturnsNilAndConsumesTheNumeral(
            LuaCompatibilityVersion version
        )
        {
            LuaValue tuple = await ReadNumberFromContent("123e", version).ConfigureAwait(false);

            await Assert.That(tuple.Type).IsEqualTo(DataType.Tuple);
            await Assert.That(tuple.Tuple[0].Type).IsEqualTo(DataType.Nil);
            await Assert.That(tuple.Tuple[0].IsNil).IsTrue();
            await Assert.That(tuple.Tuple[1].String).IsEqualTo(string.Empty);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task ReadNumberParsesHexLiteralInput(LuaCompatibilityVersion version)
        {
            LuaValue tuple = await ReadNumberFromContent("0x1p2\n", version).ConfigureAwait(false);

            await Assert.That(tuple.Tuple[0].Type).IsEqualTo(DataType.Number);
            await Assert.That(tuple.Tuple[0].Number).IsEqualTo(4d);
            await Assert.That(tuple.Tuple[1].String).IsEqualTo("\n");
        }

        // Reference io.read, io.write, and io.flush find the default file with getiofile, which
        // raises its own message for a closed default file even when no value is written;
        // io.lines and io.close use tofile's message.
        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task ClosedDefaultFilesRaiseTheVersionMessage(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            string summary = script
                .DoString(
                    @"
local function try(f, ...)
  local ok, value = pcall(f, ...)
  if ok then
    return 'ok:' .. tostring(io.type(value) or value)
  end
  return (string.gsub(tostring(value), '^.*: ', ''))
end
local stdout, stdin = io.output(), io.input()
local out = io.tmpfile()
io.output(out)
out:close()
local input = io.tmpfile()
io.input(input)
input:close()
local results = {
  try(io.write),
  try(io.write, 'x'),
  try(io.flush),
  try(io.read),
  try(io.read, 0),
  try(io.lines),
  try(io.close),
}
io.output(stdout)
io.input(stdin)
local summary = table.concat(results, ';')
print(summary)
return summary
"
                )
                .String;

            string kind =
                LuaVersionDefaults.Resolve(version) >= LuaCompatibilityVersion.Lua54
                    ? "default"
                    : "standard";
            string output = kind + " output file is closed";
            string input = kind + " input file is closed";
            string expected = string.Join(
                ";",
                output,
                output,
                output,
                input,
                input,
                "attempt to use a closed file",
                "attempt to use a closed file"
            );
            await Assert.That(summary).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task IoStdinExposesFileUserDataHandle(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            LuaValue stdinHandle = script.DoString("return io.stdin");

            await Assert.That(stdinHandle.Type).IsEqualTo(DataType.UserData);
            await Assert.That(stdinHandle.UserData.Object).IsTypeOf<FileUserDataBase>();
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task NumericIndexOnFileHandleReturnsNil(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            LuaValue result = script.DoString("return io.stdin[1]");

            await Assert.That(result.IsNil).IsTrue();
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task ReadLineWithStarLIncludesTrailingNewline(LuaCompatibilityVersion version)
        {
            // The last line has no line ending, so '*L' returns it unchanged.
            using TempFileScope temp = TempFileScope.CreateWithText("file with text\nsecond line");
            string escapedPath = temp.EscapedPath;

            Script script = CreateScriptWithVersion(version);
            LuaValue tuple = script.DoString(
                $@"
                    local f = assert(io.open('{escapedPath}', 'r'))
                    local first = f:read('*L')
                    local second = f:read('*L')
                    f:close()
                    return first, second
                    "
            );

            await Assert.That(tuple.Tuple[0].String).IsEqualTo("file with text\n");
            await Assert.That(tuple.Tuple[1].String).IsEqualTo("second line");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task ReadZeroBytesDoesNotAdvanceStream(LuaCompatibilityVersion version)
        {
            using TempFileScope temp = TempFileScope.CreateWithText("abcdef");
            string escapedPath = temp.EscapedPath;

            Script script = CreateScriptWithVersion(version);
            LuaValue tuple = script.DoString(
                $@"
                    local f = assert(io.open('{escapedPath}', 'r'))
                    local zero = f:read(0)
                    local chunk = f:read(3)
                    local remainder = f:read('*a')
                    f:close()
                    return zero, chunk, remainder
                    "
            );

            await Assert.That(tuple.Tuple[0].String).IsEqualTo(string.Empty);
            await Assert.That(tuple.Tuple[1].String).IsEqualTo("abc");
            await Assert.That(tuple.Tuple[2].String).IsEqualTo("def");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task ReadMultipleFixedLengthsReturnsExpectedChunks(
            LuaCompatibilityVersion version
        )
        {
            using TempFileScope temp = TempFileScope.CreateWithText("abcdefghijklmnop");
            string escapedPath = temp.EscapedPath;

            Script script = CreateScriptWithVersion(version);
            LuaValue tuple = script.DoString(
                $@"
                    local f = assert(io.open('{escapedPath}', 'r'))
                    local first, second, third = f:read(4, 4, 4)
                    f:close()
                    return first, second, third
                    "
            );

            await Assert.That(tuple.Tuple[0].String).IsEqualTo("abcd");
            await Assert.That(tuple.Tuple[1].String).IsEqualTo("efgh");
            await Assert.That(tuple.Tuple[2].String).IsEqualTo("ijkl");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task ReadOnClosedHandleThrows(LuaCompatibilityVersion version)
        {
            using TempFileScope temp = TempFileScope.CreateWithText("content");
            string escapedPath = temp.EscapedPath;

            Script script = CreateScriptWithVersion(version);
            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
            {
                script.DoString(
                    $@"
                        local f = assert(io.open('{escapedPath}', 'r'))
                        f:close()
                        f:read('*l')
                        "
                );
            });

            await Assert.That(exception.Message).Contains("attempt to use a closed file");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task SeekInvalidOptionRaisesError(LuaCompatibilityVersion version)
        {
            using TempFileScope temp = TempFileScope.CreateWithText("content");
            string escapedPath = temp.EscapedPath;

            Script script = CreateScriptWithVersion(version);
            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
            {
                script.DoString(
                    $@"
                        local f = assert(io.open('{escapedPath}', 'r'))
                        f:seek('bad', 0)
                        "
                );
            });

            await Assert.That(exception.Message).Contains("invalid option 'bad'");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task SeekReturnsFileLength(LuaCompatibilityVersion version)
        {
            const string content = "file with text\n";
            using TempFileScope temp = TempFileScope.CreateWithText(content);
            string escapedPath = temp.EscapedPath;

            Script script = CreateScriptWithVersion(version);
            LuaValue result = script.DoString(
                $@"
                    local f = assert(io.open('{escapedPath}', 'r'))
                    local size = f:seek('end', 0)
                    f:close()
                    return size
                    "
            );

            await Assert.That(result.Number).IsEqualTo(content.Length);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task ReadNumberReturnsInfinityForHugeExponent(LuaCompatibilityVersion version)
        {
            LuaValue tuple = await ReadNumberFromContent("1e400", version).ConfigureAwait(false);

            await Assert.That(tuple.Tuple[0].Type).IsEqualTo(DataType.Number);
            await Assert.That(double.IsPositiveInfinity(tuple.Tuple[0].Number)).IsTrue();
            await Assert.That(tuple.Tuple[1].String).IsEqualTo(string.Empty);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task ReadNumberParsesHugeInteger(LuaCompatibilityVersion version)
        {
            const string literal = "123456789012345678901234567890\n";
            LuaValue tuple = await ReadNumberFromContent(literal, version).ConfigureAwait(false);
            double expected = double.Parse(
                "123456789012345678901234567890",
                CultureInfo.InvariantCulture
            );

            await Assert.That(tuple.Tuple[0].Type).IsEqualTo(DataType.Number);
            await Assert.That(tuple.Tuple[0].Number).IsEqualTo(expected);
            await Assert.That(tuple.Tuple[1].String).IsEqualTo("\n");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task StdStreamsAreAccessibleViaProperties(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);

            LuaValue tuple = script.DoString(
                "return io.stdin ~= nil, io.stdout ~= nil, io.stderr ~= nil, io.unknown == nil"
            );

            await Assert.That(tuple.Tuple[0].Boolean).IsTrue();
            await Assert.That(tuple.Tuple[1].Boolean).IsTrue();
            await Assert.That(tuple.Tuple[2].Boolean).IsTrue();
            await Assert.That(tuple.Tuple[3].Boolean).IsTrue();
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task SetDefaultFileOverridesStdInStream(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            using MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes("override\n"));

            IoModule.SetDefaultFile(script, StandardFileType.StdIn, stream);

            LuaValue result = script.DoString("return io.read('*l')");

            await Assert.That(result.String).IsEqualTo("override");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task SetDefaultFileOverridesStdOutStream(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            using MemoryStream stream = new MemoryStream();

            IoModule.SetDefaultFile(script, StandardFileType.StdOut, stream);

            script.DoString("io.write('buffered'); io.flush()");

            string content = Encoding.UTF8.GetString(stream.ToArray());
            await Assert.That(content).IsEqualTo("buffered");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task SetDefaultFileThrowsWhenScriptNull(LuaCompatibilityVersion version)
        {
            using MemoryStream stream = new MemoryStream();

            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() =>
            {
                IoModule.SetDefaultFile(null, StandardFileType.StdIn, stream);
            });

            await Assert.That(exception.ParamName).IsEqualTo("script");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task LinesWithoutArgumentsReadFromDefaultInput(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            using MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes("alpha\nbeta\n"));

            IoModule.SetDefaultFile(script, StandardFileType.StdIn, stream);

            LuaValue tuple = script.DoString(
                @"
                local results = {}
                for line in io.lines() do
                    table.insert(results, line)
                    if #results == 3 then break end
                end
                return results[1], results[2], results[3]
                "
            );

            await Assert.That(tuple.Tuple[0].String).IsEqualTo("alpha");
            await Assert.That(tuple.Tuple[1].String).IsEqualTo("beta");
            await Assert.That(tuple.Tuple[2].IsNil).IsTrue();
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task IoReadUsesDefaultInputWhenNoFileProvided(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            using MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes("alpha\nbeta\n"));

            IoModule.SetDefaultFile(script, StandardFileType.StdIn, stream);

            LuaValue tuple = script.DoString(
                @"
                local first = io.read('*l')
                local second = io.read('*l')
                local eof = io.read('*l')
                return first, second, eof
                "
            );

            await Assert.That(tuple.Tuple[0].String).IsEqualTo("alpha");
            await Assert.That(tuple.Tuple[1].String).IsEqualTo("beta");
            await Assert.That(tuple.Tuple[2].IsNil).IsTrue();
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task OpenSupportsBinaryEncodingParameter(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            using TempFileScope temp = TempFileScope.CreateWithBytes(new byte[] { 0x41, 0x42 });
            string path = temp.EscapedPath;

            LuaValue result = script.DoString(
                $@"
                local f = assert(io.open('{path}', 'rb', 'binary'))
                local data = f:read('*a')
                f:close()
                return data
                "
            );

            await Assert.That(result.String).IsEqualTo("AB");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task OpenThrowsWhenModeEmptyLua52Plus(LuaCompatibilityVersion version)
        {
            // Lua 5.2+ throws "bad argument #2 to 'open' (invalid mode)" for empty mode
            Script script = CreateScriptWithVersion(version);
            using TempFileScope temp = TempFileScope.CreateEmpty();
            string path = temp.EscapedPath;

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
            {
                script.DoString($"return io.open('{path}', \"\")");
            });

            await Assert.That(exception.Message).Contains("invalid mode");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        public async Task OpenReturnsNilWhenModeEmptyLua51(LuaCompatibilityVersion version)
        {
            // Lua 5.1 returns (nil, error_message) for empty mode instead of throwing
            Script script = CreateScriptWithVersion(version);
            using TempFileScope temp = TempFileScope.CreateEmpty();
            string path = temp.EscapedPath;

            LuaValue result = script.DoString($"return io.open('{path}', \"\")");

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple);
            await Assert.That(result.Tuple[0].IsNil).IsTrue();
            await Assert.That(result.Tuple[1].String).Contains("invalid mode");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task OpenThrowsForInvalidModeCharacterLua52Plus(
            LuaCompatibilityVersion version
        )
        {
            // Lua 5.2+ throws "bad argument #2 to 'open' (invalid mode)" for invalid mode characters
            Script script = CreateScriptWithVersion(version);
            using TempFileScope temp = TempFileScope.CreateEmpty();
            string path = temp.EscapedPath;

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
            {
                script.DoString($"return io.open('{path}', 'x')");
            });

            await Assert.That(exception.Message).Contains("invalid mode");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        public async Task OpenReturnsNilForInvalidModeCharacterLua51(
            LuaCompatibilityVersion version
        )
        {
            // Lua 5.1 returns (nil, error_message) for invalid mode characters
            Script script = CreateScriptWithVersion(version);
            using TempFileScope temp = TempFileScope.CreateEmpty();
            string path = temp.EscapedPath;

            LuaValue result = script.DoString($"return io.open('{path}', 'x')");

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple);
            await Assert.That(result.Tuple[0].IsNil).IsTrue();
            await Assert.That(result.Tuple[1].String).Contains("invalid mode");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task OpenReturnsErrorWhenEncodingSpecifiedForBinaryMode(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            using TempFileScope temp = TempFileScope.CreateEmpty();
            string path = temp.EscapedPath;

            LuaValue result = script.DoString($"return io.open('{path}', 'rb', 'utf-8')");

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple);
            await Assert.That(result.Tuple[0].IsNil).IsTrue();
            await Assert.That(result.Tuple[1].String).Contains("Can't specify encodings");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task TypeReturnsNilForNonUserData(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);

            LuaValue result = script.DoString("return io.type(123)");

            await Assert.That(result.IsNil).IsTrue();
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task TypeReturnsNilForNonUserDataArguments(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            LuaValue tuple = script.DoString("return io.type(42), io.type({})");

            await Assert.That(tuple.Tuple[0].IsNil).IsTrue();
            await Assert.That(tuple.Tuple[1].IsNil).IsTrue();
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task TypeReturnsNilForNonFileUserData(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            script.Globals["sampleUserData"] = UserData.Create(
                new SampleUserData(),
                new OpaqueUserDataDescriptor("sample", typeof(SampleUserData))
            );

            LuaValue result = script.DoString("return io.type(sampleUserData)");

            await Assert.That(result.IsNil).IsTrue();
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task IoExceptionToLuaMessageThrowsWhenExceptionNull(
            LuaCompatibilityVersion version
        )
        {
            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() =>
            {
                IoModule.IoExceptionToLuaMessage(null, "file.txt");
            });

            await Assert.That(exception.ParamName).IsEqualTo("ex");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task IoExceptionToLuaMessageReturnsExceptionMessageWhenNotFileNotFound(
            LuaCompatibilityVersion version
        )
        {
            const string message = "access denied";
            string result = IoModule.IoExceptionToLuaMessage(
                new UnauthorizedAccessException(message),
                "file.txt"
            );

            await Assert.That(result).IsEqualTo(message);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task ReadNumberParsesHexVariants(LuaCompatibilityVersion version)
        {
            (string Literal, double Expected, string Remainder)[] cases =
            {
                ("0x1p1\n", 2d, "\n"),
                ("0x1.8p1\n", 3d, "\n"),
                ("0X.Cp+2\n", 3d, "\n"),
                ("-0x1p1\n", -2d, "\n"),
                ("+0xAp-1\n", 5d, "\n"),
            };

            foreach ((string literal, double expected, string remainder) in cases)
            {
                LuaValue tuple = await ReadNumberFromContent(literal, version)
                    .ConfigureAwait(false);

                await Assert.That(tuple.Tuple[0].Type).IsEqualTo(DataType.Number);
                await Assert.That(tuple.Tuple[0].Number).IsEqualTo(expected);
                await Assert.That(tuple.Tuple[1].String).IsEqualTo(remainder);
            }
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task CloseClosesExplicitFileHandle(LuaCompatibilityVersion version)
        {
            using TempFileScope temp = TempFileScope.CreateEmpty();
            string escapedPath = temp.EscapedPath;

            Script script = CreateScriptWithVersion(version);
            LuaValue tuple = script.DoString(
                $@"
                    local f = assert(io.open('{escapedPath}', 'w'))
                    local result = io.close(f)
                    return result, io.type(f)
                    "
            );

            await Assert.That(tuple.Tuple[0].Boolean).IsTrue();
            await Assert.That(tuple.Tuple[1].String).IsEqualTo("closed file");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task CloseWithoutParameterUsesCurrentOutput(LuaCompatibilityVersion version)
        {
            using TempFileScope temp = TempFileScope.CreateEmpty();
            string escapedPath = temp.EscapedPath;

            Script script = CreateScriptWithVersion(version);
            LuaValue tuple = script.DoString(
                $@"
                    local f = assert(io.open('{escapedPath}', 'w'))
                    io.output(f)
                    local closed = io.close()
                    return closed, io.type(f)
                    "
            );

            await Assert.That(tuple.Tuple[0].Boolean).IsTrue();
            await Assert.That(tuple.Tuple[1].String).IsEqualTo("closed file");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task FlushReturnsTrueForCurrentOutput(LuaCompatibilityVersion version)
        {
            using TempFileScope temp = TempFileScope.CreateEmpty();
            string escapedPath = temp.EscapedPath;

            Script script = CreateScriptWithVersion(version);
            LuaValue result = script.DoString(
                $@"
                    local f = assert(io.open('{escapedPath}', 'w'))
                    io.output(f)
                    io.write('buffered')
                    local ok = io.flush()
                    io.output():close()
                    return ok
                    "
            );

            await Assert.That(result.Boolean).IsTrue();
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task InputReturnsCurrentFileWhenNoArguments(LuaCompatibilityVersion version)
        {
            using TempFileScope temp = TempFileScope.CreateWithText("data");
            string escapedPath = temp.EscapedPath;

            Script script = CreateScriptWithVersion(version);
            LuaValue tuple = script.DoString(
                $@"
                    local f = assert(io.open('{escapedPath}', 'r'))
                    io.input(f)
                    local current = io.input()
                    return io.type(current), io.type(f)
                    "
            );

            await Assert.That(tuple.Tuple[0].String).IsEqualTo("file");
            await Assert.That(tuple.Tuple[1].String).IsEqualTo("file");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task LinesIteratesOverFileContent(LuaCompatibilityVersion version)
        {
            using TempFileScope temp = TempFileScope.CreateWithText("alpha\nbeta\ngamma\n");
            string escapedPath = temp.EscapedPath;

            Script script = CreateScriptWithVersion(version);
            LuaValue tuple = script.DoString(
                $@"
                    local iter = io.lines('{escapedPath}')
                    local first, second, third, eof = iter(), iter(), iter(), iter()
                    return first, second, third, eof
                    "
            );

            await Assert.That(tuple.Tuple[0].String).IsEqualTo("alpha");
            await Assert.That(tuple.Tuple[1].String).IsEqualTo("beta");
            await Assert.That(tuple.Tuple[2].String).IsEqualTo("gamma");
            await Assert.That(tuple.Tuple[3].IsNil).IsTrue();
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task LinesRaisesUsefulMessageWhenFileMissing(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            LuaValue tuple = script.DoString(
                @"
                local ok, err = pcall(function() return io.lines('missing-file.txt') end)
                return ok, err
                "
            );

            await Assert.That(tuple.Tuple[0].Boolean).IsFalse();
            await Assert.That(tuple.Tuple[1].String).Contains("No such file");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task CloseStdErrReturnsErrorTuple(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            LuaValue tuple = script.DoString("return io.close(io.stderr)");

            await Assert.That(tuple.Tuple[0].IsNil).IsTrue();
            await Assert.That(tuple.Tuple[1].String).Contains("standard file");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task StdErrMethodCloseReturnsErrorTuple(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            LuaValue tuple = script.DoString("return io.stderr:close()");

            await Assert.That(tuple.Tuple[0].IsNil).IsTrue();
            await Assert.That(tuple.Tuple[1].String).Contains("standard file");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task StdErrFlushReturnsTrue(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            LuaValue result = script.DoString("return io.stderr:flush()");
            await Assert.That(result.Boolean).IsTrue();
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task TypeReportsClosedFileState(LuaCompatibilityVersion version)
        {
            using TempFileScope temp = TempFileScope.CreateWithText("abc");
            string escapedPath = temp.EscapedPath;

            Script script = CreateScriptWithVersion(version);
            LuaValue tuple = script.DoString(
                $@"
                    local f = assert(io.open('{escapedPath}', 'r'))
                    local before = io.type(f)
                    f:close()
                    local after = io.type(f)
                    return before, after
                    "
            );

            await Assert.That(tuple.Tuple[0].String).IsEqualTo("file");
            await Assert.That(tuple.Tuple[1].String).IsEqualTo("closed file");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task SetBufferingModesReturnTrue(LuaCompatibilityVersion version)
        {
            using TempFileScope temp = TempFileScope.CreateEmpty();
            string escapedPath = temp.EscapedPath;

            Script script = CreateScriptWithVersion(version);
            LuaValue tuple = script.DoString(
                $@"
                    local f = assert(io.open('{escapedPath}', 'w'))
                    local noop = f:setvbuf('no')
                    local full = f:setvbuf('full', 128)
                    local line = f:setvbuf('line', 64)
                    f:close()
                    return noop, full, line
                    "
            );

            await Assert.That(tuple.Tuple[0].Boolean).IsTrue();
            await Assert.That(tuple.Tuple[1].Boolean).IsTrue();
            await Assert.That(tuple.Tuple[2].Boolean).IsTrue();
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task WriteReturnMatchesLuaVersionAndClosedHandleWriteThrows(
            LuaCompatibilityVersion version
        )
        {
            using TempFileScope temp = TempFileScope.CreateEmpty();
            string escapedPath = temp.EscapedPath;

            Script script = CreateScriptWithVersion(version);
            LuaValue tuple = script.DoString(
                $@"
                    local f = assert(io.open('{escapedPath}', 'w'))
                    local returned = f:write('payload')
                    f:close()
                    local ok, err = pcall(function() f:write('more') end)
                    return returned == true, returned == f, ok, err
                    "
            );

            bool expectsBoolean = version == LuaCompatibilityVersion.Lua51;
            await Assert.That(tuple.Tuple[0].Boolean).IsEqualTo(expectsBoolean);
            await Assert.That(tuple.Tuple[1].Boolean).IsEqualTo(!expectsBoolean);
            await Assert.That(tuple.Tuple[2].Boolean).IsFalse();
            await Assert.That(tuple.Tuple[3].String).Contains("attempt to use a closed file");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task OpenReturnsErrorTupleForUnknownEncoding(LuaCompatibilityVersion version)
        {
            using TempFileScope temp = TempFileScope.Create(extension: ".txt");
            string escapedPath = temp.EscapedPath;

            Script script = CreateScriptWithVersion(version);
            LuaValue tuple = script.DoString(
                $@"
                local file, message = io.open('{escapedPath}', 'w', 'does-not-exist')
                return file, message
                "
            );

            await Assert.That(tuple.Tuple[0].IsNil).IsTrue();
            await Assert.That(tuple.Tuple[1].String).Contains("does-not-exist");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task OpenSupportsExplicitEncoding(LuaCompatibilityVersion version)
        {
            using TempFileScope temp = TempFileScope.CreateEmpty();
            string escapedPath = temp.EscapedPath;

            Script script = CreateScriptWithVersion(version);
            script.DoString(
                $@"
                local f = assert(io.open('{escapedPath}', 'w', 'utf-16'))
                f:write('hello')
                f:close()
                "
            );

            string content = await File.ReadAllTextAsync(temp.FilePath).ConfigureAwait(false);
            await Assert.That(content).Contains("hello");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task OpenRejectsEncodingWhenBinaryModeSpecified(
            LuaCompatibilityVersion version
        )
        {
            using TempFileScope temp = TempFileScope.Create(extension: ".txt");
            string escapedPath = temp.EscapedPath;

            Script script = CreateScriptWithVersion(version);
            LuaValue tuple = script.DoString(
                $@"
                local ok, res1, res2 = pcall(function()
                    return io.open('{escapedPath}', 'wb', 'utf-8')
                end)
                return ok, res1, res2
                "
            );

            await Assert.That(tuple.Tuple[0].Boolean).IsTrue();
            await Assert.That(tuple.Tuple[1].IsNil).IsTrue();
            await Assert.That(tuple.Tuple[2].String).Contains("Can't specify encodings");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task TmpFileCreatesWritableStream(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            LuaValue tuple = script.DoString(
                @"
                local f = io.tmpfile()
                f:write('temp data')
                f:seek('set', 0)
                local content = f:read('*a')
                local t_open = io.type(f)
                f:close()
                local t_closed = io.type(f)
                return t_open, t_closed, content
                "
            );

            await Assert.That(tuple.Tuple[0].String).IsEqualTo("file");
            await Assert.That(tuple.Tuple[1].String).IsEqualTo("closed file");
            await Assert.That(tuple.Tuple[2].String).IsEqualTo("temp data");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task OpenFileInvokesPlatformAccessorAndStillWritesToDisk(
            LuaCompatibilityVersion version
        )
        {
            using TempFileScope temp = TempFileScope.CreateEmpty();
            string path = temp.FilePath;
            string escapedPath = temp.EscapedPath;
            RecordingPlatformAccessor accessor = new(Script.GlobalOptions.Platform);

            using (ScriptPlatformScope platformScope = ScriptPlatformScope.Override(accessor))
            {
                Script script = CreateScriptWithVersion(version);
                script.DoString(
                    $@"
                local f = assert(io.open('{escapedPath}', 'w'))
                f:write('hooked payload')
                f:close()
                "
                );
            }

            await Assert.That(accessor.OpenCalls.Count).IsGreaterThan(0);
            await Assert.That(accessor.OpenCalls[0].FileName).IsEqualTo(path);
            await Assert.That(accessor.GetCapturedFileContent(path)).IsEqualTo("hooked payload");
            string diskContents = await File.ReadAllTextAsync(path).ConfigureAwait(false);
            await Assert.That(diskContents).IsEqualTo("hooked payload");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task OpenFileTracksScriptOwnedHandlesUntilClosed(
            LuaCompatibilityVersion version
        )
        {
            using TempFileScope temp = TempFileScope.CreateEmpty();
            Script script = CreateScriptWithVersion(version);
            LuaValue file = OpenTrackedFile(script, temp.EscapedPath);
            script.Globals.Set("tracked_file", file);

            await Assert.That(script.OpenFileCount).IsEqualTo(1).ConfigureAwait(false);

            RunTrackedFileScript(script, "tracked_file:close()");

            await Assert.That(script.OpenFileCount).IsZero().ConfigureAwait(false);
            LuaValue fileType = RunTrackedFileScript(script, "return io.type(tracked_file)");
            await Assert.That(fileType.String).IsEqualTo("closed file").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task CloseOpenFilesClosesTrackedHandles(LuaCompatibilityVersion version)
        {
            using TempFileScope temp = TempFileScope.CreateEmpty();
            Script script = CreateScriptWithVersion(version);
            LuaValue file = OpenTrackedFile(script, temp.EscapedPath);
            script.Globals.Set("tracked_file", file);
            RunTrackedFileScript(script, "tracked_file:write('left open')");

            script.CloseOpenFiles();

            await Assert.That(script.OpenFileCount).IsZero().ConfigureAwait(false);
            LuaValue fileType = RunTrackedFileScript(script, "return io.type(tracked_file)");
            await Assert.That(fileType.String).IsEqualTo("closed file").ConfigureAwait(false);
            string contents = await File.ReadAllTextAsync(temp.FilePath).ConfigureAwait(false);
            await Assert.That(contents).IsEqualTo("left open").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.NotInParallel]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task DroppedOpenFileIsNotRetainedByScript(LuaCompatibilityVersion version)
        {
            using TempFileScope temp = TempFileScope.CreateEmpty();
            Script script = CreateScriptWithVersion(version);
            string source = string.Concat(
                "local f = assert(io.open('",
                temp.EscapedPath,
                "', 'w')); assert(f:setvbuf('full')); f:write('dropped buffered')"
            );
            script.DoString(source);

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            await Assert.That(script.OpenFileCount).IsZero().ConfigureAwait(false);
            await Assert
                .That(await ReadAllTextSharedAsync(temp.FilePath).ConfigureAwait(false))
                .IsEqualTo("dropped buffered")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.NotInParallel]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task CloseOpenFilesFlushesBufferedFile(LuaCompatibilityVersion version)
        {
            using TempFileScope temp = TempFileScope.CreateEmpty();
            Script script = CreateScriptWithVersion(version);
            string source = string.Concat(
                "keep = assert(io.open('",
                temp.EscapedPath,
                "', 'w')); assert(keep:setvbuf('full')); keep:write('queued buffered')"
            );
            script.DoString(source);

            script.CloseOpenFiles();

            await Assert.That(script.OpenFileCount).IsZero().ConfigureAwait(false);
            await Assert
                .That(await ReadAllTextSharedAsync(temp.FilePath).ConfigureAwait(false))
                .IsEqualTo("queued buffered")
                .ConfigureAwait(false);
        }

        private static async Task<string> ReadAllTextSharedAsync(string path)
        {
            using FileStream stream = new(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete
            );
            using StreamReader reader = new(stream, Encoding.UTF8);
            return await reader.ReadToEndAsync().ConfigureAwait(false);
        }

        private static LuaValue OpenTrackedFile(Script script, string escapedPath)
        {
            string source = string.Concat("return assert(io.open('", escapedPath, "', 'w'))");
            return script.DoString(source);
        }

        private static LuaValue RunTrackedFileScript(Script script, string code)
        {
            return script.DoString(code);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task StdOutWritesHonorCustomScriptOptionStream(LuaCompatibilityVersion version)
        {
            MemoryStream capture = new();
            ScriptOptions options = new ScriptOptions()
            {
                Stdout = new UndisposableStream(capture),
            };

            Script script = new Script(options);
            script.DoString("io.write('brokered output'); io.flush()");

            capture.Position = 0;
            using StreamReader reader = new(
                capture,
                Encoding.UTF8,
                detectEncodingFromByteOrderMarks: true,
                leaveOpen: true
            );
            string buffered = await reader.ReadToEndAsync().ConfigureAwait(false);
            await Assert.That(buffered).Contains("brokered output");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task OutputCanBeRedirectedToCustomFile(LuaCompatibilityVersion version)
        {
            using TempFileScope temp = TempFileScope.CreateEmpty();
            string escapedPath = temp.EscapedPath;

            Script script = CreateScriptWithVersion(version);
            script.DoString(
                $@"
                    local original = io.output()
                    local temp = assert(io.open('{escapedPath}', 'w'))
                    io.output(temp)
                    io.write('hello world')
                    io.flush()
                    io.output(original)
                    temp:close()
                    "
            );

            string contents = await File.ReadAllTextAsync(temp.FilePath).ConfigureAwait(false);
            await Assert.That(contents).IsEqualTo("hello world");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task PopenIsUnsupportedAndProvidesErrorMessage(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            LuaValue typeValue = script.DoString("return type(io.popen)");
            await Assert.That(typeValue.String).IsEqualTo("function");

            LuaValue tuple = script.DoString(
                @"
                local ok, err = pcall(function() return io.popen('echo hello') end)
                return ok, err
                "
            );

            await Assert.That(tuple.Tuple[0].Boolean).IsFalse();
            await Assert.That(tuple.Tuple[1].String).Contains("io.popen is not supported");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task LinesMethodIteratesOverHandle(LuaCompatibilityVersion version)
        {
            using TempFileScope temp = TempFileScope.CreateWithText("first\nsecond\nthird\n");
            string escapedPath = temp.EscapedPath;

            Script script = CreateScriptWithVersion(version);
            LuaValue tuple = script.DoString(
                $@"
                    local f = assert(io.open('{escapedPath}', 'r'))
                    local out = {{}}
                    for line in f:lines() do
                        out[#out + 1] = line
                    end
                    return out[1], out[2], out[3], io.type(f)
                    "
            );

            await Assert.That(tuple.Tuple[0].String).IsEqualTo("first");
            await Assert.That(tuple.Tuple[1].String).IsEqualTo("second");
            await Assert.That(tuple.Tuple[2].String).IsEqualTo("third");
            await Assert.That(tuple.Tuple[3].String).IsEqualTo("file");
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task LinesMethodSupportsReadOptions(LuaCompatibilityVersion version)
        {
            using TempFileScope temp = TempFileScope.CreateWithText("abcdef");
            string escapedPath = temp.EscapedPath;

            Script script = CreateScriptWithVersion(version);
            LuaValue tuple = script.DoString(
                $@"
                    local f = assert(io.open('{escapedPath}', 'r'))
                    local chunks = {{}}
                    for chunk in f:lines(2) do
                        chunks[#chunks + 1] = chunk
                        if #chunks == 3 then break end
                    end
                    f:close()
                    return chunks[1], chunks[2], chunks[3]
                    "
            );

            await Assert.That(tuple.Tuple[0].String).IsEqualTo("ab");
            await Assert.That(tuple.Tuple[1].String).IsEqualTo("cd");
            await Assert.That(tuple.Tuple[2].String).IsEqualTo("ef");
        }

        private static Script CreateScript()
        {
            Script script = new Script(CoreModulePresets.Complete);
            script.Options.DebugPrint = _ => { };
            return script;
        }

        private static Script CreateScriptWithVersion(LuaCompatibilityVersion version)
        {
            ScriptOptions options = new ScriptOptions(Script.DefaultOptions)
            {
                CompatibilityVersion = version,
            };
            Script script = new Script(CoreModulePresets.Complete, options);
            script.Options.DebugPrint = _ => { };
            return script;
        }

        private static string EscapePath(string path) =>
            path.Replace("\\", "\\\\", StringComparison.Ordinal);

        private static async Task<LuaValue> ReadNumberFromContent(
            string content,
            LuaCompatibilityVersion version
        )
        {
            await Task.CompletedTask.ConfigureAwait(false);
            using TempFileScope temp = TempFileScope.CreateWithText(content);
            string escapedPath = temp.EscapedPath;
            Script script = CreateScriptWithVersion(version);

            LuaValue tuple = script.DoString(
                $@"
                local f = assert(io.open('{escapedPath}', 'r'))
                io.input(f)
                local number = io.read('*n')
                local remainder = io.read('*a')
                f:close()
                return number, remainder
                "
            );
            return tuple;
        }

        private sealed class SampleUserData { }

        private sealed class RecordingPlatformAccessor : IPlatformAccessor
        {
            private readonly IPlatformAccessor _inner;
            private readonly List<(string FileName, string Mode)> _openCalls = new();
            private readonly Dictionary<string, string> _writtenContent = new(
                StringComparer.OrdinalIgnoreCase
            );

            internal RecordingPlatformAccessor(IPlatformAccessor inner)
            {
                _inner = inner;
            }

            public List<(string FileName, string Mode)> OpenCalls => _openCalls;

            public string GetCapturedFileContent(string path) =>
                _writtenContent.TryGetValue(path, out string content) ? content : string.Empty;

            public CoreModules FilterSupportedCoreModules(CoreModules coreModules) =>
                _inner.FilterSupportedCoreModules(coreModules);

            public bool SupportsStdIoOnlyModule() => _inner.SupportsStdIoOnlyModule();

            public string GetEnvironmentVariable(string envvarname) =>
                _inner.GetEnvironmentVariable(envvarname);

            public bool IsRunningOnAOT() => _inner.IsRunningOnAOT();

            public string GetPlatformName() => _inner.GetPlatformName();

            public void DefaultPrint(string content) => _inner.DefaultPrint(content);

            public string DefaultInput(string prompt) => _inner.DefaultInput(prompt);

            public Stream OpenFile(Script script, string filename, Encoding encoding, string mode)
            {
                _openCalls.Add((filename, mode ?? string.Empty));

                Stream innerStream = _inner.OpenFile(script, filename, encoding, mode);

                if (!innerStream.CanWrite)
                {
                    return innerStream;
                }

                return new RecordingStream(innerStream, data => _writtenContent[filename] = data);
            }

            public Stream GetStandardStream(StandardFileType type) =>
                _inner.GetStandardStream(type);

            public string GetTempFileName() => _inner.GetTempFileName();

            public void ExitFast(int exitCode) => _inner.ExitFast(exitCode);

            public bool FileExists(string file) => _inner.FileExists(file);

            public void DeleteFile(string file) => _inner.DeleteFile(file);

            public void MoveFile(string src, string dst) => _inner.MoveFile(src, dst);

            public int ExecuteCommand(string cmdline) => _inner.ExecuteCommand(cmdline);

            private sealed class RecordingStream : Stream
            {
                private readonly Stream _inner;
                private readonly Action<string> _onFlush;
                private readonly MemoryStream _buffer = new();

                internal RecordingStream(Stream inner, Action<string> onFlush)
                {
                    _inner = inner;
                    _onFlush = onFlush;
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

                public override void Flush()
                {
                    _inner.Flush();
                    _onFlush(Encoding.UTF8.GetString(_buffer.ToArray()));
                }

                public override int Read(byte[] buffer, int offset, int count) =>
                    _inner.Read(buffer, offset, count);

                public override long Seek(long offset, SeekOrigin origin) =>
                    _inner.Seek(offset, origin);

                public override void SetLength(long value) => _inner.SetLength(value);

                public override void Write(byte[] buffer, int offset, int count)
                {
                    _inner.Write(buffer, offset, count);
                    _buffer.Write(buffer, offset, count);
                }

                protected override void Dispose(bool disposing)
                {
                    if (disposing)
                    {
                        _buffer.Dispose();
                        _inner.Dispose();
                    }

                    base.Dispose(disposing);
                }
            }
        }
    }
}
