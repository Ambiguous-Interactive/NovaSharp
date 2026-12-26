-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local ordered = { 6, 2, 5, 1, 4, 3 }
table.sort(ordered, function(left, right)
    return left < right
end)
local ascending = table.concat(ordered, ",")

local descending = { 1, 3, 2 }
table.sort(descending, function(left, right)
    return left > right
end)

local seen = {}
local replaced, replacedCount = string.gsub("a1b2c3", "(%a)(%d)", function(letter, digit)
    seen[#seen + 1] = letter .. digit
    return digit .. letter
end)

local nested, nestedCount = string.gsub("a1b2", "(%a)(%d)", function(letter, digit)
    return string.format("%s%s", digit, letter)
end)

local tableReplaced = string.gsub("a1b2c3", "%a%d", {
    a1 = "A",
    c3 = "C",
})

local function pair()
    return "x", 9
end
local combined = string.format("%s:%d", pair())
local primitives = string.format("%s:%d|%5s|%-5s", "x", 9, "y", "z")

local function tailFormat(value)
    return string.format("tail:%s", value)
end

local object = setmetatable({ name = "alpha", value = 7 }, {
    __tostring = function(self)
        return string.format("%s=%d", self.name, self.value)
    end,
})
local objectText
if _VERSION == "Lua 5.1" then
    objectText = "[" .. tostring(object) .. "]"
else
    objectText = "[" .. string.format("%s", object) .. "]"
end

local gsubOk, gsubError = pcall(string.gsub, "abc", "a", function()
    error("gsub-failure")
end)
local sortOk, sortError = pcall(table.sort, { 3, 1, 2 }, function()
    error("sort-failure")
end)

local results = {
    ascending,
    table.concat(descending, ","),
    replaced,
    replacedCount,
    table.concat(seen, ","),
    nested,
    nestedCount,
    tableReplaced,
    combined,
    primitives,
    tailFormat("7"),
    objectText,
    tostring(gsubOk) .. ":" .. tostring(string.find(gsubError, "gsub-failure", 1, true) ~= nil),
    tostring(sortOk) .. ":" .. tostring(string.find(sortError, "sort-failure", 1, true) ~= nil),
}
local summary = table.concat(results, "|")
print(summary)
return summary
