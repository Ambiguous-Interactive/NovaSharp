-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/DeferredValueStackClearTUnitTests.cs:154
-- @test: DeferredValueStackClearTUnitTests.HostCallbackReleasesDeferredValueStackSlots
local function consume(value)
    return value ~= nil
end

consume(host_create())
local direct = host_check()

local proxy = setmetatable({}, { __index = host_check })
consume(host_create())
local metamethod = proxy.probe

consume(host_create())
local handled = select(2, xpcall(function()
    error('boom')
end, host_check))

consume(host_create())
local view = host_view_check()

consume(host_create())
local nocontext = host_nocontext_check()

consume(host_create())
local descriptor = probe.value

print(direct, metamethod, handled, view, nocontext, descriptor)
return direct and metamethod and handled and view and nocontext and descriptor
