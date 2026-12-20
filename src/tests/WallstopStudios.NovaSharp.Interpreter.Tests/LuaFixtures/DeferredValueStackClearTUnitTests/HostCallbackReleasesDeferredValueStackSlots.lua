-- @lua-versions: all
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/DeferredValueStackClearTUnitTests.cs:154
-- @test: DeferredValueStackClearTUnitTests.HostCallbackReleasesDeferredValueStackSlots

-- Warm the callback dispatch paths before probing: a stale return buffer in
-- optimized code previously only surfaced after other tests warmed the helpers.
for _ = 1, 64 do
  warm_legacy()
  warm_view()
end

local function consume(value)
    return value ~= nil
end

consume(host_create())
local direct = host_check()

local proxy = setmetatable({}, { __index = host_check })
consume(host_create())
local metamethod = proxy.probe

local handled = select(2, xpcall(function()
    consume(host_create())
    local holder = {}
    return holder.missing.field
end, host_check))

consume(host_create())
local view = host_view_check()

consume(host_create())
local nocontext = host_nocontext_check()

local function nestedTarget()
    consume(host_create())
end

local nested = host_call_lua(nestedTarget)

consume(host_create())
local descriptor = probe.value

print(direct, metamethod, handled, view, nocontext, nested, descriptor)
return direct and metamethod and handled and view and nocontext and nested and descriptor
