-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local out = {}
local function rec(value)
    out[#out + 1] = tostring(value)
end

local function lt(a, b)
    return a < b
end
local function le(a, b)
    return a <= b
end
local function eq(a, b)
    return a == b
end

rec(lt(1, 2))
rec(lt(2, 1))
rec(lt(1, 1))
rec(le(1, 2))
rec(le(2, 2))
rec(le(3, 2))
rec(eq(1, 1))
rec(eq(1, 2))
rec(eq('a', 'a'))
rec(eq('a', 'b'))
rec(eq(true, true))
rec(eq(false, true))
rec(eq(nil, nil))
rec(eq(1, '1'))
rec('a' < 'b')
rec('b' <= 'b')

local function classify(n)
    if n < 2 then
        return 'lt'
    end
    if n <= 2 then
        return 'le'
    end
    if n == 3 then
        return 'eq'
    end
    if n > 6 then
        return 'gt'
    end
    return 'other'
end
for _, n in ipairs({ 0, 1, 2, 3, 4, 7 }) do
    rec(classify(n))
end

local function fib(n)
    if n < 2 then
        return n
    end
    return fib(n - 1) + fib(n - 2)
end
rec(fib(10))

local function one(a)
    return tostring(a)
end
rec(one(1))
rec(one('x'))
rec(one(true))
rec(one())
rec(one(nil))

local function two(a, b)
    return tostring(a) .. ':' .. tostring(b)
end
rec(two(1, 2))
rec(two(1))
rec(two())
rec(two(1, 2, 3))

local function pair()
    return 10, 20
end
rec(two(pair()))
rec(one(pair()))

local comparisonMeta = {
    __lt = function(a, b)
        return a.v < b.v
    end,
    __le = function(a, b)
        return a.v <= b.v
    end,
    __eq = function(a, b)
        return a.v == b.v
    end,
}
local first = setmetatable({ v = 1 }, comparisonMeta)
local second = setmetatable({ v = 2 }, comparisonMeta)
local firstAgain = setmetatable({ v = 1 }, comparisonMeta)
rec(first < second)
rec(second < first)
rec(first <= firstAgain)
rec(first == firstAgain)
rec(first == second)

local summary = table.concat(out, '|')
print(summary)
return summary
