-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/StringLibTUnitTests.cs:603
-- @test: StringLibTUnitTests.StringGSubReplacementValuesFollowVersionRules
local floatText, floatCount = string.gsub('x', 'x', 1 / 1)
                local multi, multiCount = string.gsub('x', 'x', function() return 'a', 'b' end)
                local falsey, falseyCount = string.gsub('x', 'x', function() return false end)
                local nested = string.gsub('a', 'a', function()
                    return (string.gsub('b', 'b', 'c'))
                end)
                local ok = pcall(string.gsub, 'x', 'x', true)
                print(floatText, floatCount, multi, multiCount, falsey, falseyCount, nested, ok)
                return floatText, floatCount, multi, multiCount, falsey, falseyCount, nested, ok
