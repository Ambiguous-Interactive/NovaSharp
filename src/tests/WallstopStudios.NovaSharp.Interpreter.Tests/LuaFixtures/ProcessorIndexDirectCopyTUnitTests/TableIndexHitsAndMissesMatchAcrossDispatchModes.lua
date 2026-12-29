-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local out = {}
local function rec(value)
    out[#out + 1] = tostring(value)
end

local values = { 10, 20, 30 }
rec(values[1])
rec(values[3])

local i = 2
rec(values[i])
rec(values[i + 1])
i = 1
rec(values[i])

values[2] = 'middle'
rec(values[2])
rec(values[4])

local sparse = {}
sparse[1000000000] = 'far'
rec(sparse[1000000000])
rec(sparse[7])
local zero = 0
local negative = -1
rec(sparse[zero])
rec(sparse[negative])

local fractional = {}
fractional[1.5] = 'half'
local onePointFive = 1.5
rec(fractional[onePointFive])
rec(fractional[1.5])

local fallback = setmetatable({}, {
    __index = function(_, key)
        return 'miss:' .. tostring(key)
    end
})
local key = 1
rec(fallback[key])
key = 2
rec(fallback[key])
rec(fallback[3])

local nilTable = {}
nilTable[1] = false
nilTable[1] = nil
local nilKey = 1
rec(nilTable[nilKey])
rec(nilTable[2])

local nested = { marker = 'nested' }
values[1] = nested
rec(values[1].marker)
values[1] = 10

local function getValues()
    return values
end
local function getIndex()
    return 2
end
rec(getValues()[1])
rec(getValues()[getIndex()])
rec(values[getIndex()])

local function getPair()
    return values, 3
end
local pairTable, pairIndex = getPair()
rec(pairTable[pairIndex])

local named = { count = 7, label = 'first' }
rec(named.count)
rec(named.label)
local namedTotal = 0
for n = 1, 3 do
    namedTotal = namedTotal + named.count
end
rec(namedTotal)
named.count = 9
rec(named.count)
named.label = nil
rec(named.label)
rec(named.missing)
local namedFallback = setmetatable({}, {
    __index = function(_, field)
        return 'field:' .. tostring(field)
    end
})
rec(namedFallback.alpha)
rec(namedFallback.beta)
rec(namedFallback[1])
local function getNamed()
    return named
end
rec(getNamed().count)
rec(getNamed().missing)

local summary = table.concat(out, '|')
print(summary)
return summary
