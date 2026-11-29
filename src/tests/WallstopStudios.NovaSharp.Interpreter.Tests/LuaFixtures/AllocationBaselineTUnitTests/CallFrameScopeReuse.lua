-- @lua-versions: 5.1, 5.2, 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false

local function sum_to(n)
    local function add(value)
        return value + 1
    end

    if n == 0 then
        return 0
    end

    return add(n) + sum_to(n - 1)
end

assert(sum_to(20) == 230)

local function fib(n)
    local previous, current = 0, 1
    for _ = 1, n do
        previous, current = current, previous + current
    end
    return previous
end

assert(fib(20) == 6765)

print("PASS")
