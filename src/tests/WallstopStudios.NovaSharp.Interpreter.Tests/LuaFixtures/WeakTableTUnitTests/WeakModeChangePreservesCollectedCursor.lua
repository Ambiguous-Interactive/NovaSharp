-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:765
-- @test: WeakTableTUnitTests.WeakModeChangePreservesCollectedCursor
local weak = setmetatable({}, { __mode = 'v' })
                local function store()
                    local value = {}
                    weak[1] = value
                    weak[2] = 'two'
                    weak[3] = 'three'
                end
                store()
                local cursor = next(weak)
                collectgarbage('collect')
                collectgarbage('collect')
                local beforeOk, beforeKey, beforeValue = pcall(next, weak, cursor)
                getmetatable(weak).__mode = ''
                local afterOk, afterKey, afterValue = pcall(next, weak, cursor)
                local tailOk, tailKey, tailValue = pcall(next, weak, 2)
                print(weak[1] == nil, cursor, beforeOk, beforeKey, beforeValue)
                print(afterOk, afterKey, afterValue)
                print(tailOk, tailKey, tailValue)
                local outcome = weak[1] == nil
                    and cursor == 1
                    and beforeOk
                    and beforeKey == 2
                    and beforeValue == 'two'
                    and afterOk
                    and afterKey == 2
                    and afterValue == 'two'
                    and tailOk
                    and tailKey == 3
                    and tailValue == 'three'
                    and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
