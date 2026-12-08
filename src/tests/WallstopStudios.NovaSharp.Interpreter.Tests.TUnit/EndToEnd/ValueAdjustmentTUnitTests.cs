namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.EndToEnd
{
    using System.Threading.Tasks;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    /// <summary>
    /// Pins how Lua adjusts a call or <c>...</c> to exactly one value outside a multi-value
    /// position (Lua 5.4 manual §3.4.12): the first value, or <c>nil</c> when there is none.
    /// Each script prints the summary it returns, so its extracted fixture compares the same
    /// text against the reference interpreters; the expected summaries are their output, which
    /// is the same on Lua 5.1 through 5.5.
    /// </summary>
    internal sealed class ValueAdjustmentTUnitTests
    {
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task MissingArgumentsBindNil(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            string summary = script
                .DoString(
                    @"
local function none() end
local function show(...)
  local parts = { select('#', ...) }
  for i = 1, select('#', ...) do
    parts[#parts + 1] = tostring((select(i, ...)))
  end
  return table.concat(parts, ',')
end
local function two(a, b) return show(a, b) end
local function rest(a, ...) return show(a, ...) end
local callable = setmetatable({}, { __call = function(_, a, b) return show(a, b) end })
local inserted = {}
table.insert(inserted, 'x', none())
local out = {
  two(1, none()),
  (function() return two(1, none()) end)(),
  (function() local r = two(1, none()) return r end)(),
  two(none(), none()),
  two(1, (none())),
  rest(none(), none()),
  rest(1, none(), 3),
  rest(none()),
  callable(1, none()),
  coroutine.wrap(function(a, b) return show(a, b) end)(1, none()),
  show(type((none()))),
  show(select('#', 1, (none()))),
  show(inserted[1], #inserted),
}
local summary = table.concat(out, ' ')
print(summary)
return summary
"
                )
                .String;

            await Assert
                .That(summary)
                .IsEqualTo(
                    "2,1,nil 2,1,nil 2,1,nil 2,nil,nil 2,1,nil 1,nil 3,1,nil,3 1,nil 2,1,nil 2,1,nil 1,nil 1,2 2,x,1"
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task VarargsReceiveNoValueFromACallThatReturnedNothing(
            LuaCompatibilityVersion version
        )
        {
            // pcall and coroutine.resume return their callee's results after a status; when the
            // callee returned nothing, a Lua vararg function receives only the status.
            Script script = new(version, CoreModulePresets.Complete);
            string summary = script
                .DoString(
                    @"
local function n(...) return select('#', ...) end
local function second(...) return tostring((select(2, ...))) end
local out = {
  n(pcall(table.insert, {}, 1)),
  n(pcall(table.sort, {})),
  n(pcall(select, 2, 1)),
  n(pcall(select, 1, 'a', 'b')),
  n(pcall(function() return 1, nil end)),
  n(pcall(coroutine.wrap(function() end))),
  n(xpcall(function() end, print)),
  n(coroutine.resume(coroutine.create(function() end))),
  n(coroutine.resume(coroutine.create(function() return 1, nil end))),
  n(1, pcall(table.insert, {}, 1)),
  second(pcall(select, 1, 'a', 'b')),
  second(pcall(table.insert, {}, 1)),
}
local summary = table.concat(out, ' ')
print(summary)
return summary
"
                )
                .String;

            await Assert.That(summary).IsEqualTo("1 1 1 3 3 1 1 1 3 2 a nil").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task AndOrAdjustCallsAndVarargsToOneValue(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            string summary = script
                .DoString(
                    @"
local function three() return 1, 2, 3 end
local function none() end
local function count(...) return select('#', ...) end
local object = { pair = function(self) return 7, 8 end }
local function varargs(...)
  return count(... or 0) .. '/' .. count(true and ...) .. '/' .. count(nil or ...)
end
local list = { true and three() }
local out = {
  count(three() or 0),
  count(true and three()),
  count(false or three()),
  count(nil and 1 or three()),
  count(true and true and three()),
  count(false or object:pair()),
  count(true and none()),
  count(false or none()),
  count(none() or nil),
  #list,
  count((function() return true and three() end)()),
  count((function() return 0, false or three() end)()),
  varargs(5, 6, 7),
  varargs(),
  tostring((true and none())),
}
local summary = table.concat(out, ' ')
print(summary)
return summary
"
                )
                .String;

            await Assert
                .That(summary)
                .IsEqualTo("1 1 1 1 1 1 1 1 1 1 1 2 1/1/1 1/1/1 nil")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task TableConstructorKeysAdjustToOneValue(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            string summary = script
                .DoString(
                    @"
local function three() return 1, 2, 3 end
local function none() end
local function keyed(...) return { [...] = 'v' } end
local t = { [three()] = 'a', [three() + 1] = 'b' }
local key = next(keyed(4, 5))
local out = {
  tostring(t[1]),
  tostring(t[2]),
  tostring(key),
  tostring(rawget(keyed(6, 7), 6)),
  tostring(({ x = none() }).x),
  tostring(({ [1] = three() })[1]),
  (select(2, pcall(function() return { [none()] = 1 } end)):match('table index is nil') or 'no error'),
}
local summary = table.concat(out, ' ')
print(summary)
return summary
"
                )
                .String;

            await Assert
                .That(summary)
                .IsEqualTo("a b 4 v nil 1 table index is nil")
                .ConfigureAwait(false);
        }
    }
}
