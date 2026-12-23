-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local out = {}
local function rec(value)
    out[#out + 1] = tostring(value)
end

local data = { named = 1, [10] = 2, [true] = 3, nilfield = nil }
rec(data.named)
rec(data["named"])
rec(data.missing)
rec(data["missing"])
rec(data.nilfield)
rec(data["nilfield"])
rec(data[10])
rec(data[true])
rec(data[nil])
rec(data.other)

local indexCalls = {}
local fallback = setmetatable({}, {
    __index = function(_, key)
        indexCalls[#indexCalls + 1] = "get:" .. tostring(key)
        return "get:" .. tostring(key)
    end,
    __newindex = function(_, key, value)
        indexCalls[#indexCalls + 1] = "set:" .. tostring(key)
        rawset(_, key, value)
    end,
})
rec(fallback.alpha)
rec(fallback[10])
rec(fallback[true])
rec(fallback.alpha)
rec(fallback.missing)
fallback.beta = 7
fallback.beta = 8
fallback.gamma = 9
rec(fallback.beta)
rec(fallback.gamma)
rec(fallback["alpha"])
rec(fallback["missing"])
rec(table.concat(indexCalls, ","))

local methodValue = { count = 0 }
function methodValue.bump(step)
    methodValue.count = methodValue.count + step
end
methodValue.bump(2)
methodValue.bump(3)
rec(methodValue.count)

local holderMeta = {}
function holderMeta.fetch(self, key)
    return self[key]
end
holderMeta.__index = holderMeta
local holder = setmetatable({ a = 4 }, holderMeta)
rec(holder.fetch(holder, "a"))
rec(holder.a)

local ok, err = pcall(function()
    return data.named.value
end)
rec(ok)
rec(type(err))
local numericBase = 0
local stringOk, stringErr = pcall(function()
    return numericBase["x"]
end)
rec(stringOk)
rec(type(stringErr))
rec(fallback.alpha)
rec(fallback.beta)

return table.concat(out, "|")
