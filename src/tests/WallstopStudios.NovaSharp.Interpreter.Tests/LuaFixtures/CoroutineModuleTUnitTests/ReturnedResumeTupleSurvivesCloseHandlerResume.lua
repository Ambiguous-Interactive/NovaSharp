-- @lua-versions: 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/CoroutineModuleTUnitTests.cs:2651
-- @test: CoroutineModuleTUnitTests.ReturnedResumeTupleSurvivesCloseHandlerResume
-- Compatibility notes: Test targets Lua 5.4+; Lua 5.4+: close attribute
local inner = coroutine.create(function()
                    while true do coroutine.yield('inner') end
                end)
                local other = coroutine.create(function()
                    while true do coroutine.yield('other') end
                end)

                local function run()
                    local guard <close> = setmetatable({}, {
                        __close = function()
                            assert(coroutine.resume(other))
                        end,
                    })
                    return coroutine.resume(inner)
                end

                local ok, value = run()
                assert(ok and value == 'inner')

                local function runNamed()
                    local guard <close> = setmetatable({}, {
                        __close = function()
                            assert(coroutine.resume(other))
                        end,
                    })
                    return 'prefix', coroutine.resume(inner)
                end

                local prefix, nestedOk, nestedValue = runNamed()
                assert(prefix == 'prefix' and nestedOk and nestedValue == 'inner')
                return true
