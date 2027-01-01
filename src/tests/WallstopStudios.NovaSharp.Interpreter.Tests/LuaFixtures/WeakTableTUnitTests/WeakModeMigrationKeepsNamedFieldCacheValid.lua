-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:430
-- @test: WeakTableTUnitTests.WeakModeMigrationKeepsNamedFieldCacheValid
local meta = {}
                local t = setmetatable({}, meta)
                t[1] = 'one'
                t[2] = 'two'
                t.a = 'A'
                local function readField()
                    return t.a
                end
                local before = readField()
                meta.__mode = 'k'
                collectgarbage('collect')
                collectgarbage('collect')
                local after = readField()
                print(before, after, t[1] == 'one')
                local outcome = before == 'A'
                    and after == 'A'
                    and t[1] == 'one'
                    and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
