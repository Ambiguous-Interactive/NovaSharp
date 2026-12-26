-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/TableIteratorsModuleTUnitTests.cs:157
-- @test: TableIteratorsModuleTUnitTests.NextTraversalRemainsStableAcrossNestedCalls
local values = { alpha = 10, beta = 20, gamma = 30 }
                local seen = {}
                local count = 0
                local sum = 0
                local key = nil
                while true do
                    local nextKey, nextValue = next(values, key)
                    if nextKey == nil then
                        break
                    end
                    if seen[nextKey] then
                        return -1, 0, 0, false, false
                    end
                    seen[nextKey] = true
                    count = count + 1
                    sum = sum + nextValue
                    local probeKey, probeValue = next(values)
                    if probeKey == nil or probeValue == nil then
                        return -2, 0, 0, false, false
                    end
                    key = nextKey
                end
                local pairsSum = 0
                for _, value in pairs(values) do
                    pairsSum = pairsSum + value
                end
                local firstKey, firstValue = next(values)
                return count, sum, pairsSum, firstKey ~= nil, firstValue ~= nil
