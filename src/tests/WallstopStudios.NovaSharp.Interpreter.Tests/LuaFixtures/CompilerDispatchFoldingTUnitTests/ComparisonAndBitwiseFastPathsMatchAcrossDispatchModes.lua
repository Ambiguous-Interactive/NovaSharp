-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local out = {}
local function rec(value)
    out[#out + 1] = tostring(value)
end

-- String and numeric comparison fast paths, including NaN and integer/float mixing.
rec("alpha" < "beta")
rec("alpha" <= "alpha")
rec("beta" <= "alpha")
rec("10" < "2")
rec(2 < 3)
rec(2 < 2.5)
rec(2.5 < 2)
rec(3 <= 3)
rec(3.0 <= 3)
rec(3 <= 2.9999999999999996)
local nan = 0 / 0
rec(nan < 1)
rec(nan <= 1)
rec(nan > 1)
rec(nan >= 1)
rec(nan == nan)
rec(1 / 0 > 1e308)
rec(-1 / 0 < -1e308)

-- Ordering metamethod slow paths still run after the built-in comparison paths.
local metaCalls = {}
local orderMeta = {
    __lt = function(a, b)
        metaCalls[#metaCalls + 1] = "lt"
        return a.value < b.value
    end,
    __le = function(a, b)
        metaCalls[#metaCalls + 1] = "le"
        return a.value <= b.value
    end,
}
local low = setmetatable({ value = 1 }, orderMeta)
local high = setmetatable({ value = 2 }, orderMeta)
rec(low < high)
rec(high < low)
rec(low <= high)
rec(high <= high)
rec(high > low)
rec(low >= high)
rec(table.concat(metaCalls, ","))

-- Lua 5.3+ bitwise fast paths, float-to-integer conversion, string coercion, and
-- metamethod fallbacks.
if _VERSION >= "Lua 5.3" then
    local bitwiseChunk = assert((load or loadstring)([[
        local out = {}
        local function rec(value)
            out[#out + 1] = tostring(value)
        end
        rec(5 & 3)
        rec(5 | 2)
        rec(5 ~ 3)
        rec(~0)
        rec(1 << 4)
        rec(-8 >> 1)
        rec(3.0 & 1)
        local okInteger, integerResult = pcall(function()
            return 7.5 & 1
        end)
        rec(okInteger)
        if okInteger then
            rec(integerResult)
        end
        local okString, stringResult = pcall(function()
            return "5" & 3
        end)
        rec(okString and stringResult or "error")

        local calls = {}
        local mt = {
            __band = function()
                calls[#calls + 1] = "band"
                return 21
            end,
            __bor = function()
                calls[#calls + 1] = "bor"
                return 22
            end,
            __bxor = function()
                calls[#calls + 1] = "bxor"
                return 23
            end,
            __bnot = function()
                calls[#calls + 1] = "bnot"
                return 24
            end,
            __shl = function()
                calls[#calls + 1] = "shl"
                return 25
            end,
            __shr = function()
                calls[#calls + 1] = "shr"
                return 26
            end,
        }
        local object = setmetatable({}, mt)
        rec(object & 1)
        rec(object | 1)
        rec(object ~ 1)
        rec(~object)
        rec(object << 1)
        rec(object >> 1)
        rec(table.concat(calls, ","))
        return table.concat(out, ":")
    ]]))()
    rec(bitwiseChunk)
end

local summary = table.concat(out, "|")
print(summary)
return summary
