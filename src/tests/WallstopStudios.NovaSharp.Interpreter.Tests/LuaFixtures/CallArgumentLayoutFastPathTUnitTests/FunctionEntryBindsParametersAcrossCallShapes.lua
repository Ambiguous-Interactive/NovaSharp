-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/CallArgumentLayoutFastPathTUnitTests.cs:119
-- @test: CallArgumentLayoutFastPathTUnitTests.FunctionEntryBindsParametersAcrossCallShapes
local function fixed(a, b)
                    return a .. ':' .. tostring(b)
                end

                local function vararg(head, ...)
                    local count = select('#', ...)
                    local parts = {}
                    for index = 1, count do
                        parts[index] = tostring(select(index, ...))
                    end
                    return head .. ':' .. count .. ':' .. table.concat(parts, ',')
                end

                local function multi()
                    return 7, 8, 9
                end

                local function recurse(n)
                    if n == 0 then
                        return 'done'
                    end
                    return recurse(n - 1)
                end

                local function tail(n, acc)
                    if n == 0 then
                        return acc
                    end
                    return tail(n - 1, acc + n)
                end

                local methods = { prefix = 'M:' }
                function methods:join(a, b)
                    return self.prefix .. a .. b
                end

                local co = coroutine.create(function(a, b)
                    local resumed = coroutine.yield(a + b)
                    return resumed .. ':' .. a
                end)
                local started, yielded = coroutine.resume(co, 2, 3)
                local finished, final = coroutine.resume(co, 'resumed')

                local lines = {
                    fixed(1, 2),
                    fixed(1),
                    fixed(1, 2, 3),
                    vararg('v'),
                    vararg('v', multi()),
                    recurse(4),
                    tostring(tail(5, 0)),
                    methods:join('a', 'b'),
                    tostring(started) .. ':' .. tostring(yielded),
                    tostring(finished) .. ':' .. final,
                }
                local joined = table.concat(lines, ';')
                print(joined)
                return joined
