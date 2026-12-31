-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:22
-- @test: WeakTableTUnitTests.WeakValueEntriesDropCollectedValues
local weak = setmetatable({}, { __mode = 'v' })
                local function store()
                    local value = {}
                    weak[1] = value
                    weak.key = value
                    weak[2] = 'kept'
                end
                store()
                collectgarbage('collect')
                collectgarbage('collect')

                local function count()
                    local total = 0
                    for _ in pairs(weak) do
                        total = total + 1
                    end
                    return total
                end

                print(weak[1] == nil, weak.key == nil, weak[2], count())
                local kept = {}
                weak[3] = kept
                collectgarbage('collect')
                collectgarbage('collect')
                print(weak[3] == kept)
                local outcome = weak[1] == nil
                    and weak.key == nil
                    and weak[2] == 'kept'
                    and weak[3] == kept
                    and count() == 2
                    and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
