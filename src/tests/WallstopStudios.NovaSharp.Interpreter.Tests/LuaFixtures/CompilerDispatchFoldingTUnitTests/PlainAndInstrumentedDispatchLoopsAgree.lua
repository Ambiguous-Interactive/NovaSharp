-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/CompilerDispatchFoldingTUnitTests.cs
-- @test: CompilerDispatchFoldingTUnitTests.PlainAndInstrumentedDispatchLoopsAgree

local function fib(n)
    if n < 2 then
        return n
    end

    return fib(n - 1) + fib(n - 2)
end

local co = coroutine.create(function(a)
    local x = coroutine.yield(a + 1)
    return x * 2
end)

local ok1, y1 = coroutine.resume(co, 4)
local ok2, y2 = coroutine.resume(co, 6)
local ok3, err = pcall(function()
    error({ code = 7 })
end)

local obj = setmetatable({}, {
    __index = function()
        return 9
    end,
    __add = function()
        return 11
    end,
})

print(string.format(
    "%d|%d|%d|%s|%d|%d|%d",
    fib(10),
    y1,
    y2,
    tostring(ok3),
    err.code,
    obj.missing,
    obj + 1
))
