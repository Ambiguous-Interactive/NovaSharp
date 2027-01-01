-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:826
-- @test: WeakTableTUnitTests.WeakTableTraversalUsesArrayOrder
local weak = setmetatable({}, { __mode = 'v' })
                weak[2] = 'two'
                weak[1] = 'one'
                local k1, v1 = next(weak)
                local k2, v2 = next(weak, 1)
                print(k1, v1, k2, v2)
                local outcome = k1 == 1
                    and v1 == 'one'
                    and k2 == 2
                    and v2 == 'two'
                    and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
