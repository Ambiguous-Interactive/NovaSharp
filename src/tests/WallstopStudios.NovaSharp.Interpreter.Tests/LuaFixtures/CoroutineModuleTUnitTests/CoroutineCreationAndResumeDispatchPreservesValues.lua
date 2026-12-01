-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/CoroutineModuleTUnitTests.cs:2531
-- @test: CoroutineModuleTUnitTests.CoroutineCreationAndResumeDispatchPreservesValues
local function producer(n)
                    local total = 0
                    for i = 1, n do
                        total = total + i
                        coroutine.yield(total, tostring(total))
                    end
                    return total
                end

                local co = coroutine.create(function() return producer(4) end)
                local ok1, first, firstText = coroutine.resume(co)
                local ok2, second, secondText = coroutine.resume(co)
                local ok3, third, thirdText = coroutine.resume(co)
                local ok4, fourth, fourthText = coroutine.resume(co)
                local ok5, final = coroutine.resume(co)
                print(ok1, first, firstText, ok2, second, secondText, ok3, third, thirdText)
                print(ok4, fourth, fourthText, ok5, final)

                local inner = coroutine.create(function()
                    local ok, text = pcall(tostring, setmetatable({}, {
                        __tostring = function() return 'ctx' end,
                    }))
                    coroutine.yield(ok, text)
                    return 'done'
                end)
                local a, ok, text = coroutine.resume(inner)
                local b, done = coroutine.resume(inner)
                print(a, ok, text, b, done)

                assert(ok1 and firstText == '1' and ok2 and secondText == '3')
                assert(ok3 and thirdText == '6' and ok4 and fourthText == '10')
                assert(ok5 and final == 10)
                assert(a and ok and text == 'ctx' and b and done == 'done')

                return ok1, first, ok2, second, ok3, third, ok4, fourth, ok5, final,
                    ok, text, done
