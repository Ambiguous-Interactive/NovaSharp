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

return table.concat(out, "|")
