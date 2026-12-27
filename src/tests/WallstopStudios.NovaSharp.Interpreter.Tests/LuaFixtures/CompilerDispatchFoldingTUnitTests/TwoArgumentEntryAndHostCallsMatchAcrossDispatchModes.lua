-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local parts = {}
local function add(name, value)
    parts[#parts + 1] = name .. "=" .. tostring(value)
end

local function two(a, b)
    return a, b
end

local function twoVararg(a, b, ...)
    return a, b, select("#", ...)
end

local function recursive(n, acc)
    if n == 0 then
        return acc
    end
    return recursive(n - 1, acc + n)
end

local object = { base = 10 }
function object:combine(a, b)
    return self.base + (a or 0) + (b or 0)
end

local function multi()
    return 4, 5, 6
end

local function pair(a, b)
    return tostring(a) .. ":" .. tostring(b)
end

local function none()
end

add("zero", pair(two()))
add("one", pair(two(1)))
add("two", pair(two(1, 2)))
add("nil", pair(two(nil, 2)))
add("extra", pair(two(1, 2, 3)))
add("tuple", pair(two(1, multi())))
add("tupleFirst", pair(two(multi(), 2)))
add("voidFirst", pair(two(none(), 2)))
add("vararg", table.concat({ twoVararg("a", "b", 7, 8) }, ":"))
add("varargTuple", table.concat({ twoVararg("a", multi()) }, ":"))
add("method", object:combine(1, 2))
add("methodMissing", object:combine(3))
add("recursive", recursive(5, 0))

local co = coroutine.create(function(a, b)
    local x, y = coroutine.yield(a + b, a * b)
    return x .. ":" .. b
end)
local ok1, y1, y2 = coroutine.resume(co, 3, 4)
local ok2, y3 = coroutine.resume(co, "done", 0)
add(
    "coro",
    tostring(ok1) .. ":" .. y1 .. ":" .. y2 .. "|" .. tostring(ok2) .. ":" .. y3
)

local summary = table.concat(parts, ";")
print(summary)
return summary
