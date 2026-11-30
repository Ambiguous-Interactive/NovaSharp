-- @lua-versions: 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/StringLibTUnitTests.cs:321
-- @test: StringLibTUnitTests.FormatPercentSUsesTostringErrorTextInLua53Plus
-- Compatibility notes: Test targets Lua 5.2+; Uses injected variable: s
local value = setmetatable({}, { __tostring = function() return {} end })
                local ok, err = pcall(string.format, '%s', value)
                print(ok, err)
                return ok, err
