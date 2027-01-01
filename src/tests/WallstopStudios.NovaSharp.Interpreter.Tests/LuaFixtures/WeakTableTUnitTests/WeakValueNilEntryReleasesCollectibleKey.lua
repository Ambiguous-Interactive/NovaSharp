-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:581
-- @test: WeakTableTUnitTests.WeakValueNilEntryReleasesCollectibleKey
local weakValues = setmetatable({}, { __mode = 'v' })
                local weakKeys = setmetatable({}, { __mode = 'k' })
                local shared = {}
                weakValues[shared] = 1
                weakValues[shared] = nil
                weakKeys[shared] = 'kept'
                shared = nil
                collectgarbage('collect')
                collectgarbage('collect')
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
