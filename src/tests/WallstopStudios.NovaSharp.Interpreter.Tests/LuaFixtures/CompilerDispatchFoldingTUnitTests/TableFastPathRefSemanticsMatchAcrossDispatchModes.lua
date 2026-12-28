-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local out = {}
local function rec(value)
    out[#out + 1] = tostring(value)
end

-- Named and bracket-string reads cover hit, missing, present-nil, and fallback paths.
local direct = { alpha = 1, beta = 2, nilled = nil }
rec(direct.alpha)
rec(direct["beta"])
rec(direct.missing)
rec(direct["missing"])
rec(direct.nilled)
rec(direct["nilled"])

local lookups = {}
local fallback = setmetatable({}, {
    __index = function(_, key)
        lookups[#lookups + 1] = "get:" .. tostring(key)
        return "fallback:" .. tostring(key)
    end,
    __newindex = function(_, key, value)
        lookups[#lookups + 1] = "set:" .. tostring(key) .. ":" .. tostring(value)
        rawset(_, key, value)
    end,
})
rec(fallback.alpha)
rec(fallback["beta"])
rec(fallback.alpha)
fallback.alpha = 10
fallback["beta"] = 20
rec(fallback.alpha)
rec(fallback["beta"])
rec(table.concat(lookups, ","))

-- Integer table writes cover existing scalar updates, nil writes, and re-inserts.
local numbers = {}
for i = 1, 6 do
    numbers[i] = i
end
rec(numbers[1])
rec(numbers[6])
rec(numbers[7])
numbers[5] = { value = 7 }
rec(numbers[5].value)
numbers[5] = { value = 13 }
rec(numbers[5].value)
numbers[2] = "two"
numbers[3] = 3.5
numbers[4] = nil
rec(numbers[2])
rec(numbers[3])
rec(numbers[4])
numbers[4] = 44
rec(numbers[4])
numbers[9] = 99
rec(numbers[9])
rec(#numbers)

-- Replacing a NaN entry invalidates the cached length like a missing border.
local nan = 0 / 0
local bordered = { 1, nan, 3 }
local before = #bordered
bordered[2] = 2
local after = #bordered
rec(before)
rec(after)
rec(bordered[2])

-- Table-valued writes still update owned references through the fast path.
local nested = { child = { value = 5 } }
rec(nested.child.value)
nested.child = { value = 9 }
rec(nested.child.value)

-- Integer-keyed writes respect __newindex on missing keys and bypass it on
-- existing keys without changing table storage semantics.
local integerMetaCalls = {}
local integerFallback = setmetatable({ [1] = 1 }, {
    __newindex = function(target, key, value)
        integerMetaCalls[#integerMetaCalls + 1] = tostring(key) .. ":" .. tostring(value)
        rawset(target, key, value)
    end,
})
integerFallback[1] = 2
integerFallback[2] = 3
integerFallback[2] = 4
integerFallback[3] = nil
rec(integerFallback[1])
rec(integerFallback[2])
rec(integerFallback[3])
rec(table.concat(integerMetaCalls, ","))

local dynamicMetaCalls = {}
local dynamicFallback = setmetatable({}, {
    __newindex = function(_, key, value)
        dynamicMetaCalls[#dynamicMetaCalls + 1] = tostring(key) .. ":" .. tostring(value)
    end,
})
local dynamicKey = 2
dynamicFallback[dynamicKey] = 3
rec(table.concat(dynamicMetaCalls, ","))

local dynamicRaw = {}
dynamicKey = 1
dynamicRaw[dynamicKey] = 10
dynamicKey = 2
dynamicRaw[dynamicKey] = 20
dynamicKey = 3
dynamicRaw[dynamicKey] = 30
rec(#dynamicRaw)
dynamicKey = 2
dynamicRaw[dynamicKey] = nil
rec(dynamicRaw[2])
dynamicKey = 2
dynamicRaw[dynamicKey] = 22
rec(dynamicRaw[2])
rec(#dynamicRaw)
dynamicKey = 4
dynamicRaw[dynamicKey] = 40
rec(#dynamicRaw)

local sparse = {}
for i = 1, 5 do
    sparse[i] = i * 2
end
sparse[3] = nil
sparse[7] = 14
local sparseKeys = {}
for key, value in pairs(sparse) do
    sparseKeys[#sparseKeys + 1] = tostring(key) .. "=" .. tostring(value)
end
table.sort(sparseKeys)
rec(table.concat(sparseKeys, ","))
sparse[2] = "text"
sparse[4] = 4.5
rec(sparse[2])
rec(sparse[4])
rec(sparse[5])
local compact = { 1, 2, 3 }
rec(#compact)
compact[4] = 4
rec(#compact)
compact[4] = nil
rec(#compact)

return table.concat(out, "|")
