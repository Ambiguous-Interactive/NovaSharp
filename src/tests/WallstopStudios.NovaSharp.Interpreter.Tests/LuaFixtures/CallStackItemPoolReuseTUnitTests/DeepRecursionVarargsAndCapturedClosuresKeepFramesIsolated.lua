-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/CallStackItemPoolReuseTUnitTests.cs:67
-- @test: CallStackItemPoolReuseTUnitTests.DeepRecursionVarargsAndCapturedClosuresKeepFramesIsolated
local function build(depth, marker)
                    local value = marker + depth
                    local closure = function() return value, depth end
                    if depth == 0 then
                        return closure, 1
                    end
                    local inner, count = build(depth - 1, marker + depth)
                    local innerValue, innerDepth = inner()
                    assert(innerDepth == depth - 1, 'captured depth')
                    return closure, count + (innerValue == value and 0 or 1)
                end

                local mismatches, total = 0, 0
                for i = 1, 50 do
                    local outer, count = build(20, i)
                    local value, depth = outer()
                    mismatches = mismatches + (value == i + 20 and 0 or 1)
                    mismatches = mismatches + (depth == 20 and 0 or 1)
                    total = total + count
                end

                return mismatches, total
