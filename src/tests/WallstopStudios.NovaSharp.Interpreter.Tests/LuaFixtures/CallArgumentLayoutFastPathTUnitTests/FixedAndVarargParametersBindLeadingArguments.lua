-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/CallArgumentLayoutFastPathTUnitTests.cs:66
-- @test: CallArgumentLayoutFastPathTUnitTests.FixedAndVarargParametersBindLeadingArguments
local function three(a, b, c)
                    return tostring(a) .. ':' .. tostring(b) .. ':' .. tostring(c)
                end

                local function vararg(a, b, ...)
                    return tostring(a) .. ':' .. tostring(b) .. ':' .. select('#', ...)
                end

                local function one(a)
                    return tostring(a)
                end

                local function tail()
                    return 7, 8, 9
                end

                local function none()
                end

                local lines = {
                    three(1, 2),
                    three(4, 5, 6),
                    three(1, 2, 3, 4),
                    three(),
                    one(5),
                    one(nil),
                    one(),
                    three(tail()),
                    vararg('x', tail()),
                    vararg('x'),
                    three(none()),
                    vararg('x', none()),
                    vararg('x', 7, 8),
                }

                local joined = table.concat(lines, '\n')
                print(joined)
                return joined
