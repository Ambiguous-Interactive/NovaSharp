-- @lua-versions: 5.1-5.3
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/ErrorHandlingModuleTUnitTests.cs:2382
-- @test: ErrorHandlingModuleTUnitTests.PcallCatchesClrCallbackErrorAfterNestedLuaCall
local original = tostring
                function tostring(v)
                    if type(v) == 'number' then
                        return {}
                    end
                    return original(v)
                end
                print(pcall(print, 1))
