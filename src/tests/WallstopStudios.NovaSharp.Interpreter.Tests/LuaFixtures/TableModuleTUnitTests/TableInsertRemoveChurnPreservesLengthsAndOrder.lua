-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/TableModuleTUnitTests.cs:795
-- @test: TableModuleTUnitTests.TableInsertRemoveChurnPreservesLengthsAndOrder
local lines = {}
                local function line(...)
                    local parts = {}
                    for i = 1, select('#', ...) do
                        parts[i] = tostring(select(i, ...))
                    end
                    lines[#lines + 1] = table.concat(parts, ':')
                end

                local values = {}
                for i = 1, 16 do
                    table.insert(values, i)
                end
                local sum = 0
                for cycle = 1, 12 do
                    table.insert(values, 1, cycle * 10)
                    sum = sum + table.remove(values)
                    if (cycle % 3) == 0 then
                        table.insert(values, 4, cycle + 100)
                        sum = sum + table.remove(values, 4) * 2
                    end
                end
                line('churn', #values, values[1], values[#values], sum)

                local tail = { 'a', 'b', 'c', 'd', 'e' }
                tail[5] = nil
                line('tailnil', #tail, tail[5] == nil, table.concat(tail, ','))
                tail[5] = 'z'
                line('tailrefill', #tail, table.concat(tail, ','))
                table.insert(tail, 3, 'm')
                line('middle', #tail, table.concat(tail, ','))
                line('removed', table.remove(tail, 2), #tail, table.concat(tail, ','))

                local trimmed = {}
                for i = 1, 8 do
                    trimmed[i] = i
                end
                for _ = 1, 4 do
                    trimmed[#trimmed] = nil
                end
                line('trim', #trimmed, table.concat(trimmed, ','))
                for i = 5, 8 do
                    trimmed[#trimmed + 1] = i * 10
                end
                line('refill', #trimmed, table.concat(trimmed, ','))

                local hole = { 1, 2, 3, 4, 5, 6 }
                hole[3] = nil
                local holeLength = #hole
                line('border', holeLength == 2 or holeLength == 6, hole[3] == nil, hole[6])
                hole[3] = 33
                line('holerefill', #hole, table.concat(hole, ','))

                local spaced = { 1, 2, 3, 4, 5, 6, nil, 8 }
                local spacedLength = #spaced
                line('spaced', spacedLength == 6 or spacedLength == 8, spaced[7] == nil, spaced[8])
                spaced[8] = nil
                line('spacedtail', #spaced, spaced[7] == nil, spaced[8] == nil)

                local map = { first = 1, second = 2, third = 3 }
                map.second = nil
                map.second = 22
                local keys = {}
                for k, v in pairs(map) do
                    keys[#keys + 1] = k .. '=' .. v
                end
                table.sort(keys)
                line('map', table.concat(keys, ','))

                local result = table.concat(lines, '|')
                print(result)
                return result
