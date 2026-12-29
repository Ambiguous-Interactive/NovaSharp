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

local summary = table.concat(out, "|")
print(summary)
return summary
