-- @lua-versions: 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false

local log = {}
local function closer(name)
    return setmetatable({}, {
        __close = function()
            log[#log + 1] = "close" .. name
        end,
    })
end

for i = 1, 3 do
    local value <close> = closer(i)
    log[#log + 1] = "body" .. i
end

for i = 1, 3 do
    local value <close> = closer("b" .. i)
    if i == 2 then
        break
    end
end

local expected = "body1,close1,body2,close2,body3,close3,closeb1,closeb2"
assert(table.concat(log, ",") == expected, table.concat(log, ","))
