-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Tree/Expressions/BinaryOperatorExpressionTUnitTests.cs:ConcatChainsMatchReference
-- @test: BinaryOperatorExpressionTUnitTests.ConcatChainsMatchReference

local hasIntegers = math.type ~= nil

assert('a' .. 2 .. 3.0 .. 'd' .. 5 == ('a2' .. (hasIntegers and '3.0' or '3') .. 'd5'), 'flat chain')
assert(('a' .. 'b') .. ('c' .. 'd') == 'abcd', 'grouped chain')
assert('a' .. ('b' .. ('c' .. 'd')) == 'abcd', 'nested chain')
assert('a' .. 'b' .. 'c' .. 'd' .. 'e' .. 'f' == 'abcdef', 'six operands')

local long = '1' .. '2' .. '3' .. '4' .. '5' .. '6' .. '7' .. '8' .. '9' .. '10' .. '11' .. '12' .. '13' .. '14' .. '15' .. '16' .. '17' .. '18' .. '19' .. '20' .. '21' .. '22' .. '23' .. '24' .. '25' .. '26' .. '27' .. '28' .. '29' .. '30' .. '31' .. '32' .. '33' .. '34' .. '35' .. '36' .. '37' .. '38' .. '39' .. '40'
local parts = {}
for i = 1, 40 do
    parts[i] = tostring(i)
end
assert(table.concat(parts) == long, 'long scalar run')

local function first() return 'one', 'two' end
local function second() return 'three', 'four' end
assert(first() .. second() == 'onethree', 'call adjustment')

local log = {}
local mt = {
    __concat = function(l, r)
        local ln = type(l) == 'table' and l.name or tostring(l)
        local rn = type(r) == 'table' and r.name or tostring(r)
        log[#log + 1] = ln .. ':' .. rn
        return setmetatable({ name = ln .. rn }, mt)
    end,
}
local a = setmetatable({ name = 'a' }, mt)
local b = setmetatable({ name = 'b' }, mt)
local c = setmetatable({ name = 'c' }, mt)
local result = a .. b .. c
assert(result.name == 'abc', 'metamethod chain result')
assert(table.concat(log, ',') == 'b:c,a:bc', 'metamethod chain order')

local ok, err = pcall(function() return 'x' .. {} end)
assert(not ok, 'table operand raises')
assert(tostring(err):match('attempt to concatenate a table value'), 'table operand error')
