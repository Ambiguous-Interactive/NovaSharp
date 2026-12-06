-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host binds a generated OptionsApi as the global `options`. Its methods have
-- optional parameters; a missing argument or nil selects the C# default, as
-- luaL_opt* does for reference Lua library functions.
local function expect(actual, expected)
  assert(actual == expected, tostring(actual) .. " ~= " .. expected)
end

-- spawn(name, count = -3, tag = null, team = Team.Blue, elite = true)
expect(options:spawn("a"), "a|-3|<null>|Blue|elite")
expect(options:spawn("a", 5, "x", options.Team.Red, false), "a|5|x|Red|plain")
expect(options:spawn("a", nil, nil, nil, nil), "a|-3|<null>|Blue|elite")
expect(options:spawn("a", nil, "x"), "a|-3|x|Blue|elite")

local ok, err = pcall(options.spawn, options)
assert(not ok and string.find(tostring(err), "expects 1 to 5 argument(s).", 1, true), tostring(err))
ok, err = pcall(options.spawn, options, "a", 1, "x", 1, true, "extra")
assert(not ok and string.find(tostring(err), "expects 1 to 5 argument(s).", 1, true), tostring(err))

-- scale(factor = NaN, bias = 0.1f, mask = ulong.MaxValue, floor = long.MinValue,
--       label = "a\"b", offset = -0.0)
expect(options:scale(), 'NaN|0.1|18446744073709551615|-9223372036854775808|a"b|-0')
expect(options:scale(2, nil, nil, nil, "c", 0.5), '2|0.1|18446744073709551615|-9223372036854775808|c|0.5')

-- pick([Optional] first, second, [Optional] third, fourth = default): nil selects
-- default(T) for an [Optional] parameter that precedes a required one.
expect(options:pick(nil, 7), "0|7|None|nil")
expect(options:pick(1, 2, options.Team.Red, {}), "1|2|Red|set")
ok, err = pcall(options.pick, options, 1)
assert(not ok and string.find(tostring(err), "expects 2 to 4 argument(s).", 1, true), tostring(err))
return true
