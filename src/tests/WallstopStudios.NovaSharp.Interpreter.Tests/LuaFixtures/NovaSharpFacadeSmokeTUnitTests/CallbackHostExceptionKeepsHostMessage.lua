-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host registers wrapNested(code), a callback that runs code through LuaEngine.Run and
-- replaces any failure with its own LuaRuntimeException("config invalid", inner). The
-- host's message must win over the nested error's message.
assert(type(wrapNested) == "function", "the host did not register wrapNested")
local ok, err = pcall(wrapNested, "x = = 1")
assert(not ok, "pcall(wrapNested) succeeded")
assert(err == "config invalid", tostring(err))
return true
