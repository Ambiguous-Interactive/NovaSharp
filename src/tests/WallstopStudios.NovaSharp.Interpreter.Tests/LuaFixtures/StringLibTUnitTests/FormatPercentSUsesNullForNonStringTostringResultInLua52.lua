-- @lua-versions: 5.2
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/StringLibTUnitTests.cs:342
-- @test: StringLibTUnitTests.FormatPercentSUsesNullForNonStringTostringResultInLua52
-- Compatibility notes: Test targets Lua 5.1; Uses injected variable: s
local value = setmetatable({}, { __tostring = function() return {} end })
                local ok, err = pcall(string.format, '%s', value)
                print(ok, err)
                return ok, err
