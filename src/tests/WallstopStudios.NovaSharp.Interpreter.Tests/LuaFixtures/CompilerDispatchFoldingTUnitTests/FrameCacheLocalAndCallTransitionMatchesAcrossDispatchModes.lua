-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
host_frame_probe_inner = function(value)
    return value + 1
end

local log = {}
local function push(value)
    log[#log + 1] = tostring(value)
end

-- Locals read and written across ordinary Lua calls.
local function leaf(x)
    local a = x + 1
    return a * 2
end

local function caller(x)
    local a = x
    local b = leaf(a)
    local c = a + b
    return c
end

push(caller(3))

-- Real tail calls replace the callee frame before the caller reads its locals.
local function tail_leaf(x)
    local bumped = x + 5
    return bumped
end

local function tail_caller(x)
    local doubled = x * 2
    return tail_leaf(doubled)
end

local function read_after_tail(x)
    local outer = x + 1
    local result = tail_caller(x)
    local after = outer + result
    return after
end

push(read_after_tail(4))

-- Upvalue stores read the current frame without changing it.
local captured = 0
local function increment_captured()
    captured = captured + 1
    return captured
end

push(increment_captured() + increment_captured())

-- Metamethod pushes and pops between local reads.
local t = setmetatable({}, {
    __index = function(_, key)
        return #key
    end,
    __newindex = function(_, key, value)
        rawset(_, key, value + 1)
    end,
    __add = function()
        return 10
    end,
})
local base = 7
t.answer = 2
push(base + t)
push(t.hello)
push(t.answer)

-- Callable-table and generic-for iterator entry push and pop frames.
local callable = setmetatable({}, {
    __call = function(_, value)
        return value + 1
    end,
})
local localBase = 5
push(callable(localBase) + localBase)

local iteratedSum = 0
for _, value in function(_, index)
    if index < 3 then
        local nextIndex = index + 1
        return nextIndex, nextIndex * 10
    end
end, nil, 0 do
    iteratedSum = iteratedSum + value
end
push(iteratedSum)

-- Coroutine resume after yield continues local reads and loop state.
local co = coroutine.create(function()
    local total = 0
    for i = 1, 4 do
        local bumped = i * 2
        total = total + bumped
        coroutine.yield(total)
    end
    return total
end)
local ok1, y1 = coroutine.resume(co)
local ok2, y2 = coroutine.resume(co)
local ok3, y3 = coroutine.resume(co)
local ok4, y4 = coroutine.resume(co)
local ok5, y5 = coroutine.resume(co)
push(ok1 and y1)
push(ok2 and y2)
push(ok3 and y3)
push(ok4 and y4)
push(ok5 and y5)

-- Error unwinding returns to a caller whose locals stay intact.
local function failingFunction()
    local marker = "unwind"
    error("boom")
end

local function catcher()
    local before = 9
    local ok, err = pcall(failingFunction)
    local after = before + (ok and 0 or 1)
    return after, string.find(tostring(err), "boom", 1, true) ~= nil
end

local a1, a2 = catcher()
push(a1)
push(a2)

-- Calls inside expressions followed by more local accesses.
local function add_pair(a, b)
    return a + b
end

local function expression(x)
    local first = x
    local second = add_pair(first, 3) + add_pair(first, 4)
    local third = second + first
    return third
end

push(expression(5))

-- Closing a to-be-closed local runs a Lua handler before local reads resume.
if _VERSION >= "Lua 5.4" then
    local closeChunk = assert((loadstring or load)([[
        local closed = 0
        local function run()
            local after = 3
            do
                local guard <close> = setmetatable({}, {
                    __close = function()
                        closed = closed + 1
                    end,
                })
            end
            return closed + after
        end
        return run()
    ]]))()
    push(closeChunk)
end

-- Host callback re-entry leaves the caller frame usable for following locals.
if host_frame_probe ~= nil then
    local hostTotal = 0
    for i = 1, 3 do
        local localBefore = i * 10
        hostTotal = hostTotal + host_frame_probe(localBefore) + localBefore
    end
    push(hostTotal)
end

local summary = table.concat(log, "|")
print(summary)
return summary
