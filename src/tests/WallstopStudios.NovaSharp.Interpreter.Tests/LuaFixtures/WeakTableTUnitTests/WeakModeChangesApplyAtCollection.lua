-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:214
-- @test: WeakTableTUnitTests.WeakModeChangesApplyAtCollection
local meta = { __mode = 'v' }
                local weak = setmetatable({}, meta)
                local kept = {}
                weak[1] = kept
                meta.__mode = ''
                collectgarbage('collect')
                collectgarbage('collect')
                print(weak[1] == kept)
                kept = nil
                collectgarbage('collect')
                collectgarbage('collect')
                print(weak[1] ~= nil)

                local meta2 = {}
                local weak2 = setmetatable({}, meta2)
                local function store2()
                    local value = {}
                    weak2[1] = value
                end
                store2()
                meta2.__mode = 'v'
                collectgarbage('collect')
                collectgarbage('collect')
                print(weak2[1] == nil)

                local outcome = weak[1] ~= nil and weak2[1] == nil and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
