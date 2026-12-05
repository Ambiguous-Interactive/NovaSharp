-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Spec/StringPackModuleTUnitTests.cs:682
-- @test: StringPackModuleTUnitTests.UnpackLengthPrefixedStringRejectsWrappedLength
-- Compatibility notes: Test targets Lua 5.3+; Uses injected variable: s
local huge = string.rep(string.char(255), 8) .. 'abc'
                local ok, message = pcall(string.unpack, 's', huge)
                local wide = string.rep(string.char(255), 16) .. 'abc'
                local wideOk, wideMessage = pcall(string.unpack, 's16', wide)
                print('length', ok, message, wideOk, wideMessage)
                return ok, message, wideOk, wideMessage
