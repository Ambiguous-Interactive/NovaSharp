-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local function capture(...)
    local count = select("#", ...)
    local out = tostring(count)
    for i = 1, count do
        out = out .. ":" .. tostring(select(i, ...))
    end
    return out
end

local function one(value)
    return value + 1
end

local function zero()
    return 7
end

local function add(a, b, c)
    return a * 100 + b * 10 + c
end

local function pack(a, ...)
    local values = { ... }
    return a, #values, values[1], values[3]
end

local function two()
    return 4, 5
end

local function none() end

local function dot(a, b)
    return a .. b
end

local results = {}
local function addResult(value)
    results[#results + 1] = tostring(value)
end

addResult(capture(one(41)))
addResult(capture(zero()))
addResult(capture(add(1, 2, 3)))
addResult(capture(pack(9, "x", "y", "z")))
addResult(capture(pack(two())))
addResult(capture(pack(none())))
addResult(dot("a", "b"))

-- Numeric loops exercise the fused scope clear, one-parameter calls, and
-- immediate closures over the per-iteration local.
local sum = 0
local captured = 0
for i = 1, 5 do
    local doubled = i * 2
    sum = sum + doubled
    captured = captured + (function()
        return doubled
    end)()
end
addResult(sum)
addResult(captured)

-- Array and sparse integer table writes exercise both storage routes.
local tableValue = {}
for i = 1, 8 do
    tableValue[i] = i * 3
end
tableValue[2] = tableValue[2] + 1
tableValue[100] = 5
tableValue[100] = tableValue[100] + 7
tableValue[1000] = 9
tableValue[1] = nil
local entries = 0
for _ in pairs(tableValue) do
    entries = entries + 1
end
addResult(entries)
addResult(tableValue[2])
addResult(tableValue[100])
addResult(tableValue[1000])

local redirected = 0
local target = setmetatable(
    {},
    {
        __newindex = function(tbl, key, value)
            rawset(tbl, key, value + 1)
            redirected = redirected + 1
        end,
    }
)
target[500] = 10
target[500] = 20
addResult(redirected)
addResult(target[500])

-- Coroutine yields cover empty, inline, spilled, expanded, and discarded
-- return-value shapes through the call-argument view and yield request.
local coroutineValue = coroutine.create(function()
    coroutine.yield()
    coroutine.yield(1, 2)
    coroutine.yield(1, 2, 3, 4, 5, 6)
    coroutine.yield(two())
    coroutine.yield(none())
    return "done"
end)
local yields = {}
for _ = 1, 6 do
    yields[#yields + 1] = capture(select(2, coroutine.resume(coroutineValue)))
end
addResult(table.concat(yields, "|"))

local result = table.concat(results, "|")
print(result)
return result
