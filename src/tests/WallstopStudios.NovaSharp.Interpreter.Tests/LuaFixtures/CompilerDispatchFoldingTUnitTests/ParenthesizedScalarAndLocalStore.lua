-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local function multi()
    return 1, 2, 3
end

local a, b, c = multi()
assert(a == 1 and b == 2 and c == 3)

local single = (multi())
assert(single == 1)
assert(select("#", (multi())) == 1)
assert(select("#", multi()) == 3)

local function vararg(...)
    local first = (...)
    return first, select("#", (...))
end

local first, count = vararg(10, 20, 30)
assert(first == 10 and count == 1)

local x = 1
assert(x == 1)
x = (multi())
assert(x == 1)

local function parenthesizedArithmetic(value)
    return ((value + 1) * (value - 1))
end

assert(parenthesizedArithmetic(3) == 8)
assert((multi()) + 1 == 2)

local counter = 0
local function bump()
    counter = counter + 1
    return counter
end

local firstBump = bump()
local secondBump = bump()
assert(firstBump == 1 and secondBump == 2 and counter == 2)

local tableValue = { (multi()) }
assert(#tableValue == 1 and tableValue[1] == 1)

local function passthrough(...)
    return ...
end

local p, q = passthrough(7, 8)
assert(p == 7 and q == 8)
local r = (passthrough(7, 8))
assert(r == 7)

local nested = ((((multi()))))
assert(nested == 1)

print("ok")
return "ok"
