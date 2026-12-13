-- @lua-versions: 5.1-5.2
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/IntegerFastPathTUnitTests.cs:76
-- @test: IntegerFastPathTUnitTests.FloatOnlyProfilesKeepIntegerOperandsFloating
-- Compatibility notes: Test targets Lua 5.1-5.2; integer fast paths must stay disabled for integer-valued operands
local okModuloZero, moduloZero = pcall(function() return #"abc" % #"" end)
                local wrapped = 9223372036854775807 + 1
                local subtracted = 9223372036854775807 - -1
                local multiplied = 4611686018427387904 * 2
                local lessBoundary = -9223372036854775807 <= -9223372036854775808
                local summary = tostring(okModuloZero)
                    .. ',' .. tostring(moduloZero ~= moduloZero)
                    .. ',' .. tostring(wrapped)
                    .. ',' .. tostring(subtracted)
                    .. ',' .. tostring(multiplied)
                    .. ',' .. tostring(lessBoundary)
                print(summary)
                return summary
