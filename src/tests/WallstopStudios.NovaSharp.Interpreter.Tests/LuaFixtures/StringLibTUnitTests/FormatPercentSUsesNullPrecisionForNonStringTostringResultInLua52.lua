-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/StringLibTUnitTests.cs:323
-- @test: StringLibTUnitTests.FormatPercentSUsesNullPrecisionForNonStringTostringResultInLua52
-- Compatibility notes: Lua 5.2 (null) precision depends on the host libc; NovaSharp follows glibc/Linux.
local value = setmetatable({}, { __tostring = function() return {} end })
                local short = string.format('%.2s', value)
                local full = string.format('%s', value)
                local wide = string.format('%.10s', value)
                print(short == '', full, wide)
                return short, full, wide
