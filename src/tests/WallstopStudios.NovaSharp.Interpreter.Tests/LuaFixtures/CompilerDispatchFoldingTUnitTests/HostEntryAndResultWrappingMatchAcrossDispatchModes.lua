-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local parts = {}
local function add(name, value)
    parts[#parts + 1] = name .. "=" .. tostring(value)
end

local function none() end
local function one(x)
    return x + 1
end
local function two(a, b)
    return a * 10 + b
end
local function three(a, b, c)
    return a + b + c
end
local function multi()
    return "first", 2, 3
end
local function tail(n, acc)
    if n <= 0 then
        return acc
    end
    return tail(n - 1, acc + n)
end
local function sum(...)
    local total = 0
    for i = 1, select("#", ...) do
        total = total + select(i, ...)
    end
    return total
end

add("arities", tostring(one(41)) .. "," .. tostring(two(4, 2)) .. "," .. tostring(three(2, 3, 4)))
local noneValue = none()
add("none", tostring(noneValue))
add("multi", tostring((multi())))
local first, second, third = multi()
add("multiAll", tostring(first) .. ":" .. tostring(second) .. ":" .. tostring(third))
add("tail", tail(30, 0))
add("varargs", sum(1, 2, 3, 4, 5))

local co = coroutine.create(function(a, b)
    local x, y = coroutine.yield(a + b, a - b)
    return x * y, "done"
end)
local ok1, y1, y2 = coroutine.resume(co, 10, 4)
local ok2, y3, y4 = coroutine.resume(co, 3, 5)
add(
    "coro",
    tostring(ok1)
        .. ":"
        .. tostring(y1)
        .. ":"
        .. tostring(y2)
        .. "|"
        .. tostring(ok2)
        .. ":"
        .. tostring(y3)
        .. ":"
        .. tostring(y4)
        .. "|"
        .. coroutine.status(co)
)

local ok, err = pcall(function()
    error("host-entry-boom", 0)
end)
add("pcall", tostring(ok) .. ":" .. tostring(tostring(err) == "host-entry-boom"))

local summary = table.concat(parts, "|")
print(summary)
return summary
