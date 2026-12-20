-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local out = {}
local function rec(value)
    out[#out + 1] = tostring(value)
end

-- Arithmetic fast paths and metamethod/coercion slow paths.
rec(10 - 3)
rec(2.5 * 4 == 10)
rec(7 / 2 == 3.5)
rec(7 % 3)
rec(-5 == 0 - 5)
rec(-(-2.5) == 2.5)

local arithmeticCalls = {}
local arithmeticMeta = {
    __sub = function(a, b)
        arithmeticCalls[#arithmeticCalls + 1] = "sub"
        return "sub"
    end,
    __mul = function(a, b)
        arithmeticCalls[#arithmeticCalls + 1] = "mul"
        return "mul"
    end,
    __div = function(a, b)
        arithmeticCalls[#arithmeticCalls + 1] = "div"
        return "div"
    end,
    __mod = function(a, b)
        arithmeticCalls[#arithmeticCalls + 1] = "mod"
        return "mod"
    end,
    __pow = function(a, b)
        arithmeticCalls[#arithmeticCalls + 1] = "pow"
        return "pow"
    end,
    __unm = function(a)
        arithmeticCalls[#arithmeticCalls + 1] = "unm"
        return "unm"
    end,
}
local arithmeticValue = setmetatable({}, arithmeticMeta)
rec(arithmeticValue - 1)
rec(arithmeticValue * 1)
rec(arithmeticValue / 1)
rec(arithmeticValue % 1)
rec(arithmeticValue ^ 1)
rec(-arithmeticValue)
rec(table.concat(arithmeticCalls, ","))
rec((pcall(function()
    return {} - 1
end)))
rec((pcall(function()
    return {} * 1
end)))
rec((pcall(function()
    return {} / 1
end)))
rec((pcall(function()
    return {} % 1
end)))
rec((pcall(function()
    return {} ^ 1
end)))
rec((pcall(function()
    return -{}
end)))

-- Comparison fast paths and __eq/__lt/__le slow paths.
local compareMeta = {
    __eq = function(a, b)
        return a.value == b.value
    end,
    __lt = function(a, b)
        return a.value < b.value
    end,
    __le = function(a, b)
        return a.value <= b.value
    end,
}
local compareA = setmetatable({ value = 2 }, compareMeta)
local compareB = setmetatable({ value = 3 }, compareMeta)
local compareB2 = setmetatable({ value = 3 }, compareMeta)
rec(compareA == compareB)
rec(compareB == compareB2)
rec(compareA < compareB)
rec(compareA <= compareB)
rec(compareB <= compareA)
rec("alpha" < "beta")
rec("beta" <= "beta")
rec(2 == 2)
rec(2 < 3)
rec(3 <= 3)
rec(2 == "2")
rec((pcall(function()
    return compareA < 1
end)))

-- Literal, named, dynamic, and non-string keys; reads and writes.
local tableValue = { named = 1, [10] = 2, [true] = 3 }
local keyName = "named"
local keyNumber = 10
local keyBoolean = true
rec(tableValue.named)
rec(tableValue[keyName])
rec(tableValue[10])
rec(tableValue[keyNumber])
rec(tableValue[true])
rec(tableValue[keyBoolean])
tableValue.named = 4
tableValue[keyName] = 5
tableValue[10] = 6
tableValue[keyNumber] = 7
tableValue[true] = 8
tableValue[keyBoolean] = 9
rec(tableValue.named .. ":" .. tableValue[10] .. ":" .. tableValue[true])

local indexMetaCalls = 0
local indexFallback = setmetatable({}, {
    __index = function(_, key)
        indexMetaCalls = indexMetaCalls + 1
        if key == "hit" then
            return 21
        end
        if key == 7 then
            return 22
        end
        return nil
    end,
    __newindex = function(tbl, key, value)
        rawset(tbl, "stored_" .. tostring(key), value)
    end,
})
rec(indexFallback.hit)
rec(indexFallback[7])
rec(indexFallback.miss == nil)
indexFallback.hit = 31
indexFallback[7] = 32
rec(rawget(indexFallback, "stored_hit"))
rec(rawget(indexFallback, "stored_7"))
rec(indexMetaCalls)

-- Numeric for loops clear per-iteration locals and preserve control values.
local loopValues = {}
local captured = {}
for index = 1, 4 do
    local value = index * 10
    loopValues[#loopValues + 1] = value
    captured[index] = function()
        return value
    end
end
rec(table.concat(loopValues, ","))
rec(captured[1]() .. "," .. captured[4]())
local descending = {}
for index = 3, 1, -1 do
    descending[#descending + 1] = index
end
rec(table.concat(descending, ","))
local floatTotal = 0
for index = 1.0, 3.0, 1.0 do
    local offset = index + 0.5
    floatTotal = floatTotal + offset
end
rec(floatTotal == 7.5)

-- 5.3+ floor division and bitwise fast paths and metamethod fallbacks.
if _VERSION >= "Lua 5.3" then
    local bitwiseChunk = assert((load or loadstring)([[
        local mt = {
            __band = function() return 11 end,
            __bor = function() return 12 end,
            __bxor = function() return 13 end,
            __bnot = function() return 14 end,
            __shl = function() return 15 end,
            __shr = function() return 16 end,
            __idiv = function() return 17 end,
        }
        local function pair()
            return 7, 9
        end
        local value = setmetatable({}, mt)
        return tostring(7 // 2) .. ":" .. tostring(-7 // 2) .. ":" ..
            tostring(5 & 3) .. ":" .. tostring(5 | 2) .. ":" .. tostring(5 ~ 3) .. ":" ..
            tostring(~0) .. ":" .. tostring(1 << 4) .. ":" .. tostring(-8 >> 1) .. "|" ..
            tostring(value & 1) .. ":" .. tostring(value | 1) .. ":" ..
            tostring(value ~ 1) .. ":" .. tostring(~value) .. ":" ..
            tostring(value << 1) .. ":" .. tostring(value >> 1) .. ":" ..
            tostring(value // 1) .. "|" .. tostring(~pair()) .. ":" ..
            tostring(pair() & 3) .. ":" .. tostring(3 & pair())
    ]]))()
    rec(bitwiseChunk)
end

local summary = table.concat(out, "|")
print(summary)
return summary
