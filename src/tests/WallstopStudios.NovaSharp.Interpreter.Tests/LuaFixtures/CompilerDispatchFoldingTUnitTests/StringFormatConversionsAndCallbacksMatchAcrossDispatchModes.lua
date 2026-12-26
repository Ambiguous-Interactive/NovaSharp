-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local log = {}
local function push(value)
    log[#log + 1] = tostring(value)
end

local object = { base = 4 }
function object:add(left, right)
    return self.base + left + right
end
push(object:add(3, 5))

local function pair()
    return "a", "b"
end
local first = pair()
local both1, both2 = pair()
push(first .. both1 .. both2)

local conversions = string.format(
    "%d|%i|%u|%o|%x|%X|%c|%.2f|%.3e|%.3g|%%|%s",
    42,
    -7,
    42,
    42,
    255,
    255,
    65,
    1.5,
    1234.5,
    0.125,
    "s"
)
push(conversions)

if _VERSION ~= "Lua 5.1" then
    push(string.format("%a|%A", 1.5, 1.5))
end

push(string.format("%q", "a\"b\\c"))
push(string.format("%5s|%-5s|%.2s", "ab", "ab", "abcdef"))

local nested = setmetatable({ value = 9 }, {
    __tostring = function(self)
        return string.format("v=%d", self.value)
    end,
})
if _VERSION == "Lua 5.1" then
    push("<" .. tostring(nested) .. ">")
else
    push(string.format("<%s>", nested))
end

local replaced, count = string.gsub("a1 b2 c3", "(%a)(%d)", function(letter, digit)
    return string.format("%s%s", digit, letter)
end)
push(replaced .. ":" .. count)

local ordered = { 4, 1, 3, 2 }
table.sort(ordered, function(left, right)
    return string.format("%d", left) < string.format("%d", right)
end)
push(table.concat(ordered, ","))

local summary = table.concat(log, "|")
print(summary)
return summary
