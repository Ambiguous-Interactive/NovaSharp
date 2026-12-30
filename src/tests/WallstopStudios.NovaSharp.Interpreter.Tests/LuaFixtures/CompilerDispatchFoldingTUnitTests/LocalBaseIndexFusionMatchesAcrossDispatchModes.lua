-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local out = {}
local function rec(value)
    out[#out + 1] = tostring(value)
end

local tableValue = { named = 1, [1] = 10 }
local index = 1
local key = "named"
rec(tableValue.named)
rec(tableValue[index])
rec(tableValue[key])
tableValue.named = 2
tableValue[index] = 11
rec(tableValue.named .. ":" .. tableValue[index])

-- Captured local bases read through their shared upvalue cell.
local captured = { value = 1 }
local function readCaptured()
    return captured.value
end
rec(readCaptured())
captured.value = 3
rec(readCaptured())
captured = { value = 5 }
rec(readCaptured())

-- Non-integer local index expressions take the generic lookup path.
local strings = { a = 7 }
local stringKey = "a"
rec(strings[stringKey])
local booleans = { [true] = 8 }
local booleanKey = true
rec(booleans[booleanKey])
local floats = { [2] = 9 }
local floatKey = 2.0
rec(floats[floatKey])

-- Metatable read and write fallbacks with local bases and indices.
local calls = 0
local proxy = setmetatable({}, {
    __index = function(_, field)
        calls = calls + 1
        if field == "hit" then
            return 21
        end
        if field == 5 then
            return 22
        end
        return nil
    end,
    __newindex = function(target, field, value)
        calls = calls + 1
        rawset(target, "w_" .. tostring(field), value)
    end,
})
local dynamicKey = "hit"
local dynamicNumber = 5
rec(proxy.hit)
rec(proxy[dynamicKey])
rec(proxy[dynamicNumber])
rec(proxy.miss == nil)
proxy.hit = 31
proxy.field = 41
rec(rawget(proxy, "w_hit"))
rec(rawget(proxy, "w_field"))
rec(calls)

-- Assignment stores read the deferred local table after the right-hand side.
local order = { x = 0 }
local oldOrder = order
order.x = (function()
    order = { x = 1 }
    return 7
end)()
rec(oldOrder.x .. ":" .. order.x)

-- Multi-assignment conflict snapshots keep their earlier table binding.
local first = { n = 1 }
local second = { n = 2 }
local savedFirst = first
first.n, first = 10, second
rec(savedFirst.n .. ":" .. first.n)

-- Dynamic local-index writes exercise the fused single-target path.
local dynamicIndex = 1
local dynamicTable = {}
dynamicTable[dynamicIndex] = 101
rec(dynamicTable[1])

-- Tuple and void right-hand sides resolve their first value on the fused path.
local function pair()
    return 51, 52
end
local function none() end
local tupleTarget = {}
local tupleIndex = 1
tupleTarget[tupleIndex] = pair()
rec(tupleTarget[1])
tupleTarget[tupleIndex] = none()
rec(tupleTarget[1] == nil)

-- Fused writes read the deferred local base and index after the right-hand side.
local deferredBase = { [1] = 0 }
local originalBase = deferredBase
deferredBase[dynamicIndex] = (function()
    deferredBase = { [1] = 2 }
    return 8
end)()
rec(originalBase[1] .. ":" .. deferredBase[1])

local deferredIndex = 1
local deferredIndexTable = { [1] = 0, [2] = 0 }
deferredIndexTable[deferredIndex] = (function()
    deferredIndex = 2
    return 9
end)()
rec(deferredIndexTable[1] .. ":" .. deferredIndexTable[2])

-- Non-integer local indexes use the fused handler's conversion fallback.
local stringIndex = "a"
local stringTable = { a = 1 }
stringTable[stringIndex] = 12
rec(stringTable.a)
local booleanIndex = true
local booleanTable = { [true] = 1 }
booleanTable[booleanIndex] = 13
rec(booleanTable[true])
local floatIndex = 2.0
local floatTable = { [2] = 1 }
floatTable[floatIndex] = 14
rec(floatTable[2])

-- Metatable stores with a dynamic local index reach __newindex.
local metaKey = "dyn"
local metaTable = setmetatable({}, {
    __newindex = function(target, field, value)
        rawset(target, "w_" .. tostring(field), value)
        calls = calls + 1
    end,
})
metaTable[metaKey] = 43
rec(rawget(metaTable, "w_dyn"))
rec(calls)

-- Existing entries bypass __newindex even when the table has a metatable.
local existingMetaKey = 1
local existingMetaTable = setmetatable({ [1] = 1 }, {
    __newindex = function()
        calls = calls + 1
    end,
})
existingMetaTable[existingMetaKey] = 2
rec(existingMetaTable[1] .. ":" .. calls)

-- Non-table bases raise the normal index error without leaking stack entries.
local numberBase = 5
local okNumber = pcall(function()
    numberBase[dynamicIndex] = 1
end)
rec(okNumber)
rec(numberBase)

-- Upvalue bases and non-simple index expressions keep the stack fallback.
local capturedWrite = {}
local function writeCaptured(field, value)
    capturedWrite[field] = value
end
writeCaptured("z", 15)
rec(capturedWrite.z)
local expressionIndex = 1
local expressionTable = { [1] = 0, [2] = 0 }
expressionTable[expressionIndex + 1] = 16
rec(expressionTable[2])

-- Multi-assignment keeps its stack form and conflict handling.
local multiTable = { [1] = 0 }
local multiIndex = 1
local multiValue
multiTable[multiIndex], multiValue = 17, 18
rec(multiTable[1] .. ":" .. multiValue)

local summary = table.concat(out, "|")
print(summary)
return summary
