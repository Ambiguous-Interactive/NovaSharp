-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:738
-- @test: WeakTableTUnitTests.WeakModeChangePreservesCollectibleCursor
local weak = setmetatable({}, { __mode = 'v' })
                local key = {}
                do
                    local value = {}
                    weak[key] = value
                end
                collectgarbage('collect')
                collectgarbage('collect')
                getmetatable(weak).__mode = ''
                local ok, nextKey, nextValue = pcall(next, weak, key)
                print(ok, weak[key] == nil, nextKey, nextValue)
                local outcome = ok
                    and weak[key] == nil
                    and nextKey == nil
                    and nextValue == nil
                    and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
