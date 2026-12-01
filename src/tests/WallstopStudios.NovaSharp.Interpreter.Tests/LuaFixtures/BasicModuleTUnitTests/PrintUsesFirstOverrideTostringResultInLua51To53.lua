-- @lua-versions: 5.1, 5.2, 5.3
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/BasicModuleTUnitTests.cs:1597
-- @test: BasicModuleTUnitTests.PrintUsesFirstOverrideTostringResultInLua51To53
-- Compatibility notes: Test targets Lua 5.1
tostring = function() return 42, 43 end
                print(1)
