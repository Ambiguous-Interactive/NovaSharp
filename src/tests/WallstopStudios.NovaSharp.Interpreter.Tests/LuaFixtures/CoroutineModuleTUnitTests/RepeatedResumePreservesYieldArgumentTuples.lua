-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/CoroutineModuleTUnitTests.cs:708
-- @test: CoroutineModuleTUnitTests.RepeatedResumePreservesYieldArgumentTuples
local co = coroutine.create(function()
                    local a, b, c = coroutine.yield(10, 20, 30)
                    local d, e, f, g, h = coroutine.yield(a, b, c)
                    return d, e, f, g, h
                end)

                local ok1, a1, b1, c1 = coroutine.resume(co)
                local ok2, a2, b2, c2 = coroutine.resume(co, 1, 2, 3)
                local ok3, d, e, f, g, h = coroutine.resume(co, 4, 5, 6, 7, 8)

                print(ok1, a1, b1, c1, ok2, a2, b2, c2, ok3, d, e, f, g, h)
                return ok1, a1, b1, c1, ok2, a2, b2, c2, ok3, d, e, f, g, h
