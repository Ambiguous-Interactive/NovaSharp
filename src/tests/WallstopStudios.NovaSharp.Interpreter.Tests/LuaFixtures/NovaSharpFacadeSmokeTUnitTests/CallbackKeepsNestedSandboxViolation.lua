-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: true

-- The host sets an instruction limit and registers relayUnderTest(fn), a callback that
-- runs fn through one facade path: LuaEngine.Call, a coroutine resume, or a second
-- callback. spin exhausts the nested budget, and the host must see the sandbox
-- violation, not a generic runtime error.
assert(type(relayUnderTest) == "function", "the host did not register relayUnderTest")

local function spin()
    while true do
    end
end

relayUnderTest(spin)
