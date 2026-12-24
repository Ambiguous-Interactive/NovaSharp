-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local co = coroutine.create(function()
    coroutine.yield("a", "b", "c", "d", "e")
    coroutine.yield("only")
    coroutine.yield()
    coroutine.yield("x", "y")
    return "done"
end)

local function snapshot(...)
    local count = select("#", ...)
    local parts = { tostring(count) }
    for i = 1, count do
        parts[#parts + 1] = tostring(select(i, ...))
    end
    return table.concat(parts, "|")
end

local out = {}
for _ = 1, 5 do
    out[#out + 1] = snapshot(coroutine.resume(co))
end
out[#out + 1] = coroutine.status(co)
local joined = table.concat(out, "\n")

local co2 = coroutine.create(function()
    local function items(...)
        return ...
    end
    coroutine.yield(items("p", "q", "r", "s", "t"))
    coroutine.yield(items("one"))
    coroutine.yield(items())
    coroutine.yield("head", items("u", "v"))
    return "done2"
end)
local out2 = {}
for _ = 1, 5 do
    out2[#out2 + 1] = snapshot(coroutine.resume(co2))
end
out2[#out2 + 1] = coroutine.status(co2)
local joined2 = table.concat(out2, "\n")

print(joined)
print(joined2)
local combined = joined .. "\n---\n" .. joined2
return combined
