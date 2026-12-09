-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/StringLibTUnitTests.cs:577
-- @test: StringLibTUnitTests.StringGSubReplacementTablesFollowIndex
local log = {}
                local functionReplacement = setmetatable({}, {
                    __index = function(_, key)
                        log[#log + 1] = key
                        return '<' .. key .. '>'
                    end,
                })
                local indexed, indexedCount = string.gsub('abc', 'b', functionReplacement)
                local chained, chainedCount = string.gsub(
                    'abc',
                    'b',
                    setmetatable({}, { __index = { b = 'B!' } })
                )
                print(indexed, indexedCount, chained, chainedCount, table.concat(log, ','))
                return indexed, indexedCount, chained, chainedCount, table.concat(log, ',')
