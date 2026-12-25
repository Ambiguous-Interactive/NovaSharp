-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local values = { 9, 3, 7, 1, 5, 2, 8, 4, 6, 10, 16, 12, 14, 11, 15, 13 }
table.sort(values, function(left, right)
    return left < right
end)
local comparatorSorted = table.concat(values, ",")

local plain = { 13, 4, 15, 2, 11, 7, 9, 1, 16, 6, 14, 3, 10, 8, 12, 5 }
table.sort(plain)
local plainSorted = table.concat(plain, ",")

local boxComparison = setmetatable({}, {
    __call = function(_, left, right)
        return left.value < right.value
    end,
})
local boxMetatable = { __lt = boxComparison }
local function boxed(value)
    return setmetatable({ value = value }, boxMetatable)
end

local boxes = { boxed(4), boxed(1), boxed(3), boxed(2) }
table.sort(boxes)
local boxedOrdered = {}
for i = 1, #boxes do
    boxedOrdered[i] = boxes[i].value
end
local boxedSorted = table.concat(boxedOrdered, ",")

local function replace(letter, digit)
    return digit .. letter
end

local replaced, replacedCount = string.gsub("a1 b2 c3 d4", "(%a)(%d)", replace)
local limited, limitedCount = string.gsub("a1 b2 c3", "(%a)(%d)", replace, 2)
local byTable = string.gsub("a1 b2 c3", "%a%d", { a1 = "X", c3 = "Z" })
local anchored = string.gsub("aaa", "^a", "b")

local obj = setmetatable({ value = 17 }, {
    __tostring = function(self)
        return "v=" .. tostring(self.value)
    end,
})
local formatted
if _VERSION == "Lua 5.1" then
    formatted = "[" .. tostring(obj) .. "]"
else
    formatted = string.format("[%s]", obj)
end

local stringMetatable = debug.getmetatable("")
local originalStringToString = rawget(stringMetatable, "__tostring")
rawset(stringMetatable, "__tostring", function(value)
    return "STR(" .. value .. ")"
end)
local stringOverride = string.format("%s", "abc")
rawset(stringMetatable, "__tostring", originalStringToString)

local results = {
    comparatorSorted,
    plainSorted,
    boxedSorted,
    replaced,
    replacedCount,
    limited,
    limitedCount,
    byTable,
    anchored,
    formatted,
    stringOverride,
}
local summary = table.concat(results, "|")
print(summary)
return summary
