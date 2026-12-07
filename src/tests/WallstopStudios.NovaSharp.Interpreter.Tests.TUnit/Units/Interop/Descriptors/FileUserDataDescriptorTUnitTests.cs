namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Interop.Descriptors
{
    using System;
    using System.Globalization;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib.IO;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.TestInfrastructure;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    /// <summary>
    /// Tests for <see cref="FileUserDataDescriptor"/>, the reflection-free descriptor of the
    /// <c>io</c> library's file handles.
    /// </summary>
    [ScriptGlobalOptionsIsolation]
    internal sealed class FileUserDataDescriptorTUnitTests
    {
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task FileMethodsAreSharedAndTakeTheFileFromArgumentOne(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
local tmp = io.tmpfile()
local same = tmp.write == tmp.write
local shared = tmp.write == io.stdout.write and tmp.seek == io.stdin.seek
io.stdout.write(tmp, 'ab', 1)
tmp.seek(tmp, 'set')
local text = tmp.read(tmp, '*a')
tmp:close()
print(same, shared, text)
return same, shared, text
"
            );

            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[2].String).IsEqualTo("ab1").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task FileMethodsRaiseLuaErrorsForReceiversThatAreNotFiles(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
local f = io.stdout
local function message(fn, ...)
  local ok, err = pcall(fn, ...)
  return ok and 'no error' or tostring(err)
end
local results = { message(f.write, 'x'), message(f.flush, {}), message(f.lines),
       message(f.seek, 1), message(f.close, f.close), message(f.setvbuf, nil, 'no') }
for i = 1, #results do
  print(string.match(results[i], 'bad argument #%d+'), string.match(results[i], '%(([^()]*)%)$'))
end
return results[1], results[2], results[3], results[4], results[5], results[6]
"
            );
            string[] expected =
            {
                "(FILE* expected, got string)",
                "(FILE* expected, got table)",
                "(FILE* expected, got no value)",
                "(FILE* expected, got number)",
                "(FILE* expected, got function)",
                "(FILE* expected, got nil)",
            };

            for (int i = 0; i < expected.Length; i++)
            {
                await Assert
                    .That(result.Tuple[i].String)
                    .Contains("bad argument #1 to '")
                    .And.Contains(expected[i])
                    .ConfigureAwait(false);
            }
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task FileHandlesReadNilForOtherKeysAndRejectWrites(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
local f = io.stdout
local reads = f.Write == nil and f.Close == nil and f.ToString == nil and f.foo == nil
  and f[1] == nil and f[f] == nil
local okName, nameError = pcall(function() f.foo = 1 end)
local okNumber, numberError = pcall(function() f[1] = 1 end)
print(reads, okName, okNumber, f.write ~= nil)
return reads, okName, tostring(nameError), okNumber, tostring(numberError), f.write ~= nil
"
            );
            string expected =
                LuaVersionDefaults.Resolve(version) >= LuaCompatibilityVersion.Lua53
                    ? "attempt to index a FILE* value"
                    : "attempt to index a userdata value";

            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[2].String).Contains(expected).ConfigureAwait(false);
            await Assert.That(result.Tuple[3].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[4].String).Contains(expected).ConfigureAwait(false);
            await Assert.That(result.Tuple[5].Boolean).IsTrue().ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task FileMethodErrorsCountTheReceiverOnlyWhenCalledAsAFunction(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
local f = io.tmpfile()
local function message(fn)
  local ok, err = pcall(fn)
  return ok and 'no error' or tostring(err)
end
local results = {
  message(function() return f:write({}) end),
  message(function() return f.write(f, 'a', {}) end),
  message(function() return f:seek('bad') end),
  message(function() return f.seek(f, 'bad') end),
  message(function() return f:seek('set', {}) end),
  message(function() return f:setvbuf('bad') end),
  message(function() return f.setvbuf(f, 'bad') end),
  message(function() f:write('x'); f:seek('set'); return f:read('x') end),
}
f:close()
for i = 1, #results do
  print(string.match(results[i], 'bad argument #%d+'), string.match(results[i], '%(([^()]*)%)$'))
end
return results[1], results[2], results[3], results[4], results[5], results[6], results[7],
       results[8]
"
            );
            string[] expected =
            {
                "bad argument #1 to 'write' (string expected, got table)",
                "bad argument #3 to 'write' (string expected, got table)",
                "bad argument #1 to 'seek' (invalid option 'bad')",
                "bad argument #2 to 'seek' (invalid option 'bad')",
                "bad argument #2 to 'seek' (number expected, got table)",
                "bad argument #1 to 'setvbuf' (invalid option 'bad')",
                "bad argument #2 to 'setvbuf' (invalid option 'bad')",
                "bad argument #1 to 'read' (invalid ",
            };

            for (int i = 0; i < expected.Length; i++)
            {
                await Assert
                    .That(result.Tuple[i].String)
                    .Contains(expected[i])
                    .ConfigureAwait(false);
            }
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task WriteReturnsTheFileItCalledOn(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
local f = io.tmpfile()
local method = f:write('a')
local call = f.write(f, 'b')
local module = io.write('')
f:close()
print(rawequal(method, f), rawequal(call, f), rawequal(module, io.output()), method == true)
return method, call, rawequal(method, f), rawequal(call, f), rawequal(module, io.output())
"
            );

            if (LuaVersionDefaults.Resolve(version) == LuaCompatibilityVersion.Lua51)
            {
                await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
                await Assert.That(result.Tuple[1].Boolean).IsTrue().ConfigureAwait(false);
            }
            else
            {
                await Assert.That(result.Tuple[2].Boolean).IsTrue().ConfigureAwait(false);
                await Assert.That(result.Tuple[3].Boolean).IsTrue().ConfigureAwait(false);
                await Assert.That(result.Tuple[4].Boolean).IsTrue().ConfigureAwait(false);
            }
        }

        [global::TUnit.Core.Test]
        public async Task FileMethodLookupsAndWritesDoNotAllocate()
        {
            Script script = CreateScript(LuaCompatibilityVersion.Lua54);
            script.DoString(
                @"
handle = io.tmpfile()
probe = function(n)
  local f, w = handle, nil
  for i = 1, n do
    w = f.write
    f:write('')
  end
  return w
end
"
            );
            const int iterations = 10_000;
            LuaValue probe = script.Globals.Get("probe");
            LuaValue count = LuaValue.FromNumber(iterations);
            for (int i = 0; i < 5; i++)
            {
                script.Call(probe, count);
            }

            // A shared pool can drop its buffers after a gen-2 collection, which charges one
            // refill to whichever call runs next; the least of three runs excludes it.
            long allocated = long.MaxValue;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                script.Call(probe, count);
                allocated = Math.Min(allocated, GC.GetAllocatedBytesForCurrentThread() - before);
            }

            await Assert
                .That(allocated / (double)iterations)
                .IsLessThan(1.0)
                .Because(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"file methods are shared values and write returns its receiver; measured {allocated} B"
                    )
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task FileHandlesDoNotUseTheReflectionRegistry()
        {
            Script script = CreateScript(LuaCompatibilityVersion.Lua54);
            LuaValue handle = script.DoString("local f = io.tmpfile() f:write('x') return f");

            await Assert
                .That(handle.UserData.Descriptor)
                .IsSameReferenceAs(FileUserDataDescriptor.Instance)
                .ConfigureAwait(false);
            await Assert
                .That(UserData.IsTypeRegistered<FileUserDataBase>())
                .IsFalse()
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ClosedFilesFailBeforeTheirArgumentsAreChecked(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScript(version);
            string summary = script
                .DoString(
                    @"
local function detail(...)
  local ok, err = pcall(...)
  if ok then
    return 'ok'
  end
  return string.match(tostring(err), '%(([^()]*)%)$') or (string.gsub(tostring(err), '^.*:%(?[%d,%-]+%)?: ', ''))
end
local f = io.tmpfile()
f:close()
local out = {
  detail(f.read, f, 'x'), detail(f.read, f, -1), detail(f.read, f, {}),
  detail(f.seek, f, 'bad'), detail(f.seek, f, 'set', 1.5), detail(f.setvbuf, f),
  detail(f.write, f, {}), detail(f.write, f), detail(f.lines, f, 'x'),
  detail(f.flush, f), detail(f.close, f),
}
local results = { pcall(io.stdout.close) }
local count = select('#', pcall(io.stdout.close))
out[#out + 1] = count .. ':' .. tostring(results[1]) .. ':' .. (string.match(tostring(results[2]), '%(([^()]*)%)$') or tostring(results[2])) .. ':' .. tostring(results[3])
out[#out + 1] = select('#', io.stdout:close()) .. ':' .. select(2, io.stdout:close())
local summary = table.concat(out, ';')
print(summary)
return summary
"
                )
                .String;

            // A closed file fails before any argument check. Without an argument, close reads nil
            // on Lua 5.1, closes the default output on 5.2, and has no value from 5.3; a standard
            // file cannot be closed and returns two values.
            string expected = LuaVersionDefaults.Resolve(version) switch
            {
                LuaCompatibilityVersion.Lua51 =>
                    "attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;2:false:FILE* expected, got nil:nil;2:cannot close standard file",
                LuaCompatibilityVersion.Lua52 =>
                    "attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;3:true:nil:cannot close standard file;2:cannot close standard file",
                _ =>
                    "attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;attempt to use a closed file;2:false:FILE* expected, got no value:nil;2:cannot close standard file",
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
