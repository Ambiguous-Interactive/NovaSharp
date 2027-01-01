-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:665
-- @test: WeakTableTUnitTests.WeakModeChangeReleasesCollectibleCursorKey
local weakValues = setmetatable({}, { __mode = 'v' })
                local weakKeys = setmetatable({}, { __mode = 'k' })
                local shared = {}
                do
                    local value = {}
                    weakValues[shared] = value
                end
                weakKeys[shared] = 'kept'
                collectgarbage('collect')
                collectgarbage('collect')
                getmetatable(weakValues).__mode = ''
                shared = nil
                collectgarbage('collect')
                collectgarbage('collect')
                local total = 0
                for _ in pairs(weakKeys) do
                    total = total + 1
                end
                print(total)
                local outcome = total == 0 and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
