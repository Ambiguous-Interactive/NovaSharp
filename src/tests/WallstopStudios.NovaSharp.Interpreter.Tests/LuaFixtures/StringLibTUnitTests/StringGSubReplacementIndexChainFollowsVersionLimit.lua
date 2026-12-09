-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/StringLibTUnitTests.cs:607
-- @test: StringLibTUnitTests.StringGSubReplacementIndexChainFollowsVersionLimit
local function chain(depth)
                    local t = { b = 'V' }
                    for i = 1, depth do
                        t = setmetatable({}, { __index = t })
                    end
                    return t
                end
                local shallowOk, shallowValue = pcall(string.gsub, 'b', 'b', chain(99))
                local deepOk, deepValue = pcall(string.gsub, 'b', 'b', chain(100))
                local modernOk, modernValue = pcall(string.gsub, 'b', 'b', chain(2000))
                local pastOk, pastValue = pcall(string.gsub, 'b', 'b', chain(2001))
                print(shallowOk, shallowValue)
                print(deepOk, deepValue)
                print(modernOk, modernValue)
                print(pastOk, pastValue)
                return shallowOk, shallowValue, deepOk, deepValue,
                    modernOk, modernValue, pastOk, pastValue
