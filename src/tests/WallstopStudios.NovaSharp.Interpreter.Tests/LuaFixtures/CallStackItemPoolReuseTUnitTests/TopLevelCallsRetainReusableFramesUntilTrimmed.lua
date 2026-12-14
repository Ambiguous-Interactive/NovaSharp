-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/CallStackItemPoolReuseTUnitTests.cs:335
-- @test: CallStackItemPoolReuseTUnitTests.TopLevelCallsRetainReusableFramesUntilTrimmed
function compute(a, b)
                    local sum = a + b
                    local doubled = sum * 2
                    return doubled
                end
                assert(compute(20, 1) == 42)
                return compute(20, 1)
