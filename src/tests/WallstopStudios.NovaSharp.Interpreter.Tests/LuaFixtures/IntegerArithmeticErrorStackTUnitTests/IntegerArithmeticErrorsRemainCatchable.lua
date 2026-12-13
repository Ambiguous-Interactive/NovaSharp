-- @lua-versions: 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/IntegerArithmeticErrorStackTUnitTests.cs:46
-- @test: IntegerArithmeticErrorStackTUnitTests.IntegerArithmeticErrorsRemainCatchable
-- Compatibility notes: Test targets Lua 5.3+; Lua 5.3+: floor division
local okDivision, divisionError = pcall(function()
                    return 1 // 0
                end)
                local okModulo, moduloError = pcall(function()
                    return 1 % 0
                end)
                local summary = tostring(okDivision)
                    .. ':' .. tostring(okModulo)
                    .. ':' .. tostring(divisionError:find('divide by zero') ~= nil)
                    .. ':' .. tostring(moduloError:find('n%%0') ~= nil)
                print(summary)
                return summary
