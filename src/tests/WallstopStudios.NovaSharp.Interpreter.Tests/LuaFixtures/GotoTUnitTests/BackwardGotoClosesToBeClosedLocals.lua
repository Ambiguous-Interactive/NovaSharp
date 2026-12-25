-- @lua-versions: 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false

local events = {}
local function closer(name)
    return setmetatable({}, {
        __close = function(_, err)
            assert(err == nil, "backward goto closes with no active error")
            events[#events + 1] = "close:" .. name
        end,
    })
end

-- A backward goto closes the to-be-closed locals declared after the label in
-- reverse declaration order at the jump, redeclares every local after it, and
-- keeps a capture of each closer distinct from the next iteration's variable.
local capturedClosers = {}
local capturedTokens = {}
do
    local k = 0
    ::top::
    local a <close> = closer("a" .. (k + 1))
    local b <close> = closer("b" .. (k + 1))
    local token = { k = k + 1 }
    events[#events + 1] = "body" .. (k + 1)
    capturedClosers[#capturedClosers + 1] = function()
        return a
    end
    capturedTokens[#capturedTokens + 1] = function()
        return token
    end
    k = k + 1
    if k < 2 then
        goto top
    end
end
assert(
    table.concat(events, ",") == "body1,close:b1,close:a1,body2,close:b2,close:a2",
    table.concat(events, ",")
)
assert(capturedClosers[1]() ~= capturedClosers[2](), "closers are fresh per iteration")
assert(capturedTokens[1]().k == 1 and capturedTokens[2]().k == 2, "locals are fresh")

-- A raising close handler still closes the remaining values and reports the
-- failure after the jump leaves the block.
local errorEvents = {}
local ok, err = pcall(function()
    do
        ::again::
        local a <close> = setmetatable({}, {
            __close = function()
                errorEvents[#errorEvents + 1] = "a"
            end,
        })
        local b <close> = setmetatable({}, {
            __close = function()
                errorEvents[#errorEvents + 1] = "b"
                error("boom")
            end,
        })
        local c <close> = setmetatable({}, {
            __close = function()
                errorEvents[#errorEvents + 1] = "c"
            end,
        })
        if #errorEvents == 0 then
            goto again
        end
    end
end)
assert(not ok, "a raising close handler fails the goto")
assert(tostring(err):find("boom", 1, true) ~= nil, tostring(err))
assert(table.concat(errorEvents, ",") == "c,b,a", table.concat(errorEvents, ","))
