-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/DeferredValueStackClearTUnitTests.cs:31
-- @test: DeferredValueStackClearTUnitTests.TopLevelExecutionClearsDeadValueStackSlots
local function make(value)
    return value
end

local function walk(n)
    if n == 0 then
        make({ 1, 2, 3 })
        return 'leaf'
    end

    return walk(n - 1) .. 'x'
end

local last = walk(4)
print(last)
return last
