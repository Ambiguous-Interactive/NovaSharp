-- @lua-versions: 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Spec/StringPackModuleTUnitTests.cs:660
-- @test: StringPackModuleTUnitTests.UnpackLengthPrefixedStringRejectsWrappedLength
-- Compatibility notes: Test targets Lua 5.3+; Uses injected variable: s
local huge = string.rep(string.char(255), 8) .. 'abc'
                local ok, message = pcall(string.unpack, 's', huge)
                local wide = string.rep(string.char(255), 16) .. 'abc'
                local wideOk, wideMessage = pcall(string.unpack, 's16', wide)
                return ok, message, wideOk, wideMessage
