-- @lua-versions: 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/BasicModuleTUnitTests.cs:1455
-- @test: BasicModuleTUnitTests.PrintUsesTostringErrorTextInLua53Plus
-- Compatibility notes: Test targets Lua 5.3+
local value = setmetatable({}, { __tostring = function() return {} end })
                local ok, err = pcall(print, value)
                print(ok, err)
                return ok, err
