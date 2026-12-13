-- @lua-versions: 5.3+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/IntegerFastPathTUnitTests.cs:23
-- @test: IntegerFastPathTUnitTests.IntegerArithmeticAndLoopsMatchReference
-- Compatibility notes: Test targets Lua 5.3+; math.maxinteger/mininteger and floor division require Lua 5.3+
local wrapAdd = math.maxinteger + 1
                local wrapSub = math.mininteger - 1
                local wrapMul = math.maxinteger * 2
                local modNegativeDivisor = 7 % -3
                local modNegativeDividend = -7 % 3
                local floorNegative = 7 // -3
                local lessNegative = -7 < 3
                local floorMin = math.mininteger // -1
                local modMin = math.mininteger % -1
                local divMin = 7 // math.mininteger
                local modMinDivisor = 7 % math.mininteger
                local lessEqTrue = -7 <= -7
                local lessEqFalse = -7 <= -8
                local maxLess = math.maxinteger < 2.0^63
                local maxLessEq = math.maxinteger <= 2.0^63
                local loopSum = 0
                for i = 10, 1, -2 do loopSum = loopSum + i end
                for i = 1, 10, 3 do loopSum = loopSum + i end
                local summary = tostring(wrapAdd)
                    .. ',' .. tostring(wrapSub)
                    .. ',' .. tostring(wrapMul)
                    .. ',' .. tostring(modNegativeDivisor)
                    .. ',' .. tostring(modNegativeDividend)
                    .. ',' .. tostring(floorNegative)
                    .. ',' .. tostring(lessNegative)
                    .. ',' .. tostring(floorMin)
                    .. ',' .. tostring(modMin)
                    .. ',' .. tostring(divMin)
                    .. ',' .. tostring(modMinDivisor)
                    .. ',' .. tostring(lessEqTrue)
                    .. ',' .. tostring(lessEqFalse)
                    .. ',' .. tostring(maxLess)
                    .. ',' .. tostring(maxLessEq)
                    .. ',' .. tostring(loopSum)
                print(summary)
                return summary
