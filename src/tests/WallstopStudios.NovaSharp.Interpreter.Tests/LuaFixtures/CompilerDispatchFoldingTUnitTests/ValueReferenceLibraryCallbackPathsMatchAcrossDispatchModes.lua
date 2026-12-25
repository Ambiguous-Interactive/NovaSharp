-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local alphabet = "abcdefghijklmnopqrstuvwxyz"
local shuffled = {}
for index = 1, #alphabet do
    local position = ((index * 7) % #alphabet) + 1
    shuffled[index] = alphabet:sub(position, position)
end
table.sort(shuffled)
local sortedLetters = table.concat(shuffled)

local numbers = {}
for index = 1, 24 do
    numbers[index] = (index * 11) % 25
end
table.sort(numbers)
local sortedNumbers = table.concat(numbers, ",")

local function reverseOrder(left, right)
    return left > right
end
local reversed = {}
for index = 1, 24 do
    reversed[index] = numbers[index]
end
table.sort(reversed, reverseOrder)
local reversedNumbers = table.concat(reversed, ",")

local input = "a1 b2 c3 d4 e5 f6"
local function replace(letter, digit)
    return digit .. letter
end
local replaced, replacedCount = string.gsub(input, "(%a)(%d)", replace)
local limited, limitedCount = string.gsub(input, "(%a)(%d)", replace, 2)

local lookup = setmetatable({ a1 = "A", c3 = 33 }, {
    __index = function(_, key)
        if key == "e5" then
            return "E"
        end
        if key == "f6" then
            return false
        end
        return nil
    end,
})
local tableReplaced, tableCount = string.gsub(input, "%a%d", lookup)

local result = table.concat({
    sortedLetters,
    sortedNumbers,
    reversedNumbers,
    replaced,
    replacedCount,
    limited,
    limitedCount,
    tableReplaced,
    tableCount,
}, "|")
print(result)
return result
