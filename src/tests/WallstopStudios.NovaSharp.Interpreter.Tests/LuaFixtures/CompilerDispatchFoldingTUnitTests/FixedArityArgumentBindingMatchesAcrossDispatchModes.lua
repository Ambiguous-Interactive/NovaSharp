-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local out = {}
local function rec(value)
    out[#out + 1] = tostring(value)
end

local function four(a, b, c, d)
    return tostring(a) .. ":" .. tostring(b) .. ":" .. tostring(c) .. ":" .. tostring(d)
end

local function three(a, b, c)
    return (a or 0) + (b or 0) + (c or 0)
end

rec(four(1, 2, 3, 4))
rec(four("a", "b", "c", "d"))
rec(four(true, false, nil, 0))
rec(four(1, 2, 3))
rec(three(10, 20, 30))
rec(three(10, 20))
rec(three())

local function makeCollector(x, y, z, w)
    return function()
        return tostring(x) .. tostring(y) .. tostring(z) .. tostring(w)
    end
end
rec(makeCollector(1, 2, 3, 4)())
rec(makeCollector("a", "b", "c", "d")())

local function multi()
    return 10, 20, 30, 40
end
rec(four(multi()))
rec(four(1, multi()))

local function varargs(a, b, c, d, ...)
    return tostring(a)
        .. ":"
        .. tostring(b)
        .. ":"
        .. tostring(c)
        .. ":"
        .. tostring(d)
        .. ":"
        .. tostring(select("#", ...))
end
rec(varargs(1, 2, 3, 4, 5, 6))
rec(varargs(1, 2, 3))

local summary = table.concat(out, "|")
print(summary)
return summary
