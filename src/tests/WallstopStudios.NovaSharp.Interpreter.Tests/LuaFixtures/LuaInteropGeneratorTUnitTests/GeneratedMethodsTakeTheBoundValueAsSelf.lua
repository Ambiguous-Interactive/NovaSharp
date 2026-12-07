-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host binds two generated PlayerApi instances (Health 0) as the globals `player`
-- and `other`. Methods take the bound value as argument 1, so player:move(x, y) and
-- player.move(player, x, y) are the same call, as for any Lua object, and every value
-- of the type shares one function per method, so player.move(other, ...) moves `other`.
local function expect(actual, expected)
  assert(actual == expected, tostring(actual) .. " ~= " .. tostring(expected))
end

expect(player:move(1, 2), 3)
expect(player.move(player, 1, 2), 6)
local move = player.move
expect(move(player, 0, 4), 10)
expect(player.move, other.move)
expect(player.move(other, 1, 1), 2)
expect(tostring(player), "player")

-- Any other argument 1 fails before the call, worded as luaL_checkudata words it.
local function expectBadSelf(got, ...)
  local ok, err = pcall(player.move, ...)
  assert(not ok, "move without the bound value as argument 1 must fail")
  local expected = "bad argument #1 to 'move' (player expected, got " .. got .. ")"
  assert(string.find(tostring(err), expected, 1, true), tostring(err))
end

expectBadSelf("no value")
expectBadSelf("nil", nil, 1, 2)
expectBadSelf("number", 1, 2)
expectBadSelf("number", 1.5, 2)
expectBadSelf("boolean", true, 1, 2)
expectBadSelf("string", "player", 1, 2)
expectBadSelf("table", {}, 1, 2)
expectBadSelf("function", print, 1, 2)
expectBadSelf("thread", coroutine.create(function() end), 1, 2)

-- Argument counts exclude self.
local ok, err = pcall(player.move, player, 1)
assert(not ok and string.find(tostring(err), "Lua member 'move' expects 2 argument(s).", 1, true), tostring(err))
expect(other:move(0, 0), 2)
return player.Health
