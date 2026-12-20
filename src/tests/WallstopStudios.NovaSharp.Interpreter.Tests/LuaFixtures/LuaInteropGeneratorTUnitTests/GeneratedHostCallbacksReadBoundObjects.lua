-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host binds a generated PlayerApi (Health 42) as `player` and a `readHealth`
-- callback that recovers the bound instance with LuaValue.TryGetObject<T>.
local function expect(actual, expected)
  assert(actual == expected, tostring(actual) .. " ~= " .. tostring(expected))
end

expect(readHealth(player), 42)
player.Health = 77
expect(readHealth(player), 77)

local ok, err = pcall(readHealth, 42)
expect(ok, false)
assert(string.find(tostring(err), "expected a bound player", 1, true), tostring(err))
return readHealth(player)
