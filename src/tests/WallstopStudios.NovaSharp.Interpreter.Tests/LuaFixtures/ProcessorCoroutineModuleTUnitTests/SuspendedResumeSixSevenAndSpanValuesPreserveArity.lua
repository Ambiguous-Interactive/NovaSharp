-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

local function capture(...)
    return select("#", ...), ...
end

return {
    six = function()
        return capture(coroutine.yield("ready"))
    end,
    seven = function()
        return capture(coroutine.yield("ready"))
    end,
}
