-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host binds a generated OptionsApi as the global `options`. Its `move` member has
-- three C# overloads, Move(x), Move(x, y, z = 7), and Move(x, y, z, reason), whose
-- argument counts do not overlap, so generated dispatch selects one by count.
local function expect(actual, expected)
  assert(actual == expected, tostring(actual) .. " ~= " .. tostring(expected))
end

expect(options:move(1), "x=1")
expect(options:move(1, 2), "1,2,7")
expect(options:move(1, 2, 3), "1,2,3")
expect(options:move(1, 2, 3, "dash"), nil)
expect(options.lastReason, "dash")

-- Dispatch counts a trailing nil, as lua_gettop does: move(1, nil) selects
-- Move(x, y, z = 7), whose required y cannot be nil, not Move(x).
local ok = pcall(options.move, options, 1, nil)
assert(not ok, "move(1, nil) must select the two-to-three argument overload")

local unpack = table.unpack or unpack
for _, count in ipairs({ 0, 5 }) do
  local ok, err = pcall(options.move, options, unpack({ 1, 2, 3, "x", 5 }, 1, count))
  assert(not ok, "move with " .. count .. " arguments should fail")
  assert(string.find(tostring(err), "expects 1, 2 to 3, or 4 argument(s).", 1, true), tostring(err))
end
return true
