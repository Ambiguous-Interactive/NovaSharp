-- @lua-versions: 5.1, 5.2, 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false

local function exec_incr(n)
    local total = 0
    for i = 1, n do
        total = total + i
    end
    return total
end

assert(exec_incr(256) == 32896)

local function one_result_inner(x)
    return x + 1
end

local function one_result(x)
    local value = one_result_inner(x)
    return value
end

assert(one_result(41) == 42)

local function table_get_set(t, n)
    local total = 0
    for i = 1, n do
        local value = t[i]
        t[i] = value + 1
        total = total + value
    end
    return total
end

local values = {}
for i = 1, 64 do
    values[i] = i
end

assert(table_get_set(values, 64) == 2080)
for i = 1, 64 do
    assert(values[i] == i + 1)
end

local co = coroutine.create(function()
    while true do
        coroutine.yield(1)
    end
end)

for _ = 1, 64 do
    local ok, value = coroutine.resume(co)
    assert(ok)
    assert(value == 1)
end

print("PASS")
