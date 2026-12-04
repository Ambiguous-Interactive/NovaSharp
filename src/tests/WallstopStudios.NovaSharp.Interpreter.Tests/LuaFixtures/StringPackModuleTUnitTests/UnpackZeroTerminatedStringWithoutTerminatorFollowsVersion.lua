-- @lua-versions: 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Spec/StringPackModuleTUnitTests.cs:690
-- @test: StringPackModuleTUnitTests.UnpackZeroTerminatedStringWithoutTerminatorFollowsVersion
-- Compatibility notes: Test targets Lua 5.3+
local ok, valueOrMessage = pcall(string.unpack, 'z', 'abc')
                return ok, valueOrMessage
