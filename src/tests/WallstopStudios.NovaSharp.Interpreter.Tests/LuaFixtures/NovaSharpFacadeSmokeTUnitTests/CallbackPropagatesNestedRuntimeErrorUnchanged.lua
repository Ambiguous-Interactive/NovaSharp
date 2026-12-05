-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false

-- The host registers relay(fn), a callback that calls fn through LuaEngine.Call.
-- A nested runtime error must reach Lua exactly as it would without the callback.
local function broken()
    local t
    return t.x
end

local _, direct = pcall(broken)
assert(type(direct) == "string" and direct:find("attempt to index", 1, true), tostring(direct))

local _, relayed = pcall(relay, broken)
assert(relayed == direct, tostring(relayed))

local _, wrapped = pcall(function()
    relay(broken)
end)
assert(wrapped == direct, tostring(wrapped))

local handlerCalls = 0
local _, handled = xpcall(function()
    relay(broken)
end, function(message)
    handlerCalls = handlerCalls + 1
    return message
end)
assert(handlerCalls == 1, tostring(handlerCalls))
assert(handled == direct, tostring(handled))

local resumed, resumeError = coroutine.resume(coroutine.create(function()
    relay(broken)
end))
assert(not resumed, "coroutine.resume succeeded")
assert(resumeError == direct, tostring(resumeError))
return true
