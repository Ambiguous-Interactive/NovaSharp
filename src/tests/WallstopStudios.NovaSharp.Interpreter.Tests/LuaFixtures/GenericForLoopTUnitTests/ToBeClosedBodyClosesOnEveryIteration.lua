-- @lua-versions: 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false

local log = {}
local function closer(name)
    return setmetatable({}, {
        __close = function()
            log[#log + 1] = "close " .. name
        end,
    })
end

-- A body with a to-be-closed local closes it at the end of every iteration,
-- before the iterator is called again, and still gets fresh loop variables.
local fns = {}
for i, v in function(_, c)
    log[#log + 1] = "call " .. c
    if c < 2 then
        return c + 1, c == 0 and "a" or "b"
    end
end, nil, 0 do
    local c <close> = closer(v)
    log[#log + 1] = "body " .. v
    fns[#fns + 1] = function()
        return i, v
    end
end
assert(
    table.concat(log, ",") == "call 0,body a,close a,call 1,body b,close b,call 2",
    table.concat(log, ",")
)
local i1, v1 = fns[1]()
local i2, v2 = fns[2]()
assert(i1 == 1 and v1 == "a" and i2 == 2 and v2 == "b", "fresh variables")

-- break closes the current iteration's value once.
log = {}
for i in ipairs({ 1, 2, 3 }) do
    local c <close> = closer(tostring(i))
    if i == 2 then
        break
    end
end
assert(table.concat(log, ",") == "close 1,close 2", table.concat(log, ","))
