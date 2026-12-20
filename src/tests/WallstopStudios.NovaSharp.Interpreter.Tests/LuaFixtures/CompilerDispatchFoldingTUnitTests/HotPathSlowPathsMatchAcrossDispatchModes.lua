-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local out = {}
local function rec(value)
    out[#out + 1] = tostring(value)
end

-- Arithmetic fast paths and slow-path fallbacks across integer and float operands.
rec(3 + 4)
rec(9 - 5)
rec(6 * 7)
rec(7 / 2 == 3.5)
rec(7 % 3)
rec(2.5 + 1.5 == 4)
rec(2.5 - 0.5 == 2)
rec(2.5 * 2 == 5)
rec(1.5 % 1)
rec(2 ^ 3 == 8)
rec(-(-5))
rec(-2.5)

local calls = {}
local arithmeticMeta = {
    __add = function(a, b)
        calls[#calls + 1] = "add"
        return a.value + b.value
    end,
    __sub = function()
        calls[#calls + 1] = "sub"
        return "sub"
    end,
    __mul = function()
        calls[#calls + 1] = "mul"
        return "mul"
    end,
    __div = function()
        calls[#calls + 1] = "div"
        return "div"
    end,
    __mod = function()
        calls[#calls + 1] = "mod"
        return "mod"
    end,
    __pow = function()
        calls[#calls + 1] = "pow"
        return "pow"
    end,
    __unm = function()
        calls[#calls + 1] = "unm"
        return "unm"
    end,
}
local left = setmetatable({ value = 10 }, arithmeticMeta)
local right = setmetatable({ value = 3 }, arithmeticMeta)
rec(left + right)
rec(left - 1)
rec(left * 1)
rec(left / 1)
rec(left % 1)
rec(left ^ 1)
rec(-left)
rec(table.concat(calls, ","))
rec(pcall(function()
    return {} + 1
end))
rec(pcall(function()
    return "x" - 1
end))

rec("6" + 1 == 7)
rec("7" * 2 == 14)
rec("8" / 2 == 4)
rec("7" % 3 == 1)
rec("2" ^ 3 == 8)
rec(-"5" == -5)

-- Numeric for-loop back edges: integer, float, descending, scope clearing, captures.
local loopLog = {}
for index = 1, 5 do
    local first = index * 10
    local second = first + index
    loopLog[#loopLog + 1] = first .. ":" .. second
end
rec(table.concat(loopLog, ","))

local captures = {}
for index = 1, 3 do
    local value = index * 100
    captures[index] = function()
        return value
    end
end
rec(captures[1]() .. "," .. captures[2]() .. "," .. captures[3]())

local descending = {}
for index = 5, 1, -2 do
    descending[#descending + 1] = index
end
rec(table.concat(descending, ","))

local floatSum = 0
for index = 1.5, 4.5, 1.5 do
    local offset = index * 2
    floatSum = floatSum + offset
end
rec(floatSum == 18)

local skipped = 0
for index = 5, 1 do
    skipped = skipped + 1
end
rec(skipped)

-- Table integer fast paths, misses, non-integer keys, out-of-range keys, and metamethods.
local values = {}
for index = 1, 6 do
    values[index] = index * 2
end
for index = 1, 6 do
    values[index] = values[index] + 1
end
rec(values[1] .. "," .. values[6])

local metaCalls = {}
local fallback = setmetatable({}, {
    __index = function()
        metaCalls[#metaCalls + 1] = "get"
        return "hit"
    end,
    __newindex = function(tbl, key, value)
        metaCalls[#metaCalls + 1] = "set"
        rawset(tbl, key, value)
    end,
})
rec(fallback[2])
rec(fallback[2])
rec(fallback[1.5])
rec(fallback[4294967296])
fallback[3] = "three"
fallback[3] = "THREE"
fallback[4.5] = "four"
fallback[4294967297] = "big"
rec(rawget(fallback, 3))
rec(rawget(fallback, 4.5))
rec(rawget(fallback, 4294967297))
rec(#metaCalls)

local function pairString()
    return "abc", 9
end
rec(#pairString())

local summary = table.concat(out, "|")
print(summary)
return summary
