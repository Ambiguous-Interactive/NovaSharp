-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local parts = {}
local function add(label, value)
    parts[#parts + 1] = label .. "=" .. tostring(value)
end

local neverStarted = coroutine.create(function()
    return "never"
end)
add("neverStatus", coroutine.status(neverStarted))

local once = coroutine.create(function(a)
    return a + 1
end)
local okOnce, valueOnce = coroutine.resume(once, 41)
add("once", tostring(okOnce) .. ":" .. tostring(valueOnce))

local yielded = coroutine.create(function(a)
    local received = coroutine.yield(a * 2)
    return received + 3
end)
local okYield, first = coroutine.resume(yielded, 5)
local okFinish, second = coroutine.resume(yielded, 7)
add(
    "yield",
    tostring(okYield)
        .. ":"
        .. tostring(first)
        .. ":"
        .. tostring(okFinish)
        .. ":"
        .. tostring(second)
)

local wrapped = coroutine.wrap(function()
    coroutine.yield("wrapped-1")
    return "wrapped-2"
end)
add("wrap", tostring(wrapped()) .. ":" .. tostring(wrapped()))

local dead = coroutine.create(function()
    return 1
end)
coroutine.resume(dead)
local okDead = coroutine.resume(dead)
add("dead", tostring(okDead) .. ":" .. coroutine.status(dead))

local summary = table.concat(parts, "|")
print(summary)
return summary
