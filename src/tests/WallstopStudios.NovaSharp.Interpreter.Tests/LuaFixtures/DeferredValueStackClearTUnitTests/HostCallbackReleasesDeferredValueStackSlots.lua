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

local function discard()
    return nil
end

local function probeNot()
    local value = host_create()
    return not value
end

local function probeReturn()
    return host_create()
end

local function probeLen()
    local value = host_create()
    return #value
end

local function probeConcat()
    local value = setmetatable(host_create(), {
        __concat = function()
            return "concat"
        end,
    })
    return value .. "!"
end

local function probeOrdering()
    local meta = {
        __lt = function()
            return true
        end,
        __le = function()
            return false
        end,
    }
    local value = setmetatable(host_create(), meta)
    return (value < value) and not (value <= value)
end

local function probeShortCircuit()
    local function pair()
        return host_create(), 7
    end
    local chosen = pair() or "fallback"
    return chosen ~= nil
end

local function probeSwap()
    local first, second = host_create(), host_create()
    first, second = second, first
    return first ~= nil and second ~= nil
end

local function probeStore()
    local value = host_create()
    return value ~= nil
end

local function probeAdd()
    local meta = {
        __add = function()
            return "add"
        end,
    }
    local value = setmetatable(host_create(), meta)
    return value + 1
end

discard(probeNot())
local notCheck = host_check()

discard(probeReturn())
local returnCheck = host_check()

discard(probeLen())
local lenCheck = host_check()

discard(probeConcat())
local concatCheck = host_check()

discard(probeOrdering())
local orderingCheck = host_check()

discard(probeShortCircuit())
local shortCheck = host_check()

discard(probeSwap())
local swapCheck = host_check()

discard(probeStore())
local storeCheck = host_check()

discard(probeAdd())
local addCheck = host_check()

local trackedUpvalue
local function probeUpvalue()
    trackedUpvalue = host_create()
    return trackedUpvalue ~= nil
end

discard(probeUpvalue())
trackedUpvalue = nil
local upvalueCheck = host_check()

local function probeTableIndex()
    local value = host_create()
    value[1] = 7
    value.field = "indexed"
    return value[1] == 7 and value.field == "indexed"
end

discard(probeTableIndex())
local indexCheck = host_check()

local function probeTableConstructor()
    local value = { host_create(), field = host_create() }
    return type(value) == "table"
end

discard(probeTableConstructor())
local constructorCheck = host_check()

local function probeUserDataRead()
    local function discardArguments(...) end
    discardArguments(host_create(), host_create())
    return probe.value
end

discard(probeUserDataRead())
local userDataReadCheck = host_check()

local function probeGenericFor()
    local value = host_create()
    local saw = false
    for _, item in pairs({ [1] = value }) do
        saw = item == value
    end
    return saw
end

discard(probeGenericFor())
local iteratorCheck = host_check()

local bitwiseLoader = loadstring or load
local bitwiseChunk, bitwiseError = bitwiseLoader([[
    local function discard()
        return nil
    end

    local function probeBand()
        local meta = {
            __band = function(value)
                return value
            end,
        }
        local value = setmetatable(host_create(), meta)
        return value & 1
    end

    local function probeBnot()
        local meta = {
            __bnot = function(value)
                return value
            end,
        }
        local value = setmetatable(host_create(), meta)
        return ~value
    end

    discard(probeBand())
    local bandCheck = host_check()

    discard(probeBnot())
    local bnotCheck = host_check()

    return bandCheck and bnotCheck
]])
local bitwiseCheck
if bitwiseChunk ~= nil then
    bitwiseCheck = bitwiseChunk()
elseif _VERSION == "Lua 5.1" or _VERSION == "Lua 5.2" then
    bitwiseCheck = true
else
    error("bitwise probe chunk failed to compile: " .. tostring(bitwiseError), 0)
end

print(
    direct,
    metamethod,
    handled,
    view,
    nocontext,
    nested,
    descriptor,
    notCheck,
    returnCheck,
    lenCheck,
    concatCheck,
    orderingCheck,
    shortCheck,
    swapCheck,
    storeCheck,
    addCheck,
    upvalueCheck,
    indexCheck,
    constructorCheck,
    userDataReadCheck,
    iteratorCheck,
    bitwiseCheck
)
return direct
    and metamethod
    and handled
    and view
    and nocontext
    and nested
    and descriptor
    and notCheck
    and returnCheck
    and lenCheck
    and concatCheck
    and orderingCheck
    and shortCheck
    and swapCheck
    and storeCheck
    and addCheck
    and upvalueCheck
    and indexCheck
    and constructorCheck
    and userDataReadCheck
    and iteratorCheck
    and bitwiseCheck
