-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/CoroutineModuleTUnitTests.cs:2514
-- @test: CoroutineModuleTUnitTests.NestedResumeAndYieldTuplesPreserveValues
local seen
                local function sink(a, b) seen = { a, b } end

                local co = coroutine.create(function()
                    sink(coroutine.yield(), coroutine.yield())
                end)
                assert(coroutine.resume(co, 10))
                assert(coroutine.resume(co, 20))
                assert(coroutine.resume(co, 30))
                assert(seen[1] == 20 and seen[2] == 30)

                local good = coroutine.create(function() coroutine.yield('good') end)
                local bad = coroutine.create(function() error('boom') end)
                sink(coroutine.resume(good), coroutine.resume(bad))
                assert(seen[1] == true and seen[2] == false)

                local repeated = coroutine.create(function(a, b, c)
                    while true do a, b, c = coroutine.yield(a, b, c) end
                end)
                local ok1, a1, b1, c1 = coroutine.resume(repeated, 1, 2, 3)
                local ok2, a2, b2, c2 = coroutine.resume(repeated, 4, 5, 6)
                assert(ok1 and a1 == 1 and b1 == 2 and c1 == 3)
                assert(ok2 and a2 == 4 and b2 == 5 and c2 == 6)

                local function five() return 5 end
                local function pack(...) return { n = select('#', ...), ... } end
                local keyed = { value = coroutine.resume(coroutine.create(five)) }
                assert(keyed.value == true)
                local packed = pack(coroutine.resume(coroutine.create(five)))
                assert(packed.n == 2 and packed[1] == true and packed[2] == 5)
                local completed, result = coroutine.resume(coroutine.create(five))
                assert(completed == true and result == 5)

                local selfCoroutine
                selfCoroutine = coroutine.create(function()
                    local function sink(a, b) coroutine.yield('sink', a, b) end
                    local inner = coroutine.create(function() coroutine.yield(7) end)
                    sink(coroutine.resume(inner), coroutine.resume(selfCoroutine))
                    return 'done'
                end)
                local selfOk, tag, resumeOk, resumeErr = coroutine.resume(selfCoroutine)
                assert(selfOk and tag == 'sink')
                assert(resumeOk == true and resumeErr == false)

                return true
