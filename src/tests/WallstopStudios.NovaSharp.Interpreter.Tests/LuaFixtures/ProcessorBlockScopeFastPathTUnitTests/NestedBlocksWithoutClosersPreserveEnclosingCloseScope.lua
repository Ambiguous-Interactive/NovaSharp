-- @lua-versions: 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/ProcessorExecution/ProcessorBlockScopeFastPathTUnitTests.cs:72
-- @test: ProcessorBlockScopeFastPathTUnitTests.NestedBlocksWithoutClosersPreserveEnclosingCloseScope
-- Compatibility notes: Test targets Lua 5.4+; Lua 5.4+: close attribute
local log = {}
                local function mark(name)
                    log[#log + 1] = name
                end

                local function closer(name)
                    return setmetatable({}, {
                        __close = function()
                            mark(name)
                        end
                    })
                end

                local function run()
                    local outer <close> = closer('outer')
                    do
                        local inner = 1
                        mark('inner:' .. inner)
                    end

                    for i = 1, 2 do
                        local loop = i
                        mark('loop:' .. loop)
                    end

                    mark('after')
                end

                run()
                local actual = table.concat(log, ',')
                assert(actual == 'inner:1,loop:1,loop:2,after,outer', 'close order: ' .. actual)
                return actual
