-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:1054
-- @test: WeakTableTUnitTests.WeakValueNilEntryReleasesCollectibleKey
local weakValues = setmetatable({}, { __mode = 'v' })
                local weakKeys = setmetatable({}, { __mode = 'k' })
                local shared = {}
                local absent = {}
                weakValues[shared] = 1
                weakValues[shared] = nil
                weakValues[absent] = nil
                weakKeys[shared] = 'kept'
                weakKeys[absent] = 'kept'
                shared = nil
                absent = nil
                collectgarbage('collect')
                local total = 0
                for _ in pairs(weakKeys) do
                    total = total + 1
                end
                print(total)
                local outcome = total == 0 and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
