-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:569
-- @test: WeakTableTUnitTests.CachedWeakFieldWriteDelegatesAfterCollection
local weak = setmetatable({}, { __mode = 'v' })
                local meta = getmetatable(weak)
                local function setField(value)
                    weak.field = value
                end
                local seeded = {}
                rawset(weak, 'field', seeded)
                setField(seeded)
                meta.__newindex = function(t, key, value)
                    rawset(t, 'handled', key .. ':' .. tostring(value))
                end
                seeded = nil
                collectgarbage('collect')
                collectgarbage('collect')
                setField('fresh')
                print(weak.field, weak.handled)
                local outcome = weak.field == nil
                    and weak.handled == 'field:fresh'
                    and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
