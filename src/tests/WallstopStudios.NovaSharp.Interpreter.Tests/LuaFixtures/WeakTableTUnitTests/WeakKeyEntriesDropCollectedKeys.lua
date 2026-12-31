-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:68
-- @test: WeakTableTUnitTests.WeakKeyEntriesDropCollectedKeys
local weak = setmetatable({}, { __mode = 'k' })
                local function store()
                    local key = {}
                    weak[key] = 'collectible'
                    weak.text = 'kept'
                    weak[7] = 'number'
                    weak[true] = 'boolean'
                end
                store()
                collectgarbage('collect')
                collectgarbage('collect')

                local total = 0
                for _ in pairs(weak) do
                    total = total + 1
                end

                print(weak.text, weak[7], weak[true], total)
                local outcome = weak.text == 'kept'
                    and weak[7] == 'number'
                    and weak[true] == 'boolean'
                    and total == 3
                    and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
