-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/CallStackItemPoolReuseTUnitTests.cs:450
-- @test: CallStackItemPoolReuseTUnitTests.DebuggerReentryAfterExecutionEndsKeepsProcessorHeldUntilLastLeave
function burn(n)
                    if n == 0 then return 0 end
                    return burn(n - 1) + 1
                end
                return burn(16)
