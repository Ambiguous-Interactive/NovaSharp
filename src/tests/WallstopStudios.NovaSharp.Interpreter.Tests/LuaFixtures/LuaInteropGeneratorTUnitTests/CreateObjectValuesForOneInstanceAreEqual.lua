-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host binds one generated PlayerApi instance twice with LuaEngine.CreateObject,
-- as the globals `first` and `second`, after setting its Health to 40. Both values are
-- userdata for the same instance, so they are equal and index the same table entry.
assert(type(first) == "userdata", type(first))
assert(rawequal(first, second), "values for one instance are equal")
local seen = { [first] = true }
assert(seen[second], "values for one instance are one table key")
first.Health = first.Health + 2
return second.Health
