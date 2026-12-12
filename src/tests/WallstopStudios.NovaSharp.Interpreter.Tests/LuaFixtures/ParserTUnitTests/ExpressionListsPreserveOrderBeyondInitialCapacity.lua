-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Tree/ParserTUnitTests.cs:97
-- @test: ParserTUnitTests.ExpressionListsPreserveOrderBeyondInitialCapacity
local function echo(...)
                    print(...)
                    return ...
                end

                local a, b, c, d, e, f = 10, 20, 30, 40, 50, 60
                return echo(a, b, c, d, e, f)
