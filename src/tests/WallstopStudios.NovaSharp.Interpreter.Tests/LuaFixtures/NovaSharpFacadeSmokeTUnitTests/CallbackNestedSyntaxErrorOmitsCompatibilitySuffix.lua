-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host registers runNested(code), a callback that runs code through LuaEngine.Run.
local ok, err = pcall(runNested, "x = = 1")
assert(not ok, "pcall(runNested) succeeded")
assert(type(err) == "string" and err:find("unexpected symbol", 1, true), tostring(err))
assert(not err:find("[compatibility:", 1, true), err)
return true
