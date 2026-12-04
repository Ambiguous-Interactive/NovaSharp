-- @lua-versions: 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/TableSortTUnitTests.cs:149
-- @test: TableSortTUnitTests.SortPlainNumericSnapshotMatchesLivePathForEqualValues
-- Compatibility notes: Test targets Lua 5.3+; Lua 5.3+: math.type (5.3+)
local function makeValues()
                    local values = {}
                    for i = 1, 16 do
                        values[i] = i
                        values[i + 16] = i + 0.0
                    end
                    values[33] = -0.0
                    values[34] = 0.0
                    values[35] = 9007199254740992
                    values[36] = 9007199254740993
                    values[37] = 0 / 0
                    for i = #values, 2, -1 do
                        local j = (i * 37) % #values + 1
                        values[i], values[j] = values[j], values[i]
                    end
                    return values
                end

                local function render(values)
                    local parts = {}
                    for i = 1, #values do
                        local value = values[i]
                        local text = value ~= value and 'nan' or tostring(value)
                        parts[i] = math.type(value) .. ':' .. text
                    end
                    return table.concat(parts, ',')
                end

                local fast = makeValues()
                local live = setmetatable(makeValues(), { __name = 'live' })
                table.sort(fast)
                table.sort(live)
                print(render(fast))
                assert(render(fast) == render(live), 'fast/live order mismatch')
