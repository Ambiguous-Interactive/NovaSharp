-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/CallStackItemPoolReuseTUnitTests.cs:45
-- @test: CallStackItemPoolReuseTUnitTests.ManualFrameResetKeepsDebugLocalsNil
return function()
                    if false then local x = 1 end
                    return debug.getlocal(1, 1)
                end
