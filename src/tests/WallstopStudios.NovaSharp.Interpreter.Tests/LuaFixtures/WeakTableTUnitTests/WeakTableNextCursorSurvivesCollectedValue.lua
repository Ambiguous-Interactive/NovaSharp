-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:301
-- @test: WeakTableTUnitTests.WeakTableNextCursorSurvivesCollectedValue
local function firstKey(t)
                    for key in pairs(t) do
                        return key
                    end
                end

                local weak = setmetatable({}, { __mode = 'v' })
                local function store()
                    local value = {}
                    weak[1] = value
                end
                store()
                local cursor = firstKey(weak)
                collectgarbage('collect')
                collectgarbage('collect')
                print(weak[1] == nil, cursor)
                local ok1, key1, value1 = pcall(next, weak, cursor)
                print(ok1, key1 == nil, value1 == nil)

                local middle = setmetatable({}, { __mode = 'v' })
                local function storeMiddle()
                    local value = {}
                    middle[1] = value
                    middle[2] = 'two'
                    middle[3] = 'three'
                end
                storeMiddle()
                local cursor2 = firstKey(middle)
                collectgarbage('collect')
                collectgarbage('collect')
                print(middle[1] == nil)
                local ok2, key2, value2 = pcall(next, middle, cursor2)
                print(ok2, key2, value2)

                local outcome = weak[1] == nil
                    and cursor == 1
                    and ok1
                    and key1 == nil
                    and value1 == nil
                    and middle[1] == nil
                    and ok2
                    and key2 == 2
                    and value2 == 'two'
                    and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
