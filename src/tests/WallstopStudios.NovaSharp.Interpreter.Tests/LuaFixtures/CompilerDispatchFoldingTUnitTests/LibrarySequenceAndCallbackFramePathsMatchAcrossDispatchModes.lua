-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local parts = {}
local function add(name, value)
    parts[#parts + 1] = name .. "=" .. tostring(value)
end

local ordered = { 5, 1, 4, 2, 3 }
table.sort(ordered, function(left, right)
    return left < right
end)
add("sorted", table.concat(ordered, ","))

local words = { "delta", "alpha", "charlie" }
table.sort(words)
add("words", table.concat(words, "|"))

local sequence = { "b", "d" }
table.insert(sequence, 1, "a")
table.insert(sequence, 3, "c")
table.remove(sequence, 2)
add("sequence", table.concat(sequence, ","))

local unpackValues = table.unpack or unpack
local first, second, third = unpackValues({ 7, 8, 9 })
add("unpack", first .. "-" .. second .. "-" .. third)

local moved = { 1, 2, 3 }
if table.move then
    table.move(moved, 1, 3, 1, moved)
end
add("moved", table.concat(moved, ","))

local seen = {}
local replaced, replacedCount = string.gsub("a1b2", "(%a)(%d)", function(letter, digit)
    seen[#seen + 1] = letter .. digit
    return digit .. letter
end)
add("gsub", replaced .. ":" .. replacedCount .. ":" .. table.concat(seen, ","))

local mapped = string.gsub("x1y2", "(%a)(%d)", {
    x1 = "X",
    y2 = "Y",
})
add("gsub-table", mapped)

local function pair()
    return "p", 7
end
add("format", string.format("[%s:%d]", pair()))

local proxy = setmetatable({}, {
    __tostring = function()
        return string.format("%s", "deep")
    end,
})
if _VERSION == "Lua 5.1" then
    add("proxy", tostring(proxy))
else
    add("proxy", string.format("%s", proxy))
end

local gsubOk, gsubError = pcall(string.gsub, "a", "a", function()
    error("gsub-boom")
end)
local sortOk, sortError = pcall(table.sort, { 3, 1, 2 }, function()
    error("sort-boom")
end)
add(
    "errors",
    tostring(gsubOk)
        .. ":"
        .. tostring(gsubError ~= nil)
        .. ":"
        .. tostring(sortOk)
        .. ":"
        .. tostring(sortError ~= nil)
)

local summary = table.concat(parts, "|")
print(summary)
return summary
