-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local out = {}
local function rec(value)
    out[#out + 1] = tostring(value)
end

local function args4(a, b, c, d)
    return tostring(a) .. ':' .. tostring(b) .. ':' .. tostring(c) .. ':' .. tostring(d)
end
rec(args4(1, 2, 3, 4))
rec(args4(1, 2, 3))

local function sum4(a, b, c, d)
    return a + b + c + d
end
local function fourValues()
    return 10, 20, 30, 40
end
rec(sum4(fourValues()))
rec(sum4(1, 2, 3, 4))

local function varargs4(a, b, c, d, ...)
    return tostring(a) .. tostring(b) .. tostring(c) .. tostring(d) .. tostring(select('#', ...))
end
rec(varargs4(1, 2, 3, 4, 5, 6))

local function lessThan(a, b)
    return a < b
end
local function lessEq(a, b)
    return a <= b
end
local function equalTo(a, b)
    return a == b
end
rec(lessThan(1, 2))
rec(lessThan(2, 1))
rec(lessEq(2, 2))
rec(lessEq(3, 2))
rec(equalTo('x', 'x'))
rec(equalTo(1, '1'))

local calls = 0
local function move(n, src, dst, via)
    if n > 0 then
        calls = calls + 1
        move(n - 1, src, via, dst)
        move(n - 1, via, dst, src)
    end
end
move(3, 1, 2, 3)
rec(calls)

local function noReturn() end
local result = noReturn()
rec(result == nil)

local function classify(a, b)
    if a < b then
        return 'lt'
    end
    if a <= b then
        return 'le'
    end
    if a == b then
        return 'eq'
    end
    return 'other'
end
rec(classify(1, 2))
rec(classify(2, 2))
rec(classify(3, 2))

local summary = table.concat(out, "|")
print(summary)
return summary
