-- @lua-versions: 5.1-5.2
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/IntegerFastPathTUnitTests.cs:57
-- @test: IntegerFastPathTUnitTests.FloatOnlyProfilesKeepIntegerOperandsFloating
-- Compatibility notes: Test targets Lua 5.1-5.2
local sum = 7 + 3
                local mod = 7 % -3
                local divided = 7 / 2
                local less = -7 < 3
                local summary = tostring(sum)
                    .. ',' .. tostring(mod)
                    .. ',' .. tostring(divided)
                    .. ',' .. tostring(less)
                print(summary)
                return summary
