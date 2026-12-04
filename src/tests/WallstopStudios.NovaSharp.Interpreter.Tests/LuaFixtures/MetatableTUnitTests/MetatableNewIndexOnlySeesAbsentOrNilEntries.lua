-- @lua-versions: 5.1, 5.2, 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/MetatableTUnitTests.cs:189
-- @test: MetatableTUnitTests.MetatableNewIndexOnlySeesAbsentOrNilEntries
local writes = {}
                local t = setmetatable({ existing = 1 }, {
                    __newindex = function(_, key, value)
                        writes[#writes + 1] = key .. '=' .. tostring(value)
                    end
                })
                t.existing = 2
                t.missing = 3
                t.existing = nil
                t.existing = 4
                local result = tostring(t.existing) .. '|' .. table.concat(writes, ',')
                print(result)
                return result
