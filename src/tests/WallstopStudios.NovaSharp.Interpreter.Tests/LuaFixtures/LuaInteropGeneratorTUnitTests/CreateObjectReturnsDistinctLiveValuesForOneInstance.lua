-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host binds one generated PlayerApi instance twice with LuaEngine.CreateObject,
-- as the globals `first` and `second`, after setting its Health to 40.
assert(not rawequal(first, second), "each CreateObject call creates a distinct value")
first.Health = first.Health + 2
return second.Health
