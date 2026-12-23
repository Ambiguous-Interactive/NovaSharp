-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false

return {
    six = function()
        local a, b, c, d, e, f = coroutine.yield("ready")
        return select("#", a, b, c, d, e, f), a, b, c, d, e, f
    end,
    seven = function()
        local a, b, c, d, e, f, g = coroutine.yield("ready")
        return select("#", a, b, c, d, e, f, g), a, b, c, d, e, f, g
    end,
}
