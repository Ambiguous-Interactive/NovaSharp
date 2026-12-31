-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:106
-- @test: WeakTableTUnitTests.WeakKeysUseVersionedEphemeronRetention
local weak = setmetatable({}, { __mode = 'k' })
                local key = {}
                do
                    local value = {}
                    weak[key] = value
                end
                collectgarbage('collect')
                collectgarbage('collect')
                print(weak[key] ~= nil)

                local cyclic = setmetatable({}, { __mode = 'k' })
                local function store()
                    local cycleKey = {}
                    local cycleValue = { key = cycleKey }
                    cycleKey.value = cycleValue
                    cyclic[cycleKey] = cycleValue
                end
                store()
                collectgarbage('collect')
                collectgarbage('collect')
                local total = 0
                for _ in pairs(cyclic) do
                    total = total + 1
                end
                print(total)
                return (weak[key] ~= nil and '1' or '0') .. ':' .. total
