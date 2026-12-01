-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/ErrorHandlingModuleTUnitTests.cs:1225
-- @test: ErrorHandlingModuleTUnitTests.PcallCompletesBuiltInTostringTailCall
local value = setmetatable({}, { __tostring = function() return 'good' end })
                local ok, result = pcall(tostring, value)
                print(ok, result)
                return ok, result
