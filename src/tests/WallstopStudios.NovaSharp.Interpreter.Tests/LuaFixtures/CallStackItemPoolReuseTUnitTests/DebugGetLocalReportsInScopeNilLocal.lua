-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/CallStackItemPoolReuseTUnitTests.cs:81
-- @test: CallStackItemPoolReuseTUnitTests.DebugGetLocalReportsInScopeNilLocal
local function probe()
                    local x
                    return debug.getlocal(1, 1)
                end
                local name, value = probe()
                print(name, value)
                return name, value
