-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: true

-- The host sets an instruction limit and registers relay(fn), a callback that calls fn
-- through LuaEngine.Call. spin exhausts the nested call's budget, and the host must see
-- the sandbox violation, not a generic runtime error.
local function spin()
    while true do
    end
end

relay(spin)
