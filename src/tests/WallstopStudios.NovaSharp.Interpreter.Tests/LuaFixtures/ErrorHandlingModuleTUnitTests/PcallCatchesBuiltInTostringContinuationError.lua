-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/ErrorHandlingModuleTUnitTests.cs:1244
-- @test: ErrorHandlingModuleTUnitTests.PcallCatchesBuiltInTostringContinuationError
local value = setmetatable({}, { __tostring = function() return {} end })
                local ok, result = pcall(tostring, value)
                print(ok, type(result))
                return ok, result
