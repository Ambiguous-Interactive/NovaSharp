-- @lua-versions: 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/ErrorHandlingModuleTUnitTests.cs:1295
-- @test: ErrorHandlingModuleTUnitTests.XpcallHandlesBuiltInTostringContinuationError
-- Compatibility notes: Test targets Lua 5.3+
local value = setmetatable({}, { __tostring = function() return {} end })
                local ok, result = xpcall(tostring, function(e) return 'handled' end, value)
                print(ok, result)
                return ok, result
