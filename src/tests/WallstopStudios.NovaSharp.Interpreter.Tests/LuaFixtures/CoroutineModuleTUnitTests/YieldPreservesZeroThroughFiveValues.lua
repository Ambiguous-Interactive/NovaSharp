-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
local unpack = table.unpack or unpack

local function pack(...)
    return { n = select('#', ...), ... }
end

local co = coroutine.create(function()
    local resumed = {}
    for n = 0, 5 do
        local values = {}
        for i = 1, n do
            values[i] = i * 10
        end
        local reply = pack(coroutine.yield(unpack(values)))
        local replyText = {}
        for i = 1, reply.n do
            replyText[i] = tostring(reply[i])
        end
        resumed[#resumed + 1] = tostring(n) .. ":" .. table.concat(replyText, ",")
    end
    return table.concat(resumed, ";")
end)

local out = {}
for step = 1, 7 do
    local result = pack(coroutine.resume(co, step))
    local parts = {}
    for i = 1, result.n do
        parts[i] = tostring(result[i])
    end
    out[#out + 1] = table.concat(parts, ",")
end
return table.concat(out, "|")
