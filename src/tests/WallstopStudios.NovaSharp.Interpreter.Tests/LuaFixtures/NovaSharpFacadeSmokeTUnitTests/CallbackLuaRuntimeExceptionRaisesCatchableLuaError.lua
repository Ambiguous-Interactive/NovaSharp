-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host registers fail, a callback that throws LuaRuntimeException("host failure").
local ok, err = pcall(fail)
assert(not ok, "pcall(fail) succeeded")
assert(err == "host failure", tostring(err))

local wrappedOk, wrapped = pcall(function()
    fail()
end)
assert(not wrappedOk, "pcall(wrapper) succeeded")
assert(type(wrapped) == "string" and wrapped:find("host failure", 1, true), tostring(wrapped))
assert(not wrapped:find("[compatibility:", 1, true), wrapped)
return true
