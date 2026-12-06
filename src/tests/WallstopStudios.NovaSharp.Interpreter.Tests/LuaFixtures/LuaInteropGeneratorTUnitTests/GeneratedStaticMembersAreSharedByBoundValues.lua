-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host binds two generated OptionsApi instances as the globals `a` and `b`. Static
-- and const members belong to the type, so every bound value reads and writes them.
local function expect(actual, expected)
  assert(actual == expected, tostring(actual) .. " ~= " .. tostring(expected))
end

-- const MaxCount = 9; static int Clamp(int value, int max = MaxCount)
expect(a.maxCount, 9)
expect(a.clamp(12), 9)
expect(b.clamp(3, 2), 2)

-- static field Spawned and static property Version (initially "1")
a.spawned = 4
expect(b.spawned, 4)
expect(a.version, "1")
b.version = "2"
expect(a.version, "2")

local ok, err = pcall(function()
  a.maxCount = 1
end)
assert(not ok and string.find(tostring(err), "Lua member 'maxCount' is read-only.", 1, true), tostring(err))

-- static int Level { get; private set; } = 3: the private setter stays hidden from Lua.
expect(b.level, 3)
ok, err = pcall(function()
  a.level = 4
end)
assert(not ok and string.find(tostring(err), "Lua member 'level' is read-only.", 1, true), tostring(err))
return true
