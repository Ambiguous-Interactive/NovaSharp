-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/StringLibTUnitTests.cs:651
-- @test: StringLibTUnitTests.StringGSubReplacementFunctionCannotYield
local co = coroutine.create(function()
                    local innerOk, innerErr = pcall(string.gsub, 'a', 'a', function()
                        coroutine.yield('Y')
                        return 'x'
                    end)
                    return innerOk, innerErr
                end)
                local resumed, innerOk, innerErr = coroutine.resume(co)
                local outerOk, outerErr = pcall(string.gsub, 'a', 'a', coroutine.yield)
                print(resumed, innerOk, tostring(innerErr):find('yield') ~= nil,
                    outerOk, tostring(outerErr):find('yield') ~= nil)
                return resumed, innerOk, innerErr, outerOk, outerErr
