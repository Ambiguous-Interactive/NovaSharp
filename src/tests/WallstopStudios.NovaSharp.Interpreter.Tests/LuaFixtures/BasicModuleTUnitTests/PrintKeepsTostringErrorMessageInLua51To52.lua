-- @lua-versions: 5.1, 5.2
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/BasicModuleTUnitTests.cs:1482
-- @test: BasicModuleTUnitTests.PrintKeepsTostringErrorMessageInLua51To52
-- Compatibility notes: Test targets Lua 5.1
local value = setmetatable({}, { __tostring = function() return {} end })
                local ok, err = pcall(print, value)
                print(ok, err)
                return ok, err
