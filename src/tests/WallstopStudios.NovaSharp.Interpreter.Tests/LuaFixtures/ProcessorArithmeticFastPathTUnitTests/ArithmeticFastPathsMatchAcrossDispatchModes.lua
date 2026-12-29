-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local out = {}
local function rec(value)
    out[#out + 1] = tostring(value)
end
local function check(name, value)
    out[#out + 1] = name .. ':' .. tostring(value)
end

-- Use locals so the operators execute at runtime instead of constant folding.
local a, b = 7, 3
rec(a + b)
rec(a - b)
rec(a * b)
check('div', a / b == 7 / 3)

local x, y = 7.5, 2.5
check('fadd', x + y == 10)
check('fsub', x - y == 5)
check('fmul', x * y == 18.75)
check('fdiv', x / y == 3)

local i, f = 5, 2.5
check('mixadd', i + f == 7.5)
check('mixsub', i - f == 2.5)
check('mixmul', i * f == 12.5)
check('mixdiv', i / f == 2)

rec(b + 2)
rec(b * 4)
rec(a - 9)
check('litfadd', x + 2 == 9.5)
check('litsub', x - 2 == 5.5)
check('litmul', x * 2 == 15)
check('litdiv', x / 2 == 3.75)
check('litmixadd', i + 2.5 == 7.5)
check('litmixsub', i - 2.5 == 2.5)
check('litmixmul', i * 2.5 == 12.5)
check('litmixdiv', i / 4 == 1.25)

if math.maxinteger then
    check('wrapadd', math.maxinteger + 1 == math.mininteger)
    check('wrapsub', math.mininteger - 1 == math.maxinteger)
    check('wrapmul', math.maxinteger * 2 == -2)
else
    check('wrapadd', 'skip')
    check('wrapsub', 'skip')
    check('wrapmul', 'skip')
end

check('inf', 1 / 0 > 0)
check('nan', 0 / 0 ~= 0 / 0)

local metaCalls = 0
local meta = setmetatable({}, {
    __add = function()
        metaCalls = metaCalls + 1
        return 40
    end,
    __sub = function()
        metaCalls = metaCalls + 1
        return 41
    end,
    __mul = function()
        metaCalls = metaCalls + 1
        return 42
    end,
    __div = function()
        metaCalls = metaCalls + 1
        return 43
    end,
})
rec(meta + 1)
rec(1 + meta)
rec(meta - 2)
rec(2 - meta)
rec(meta * 2)
rec(2 * meta)
rec(meta / 2)
rec(2 / meta)
check('meta', metaCalls)

local summary = table.concat(out, '|')
print(summary)
return summary
