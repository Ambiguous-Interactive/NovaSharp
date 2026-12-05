-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host registers relay(fn), a callback that calls fn through LuaEngine.Call.
local function thrower()
    error({ code = 7 })
end

local ok, err = pcall(relay, thrower)
assert(not ok, "pcall(relay, thrower) succeeded")
assert(type(err) == "table" and err.code == 7, tostring(err))
return true
