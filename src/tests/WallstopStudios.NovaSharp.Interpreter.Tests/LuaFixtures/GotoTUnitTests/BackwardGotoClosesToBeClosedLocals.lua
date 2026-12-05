-- @lua-versions: 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false

local log = {}
local function closer(name)
    return setmetatable({}, {
        __close = function()
            log[#log + 1] = name
        end,
    })
end

-- A backward goto closes the to-be-closed local declared after the label and
-- redeclares every local after it, including ordinary ones beside the closer.
local captured = {}
do
    local k = 0
    ::top::
    local v = k
    local value <close> = closer("g" .. k)
    local after = k * 10
    captured[#captured + 1] = function() return v, after end
    k = k + 1
    if k < 3 then
        goto top
    end
end
assert(table.concat(log, ",") == "g0,g1,g2", table.concat(log, ","))
local v1, a1 = captured[1]()
local v3, a3 = captured[3]()
assert(v1 == 0 and a1 == 0 and v3 == 2 and a3 == 20, "fresh locals beside the closer")
