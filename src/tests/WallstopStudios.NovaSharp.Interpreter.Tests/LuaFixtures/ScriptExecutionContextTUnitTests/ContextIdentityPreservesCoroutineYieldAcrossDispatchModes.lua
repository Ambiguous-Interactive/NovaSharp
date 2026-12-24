-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local events = {}

if captureContext then
    captureContext()
end

local function pack(...)
    return { n = select("#", ...), ... }
end

local function capture(values)
    local parts = { tostring(values.n) }
    for index = 1, values.n do
        parts[#parts + 1] = tostring(values[index])
    end
    return table.concat(parts, ":")
end

local co = coroutine.create(function(value)
    events[#events + 1] = "start:" .. tostring(value)
    local resumed = coroutine.yield("first", value + 1)
    events[#events + 1] = "middle:" .. tostring(resumed)
    local final = coroutine.yield("second")
    events[#events + 1] = "end:" .. tostring(final)
    return "done", value
end)

local r1 = pack(coroutine.resume(co, 7))
local r2 = pack(coroutine.resume(co, "back"))
local r3 = pack(coroutine.resume(co, 9))
local r4 = pack(coroutine.resume(co))
events[#events + 1] = "r1:" .. capture(r1)
events[#events + 1] = "r2:" .. capture(r2)
events[#events + 1] = "r3:" .. capture(r3)
events[#events + 1] = "r4:" .. capture(r4)

local summary = table.concat(events, "|")
print(summary)
return summary
