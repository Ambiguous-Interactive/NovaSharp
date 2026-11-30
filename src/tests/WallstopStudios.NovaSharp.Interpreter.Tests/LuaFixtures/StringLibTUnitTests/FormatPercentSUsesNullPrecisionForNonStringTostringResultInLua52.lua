-- @lua-versions: 5.2
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/StringLibTUnitTests.cs:323
-- @test: StringLibTUnitTests.FormatPercentSUsesNullPrecisionForNonStringTostringResultInLua52
-- Compatibility notes: Test targets Lua 5.2+
local value = setmetatable({}, { __tostring = function() return {} end })
                local short = string.format('%.2s', value)
                local full = string.format('%s', value)
                local wide = string.format('%.10s', value)
                print(short == '', full, wide)
                return short, full, wide
