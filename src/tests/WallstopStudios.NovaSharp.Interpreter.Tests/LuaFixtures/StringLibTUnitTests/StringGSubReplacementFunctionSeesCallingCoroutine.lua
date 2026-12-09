-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/StringLibTUnitTests.cs:680
-- @test: StringLibTUnitTests.StringGSubReplacementFunctionSeesCallingCoroutine
local co
                co = coroutine.create(function()
                    local running = coroutine.running()
                    local result = string.gsub('a', 'a', function()
                        return tostring(coroutine.running() == running)
                    end)
                    return result
                end)
                local ok, result = coroutine.resume(co)
                print(ok, result)
                return ok, result
