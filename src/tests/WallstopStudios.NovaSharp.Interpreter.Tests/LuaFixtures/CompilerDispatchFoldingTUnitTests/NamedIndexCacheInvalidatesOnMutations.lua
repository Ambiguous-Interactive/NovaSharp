-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local function readSlot(tableValue)
    return tableValue.slot
end

local first = { slot = "a" }
for _ = 1, 8 do
    assert(readSlot(first) == "a")
end

first.slot = "b"
assert(readSlot(first) == "b")
first.slot = nil
assert(readSlot(first) == nil)

local meta = {
    __index = function(_, key)
        return "meta:" .. tostring(key)
    end,
}
setmetatable(first, meta)
assert(readSlot(first) == "meta:slot")
meta.__index = function()
    return "meta2"
end
assert(readSlot(first) == "meta2")

first.slot = 42
assert(readSlot(first) == 42)
for key in pairs(first) do
    first[key] = nil
end
assert(readSlot(first) == "meta2")

local alternate = { slot = "alt" }
local function readBoth(left, right)
    return left.slot .. ":" .. right.slot
end
assert(readBoth(first, alternate) == "meta2:alt")
assert(readBoth(alternate, alternate) == "alt:alt")
assert(readBoth(first, alternate) == "meta2:alt")

first.slot = "back"
assert(readSlot(first) == "back")
assert(readBoth(first, alternate) == "back:alt")

local field = "slot"
local keyed = { slot = "keyed" }
for _ = 1, 20 do
    assert(keyed[field] == "keyed")
end
keyed[field] = "updated"
assert(keyed[field] == "updated")

local nested = { data = { marker = 1 }, fn = function(value) return value + 2 end }
local function readData(t)
    return t.data
end
local function readFn(t)
    return t.fn
end
for _ = 1, 8 do
    assert(readData(nested).marker == 1)
    assert(readFn(nested)(3) == 5)
end
nested.data = { marker = 2 }
assert(readData(nested).marker == 2)
rawset(nested, "data", { marker = 3 })
assert(readData(nested).marker == 3)
rawset(nested, "fn", function(value) return value + 10 end)
assert(readFn(nested)(3) == 13)
nested.fn = nil
assert(readFn(nested) == nil)

print("ok")
return "ok"
