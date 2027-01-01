-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:110
-- @test: WeakTableTUnitTests.WeakKeyIterationSurvivesCollectionDuringTraversal
local weak = setmetatable({}, { __mode = 'k' })
                local kept = {}
                do
                    local dead = {}
                    weak[dead] = 'dead'
                end
                weak[kept] = 'kept'
                collectgarbage('collect')
                collectgarbage('collect')
                local total = 0
                local keptSeen = 0
                for key, value in pairs(weak) do
                    total = total + 1
                    if key == kept and value == 'kept' then
                        keptSeen = keptSeen + 1
                    end
                    collectgarbage('collect')
                end
                print(total, keptSeen)
                local outcome = total == 1 and keptSeen == 1 and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
