-- @lua-versions: 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/CoreLibArgumentViewTUnitTests.cs:205
-- @test: CoreLibArgumentViewTUnitTests.MetaTableCallsUseStackOnlyArgumentsWithoutWrapperAllocations
-- Compatibility notes: Test targets Lua 5.5+; Lua 5.2+: rawlen function
local tableForProbe = {}
                local metatableForProbe = {}
                local function probe(n)
                    local total = 0
                    for i = 1, n do
                        rawset(tableForProbe, 'x', i)
                        total = total + rawget(tableForProbe, 'x')
                        if rawequal(tableForProbe, tableForProbe) then
                            total = total + 1
                        end
                        if rawlen(tableForProbe) >= 0 then
                            total = total + 1
                        end
                        if getmetatable(tableForProbe) == nil then
                            total = total + 1
                        end
                        setmetatable(tableForProbe, metatableForProbe)
                        setmetatable(tableForProbe, nil)
                    end
                    return total
                end
                print(probe(3))
                return probe
