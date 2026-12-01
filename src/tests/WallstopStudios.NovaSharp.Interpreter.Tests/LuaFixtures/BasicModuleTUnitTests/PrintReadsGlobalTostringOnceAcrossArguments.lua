-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/BasicModuleTUnitTests.cs:1717
-- @test: BasicModuleTUnitTests.PrintReadsGlobalTostringOnceAcrossArguments
-- Compatibility notes: Test targets Lua 5.4+
local value = setmetatable({}, { __tostring = function()
                    tostring = function() return 'NEW' end
                    return 'META'
                end })
                print(value, 'SECOND')
