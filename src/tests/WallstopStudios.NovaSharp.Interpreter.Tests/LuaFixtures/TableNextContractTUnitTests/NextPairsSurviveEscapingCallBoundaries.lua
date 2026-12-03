-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/TableNextContractTUnitTests.cs:198
-- @test: TableNextContractTUnitTests.NextPairsSurviveEscapingCallBoundaries
local function check()
                    local t = { 10, 20, 30 }

                    local k1, v1 = next(t)
                    local k2, v2 = next(t, k1)
                    if k1 ~= 1 or v1 ~= 10 or k2 ~= 2 or v2 ~= 20 then
                        return 'assignment escaped'
                    end

                    local pair = { next(t) }
                    local size = #pair
                    local pk, pv = next(t)
                    if size ~= 2 or pair[1] ~= 1 or pair[2] ~= 10 or pk ~= 1 or pv ~= 10 then
                        return 'constructor escaped'
                    end

                    local function collect(...)
                        -- Force an intervening traversal before the incoming pair is read.
                        local probeKey, probeValue = next(t, 1)
                        if probeKey ~= 2 or probeValue ~= 20 then
                            return 0, probeKey, probeValue
                        end

                        return select('#', ...), select(1, ...), select(2, ...)
                    end

                    local count, x, y = collect(next(t))
                    local vk, vv = next(t)
                    if count ~= 2 or x ~= 1 or y ~= 10 or vk ~= 1 or vv ~= 10 then
                        return 'varargs escaped'
                    end

                    local function first()
                        return next(t)
                    end

                    local rk, rv = first()
                    local ak, av = next(t)
                    if rk ~= 1 or rv ~= 10 or ak ~= 1 or av ~= 10 then
                        return 'return escaped'
                    end

                    local holder = {}
                    holder[1], holder[2] = next(t)
                    local hk, hv = next(t)
                    if holder[1] ~= 1 or holder[2] ~= 10 or hk ~= 1 or hv ~= 10 then
                        return 'store escaped'
                    end

                    local co = coroutine.create(function()
                        return next(t)
                    end)
                    local ok, ck, cv = coroutine.resume(co)
                    if not ok or ck ~= 1 or cv ~= 10 then
                        return 'coroutine escaped'
                    end

                    local function resumed()
                        return next(t)
                    end
                    local wrapped = coroutine.wrap(resumed)
                    local wk, wv = wrapped()
                    if wk ~= 1 or wv ~= 10 then
                        return 'wrapped coroutine escaped'
                    end

                    local protectedOk, ppk, ppv = pcall(next, t)
                    local nk, nv = next(t)
                    if not protectedOk or ppk ~= 1 or ppv ~= 10 or nk ~= 1 or nv ~= 10 then
                        return 'pcall escaped'
                    end

                    local handledOk, hk, hv = xpcall(function()
                        return next(t)
                    end, function(message)
                        return message
                    end)
                    if not handledOk or hk ~= 1 or hv ~= 10 then
                        return 'xpcall escaped'
                    end

                    return 'ok'
                end

                local outcome = check()
                print(outcome)
                return outcome
