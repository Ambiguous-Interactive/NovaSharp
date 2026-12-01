-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/BasicModuleTUnitTests.cs:1511
-- @test: BasicModuleTUnitTests.PrintCompletesTostringMetamethodAcrossVersions
-- Compatibility notes: Test targets Lua 5.3+
local value = setmetatable({}, { __tostring = function()
                    print('SIDE')
                    return 'META'
                end })
                print(value)
