namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Modules
{
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    internal sealed class TableSortTUnitTests
    {
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public void SortUsesBuiltInStringOrderAndReturnsNoValues(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                local calls = 0
                debug.setmetatable('', { __lt = function(a, b)
                    calls = calls + 1
                    return a > b
                end })

                local values = {'c', 'a', 'b'}
                local count = select('#', table.sort(values))
                assert(table.concat(values) == 'abc', 'default string order')
                assert(calls == 0, 'string pairs bypass __lt')
                assert(count == 0, 'default sort return count')

                local function descending(a, b) return a > b end
                assert(select('#', table.sort(values, descending)) == 0, 'explicit sort return count')
                assert(table.concat(values) == 'cba', 'explicit comparator')

                local mt = { __lt = function(a, b) return a.rank < b.rank end }
                local first = setmetatable({rank = 1}, mt)
                local second = setmetatable({rank = 2}, mt)
                local objects = {second, first}
                assert(select('#', table.sort(objects)) == 0, 'metamethod sort return count')
                assert(objects[1] == first and objects[2] == second, 'metamethod order')

                assert(select('#', table.sort({})) == 0, 'empty sort return count')
                local singleton = {'only'}
                assert(select('#', table.sort(singleton)) == 0, 'singleton sort return count')
                assert(singleton[1] == 'only', 'singleton value')

                local function fails() error('protected comparison') end
                local function succeeds() end
                local callbacks = {fails, succeeds}
                table.sort(callbacks, pcall)
                assert(callbacks[1] == succeeds, 'native comparator first result')

                local function compare(a, b) return a > b, true end
                local numbers = {1, 2}
                table.sort(numbers, compare)
                assert(numbers[1] == 2, 'Lua comparator first result')
                "
            );
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public void SortValidatesComparatorAfterGettingLength(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                local reads = 0
                local function check(length, shouldSucceed)
                    local values = setmetatable({2, 1}, { __len = function()
                        reads = reads + 1
                        return length
                    end })
                    local ok, result = pcall(function()
                        return select('#', table.sort(values, false))
                    end)
                    assert(ok == shouldSucceed, 'comparator validation')
                    if ok then
                        assert(result == 0, 'short sort return count')
                    else
                        assert(result:find('function expected', 1, true), 'invalid comparator diagnostic')
                    end
                    assert(values[1] == 2 and values[2] == 1, 'values before sorting')
                end

                check(1, _VERSION ~= 'Lua 5.1' and _VERSION ~= 'Lua 5.2')
                check(2, false)
                assert(reads == (_VERSION == 'Lua 5.1' and 0 or 2), 'length reads')
                "
            );
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public void SortPlainNumericSnapshotPreservesOrderingAndTypes(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                local values = {}
                for i = 1, 32 do
                    values[i] = i * 2
                    values[i + 32] = i * 2 + 0.5
                end

                for i = #values, 2, -1 do
                    local j = (i * 37) % #values + 1
                    values[i], values[j] = values[j], values[i]
                end

                table.sort(values)
                for i = 1, 32 do
                    local integer = values[2 * i - 1]
                    local float = values[2 * i]
                    assert(integer == i * 2 and math.type(integer) == 'integer', 'integer ' .. i)
                    assert(float == i * 2 + 0.5 and math.type(float) == 'float', 'float ' .. i)
                end

                local reads = 0
                local guarded = setmetatable({3, 1, 2}, {
                    __len = function()
                        reads = reads + 1
                        return 3
                    end,
                })
                table.sort(guarded)
                assert(reads == 1, 'metatable length reads')
                assert(guarded[1] == 1 and guarded[2] == 2 and guarded[3] == 3, 'metatable order')

                local mt = { __lt = function(left, right) return left.rank < right.rank end }
                local objects = {}
                for i = 1, 32 do
                    objects[i] = setmetatable({ rank = 33 - i }, mt)
                end
                table.sort(objects)
                for i = 1, 32 do
                    assert(objects[i].rank == i, 'object order ' .. i)
                end

                local numberCalls = 0
                debug.setmetatable(0, {
                    __lt = function()
                        numberCalls = numberCalls + 1
                        return false
                    end,
                })
                local numbers = {}
                for i = 1, 32 do
                    numbers[i] = 33 - i
                end
                table.sort(numbers)
                assert(numberCalls == 0, 'number metatable must not handle number pairs')
                for i = 1, 32 do
                    assert(numbers[i] == i, 'number order ' .. i)
                end
                "
            );
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public void SortPlainNumericSnapshotMatchesLivePathForEqualValues(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                local function makeValues()
                    local values = {}
                    for i = 1, 16 do
                        values[i] = i
                        values[i + 16] = i + 0.0
                    end
                    values[33] = -0.0
                    values[34] = 0.0
                    values[35] = 9007199254740992
                    values[36] = 9007199254740993
                    values[37] = 0 / 0
                    for i = #values, 2, -1 do
                        local j = (i * 37) % #values + 1
                        values[i], values[j] = values[j], values[i]
                    end
                    return values
                end

                local function render(values)
                    local parts = {}
                    for i = 1, #values do
                        local value = values[i]
                        local text = value ~= value and 'nan' or tostring(value)
                        parts[i] = math.type(value) .. ':' .. text
                    end
                    return table.concat(parts, ',')
                end

                local fast = makeValues()
                local live = setmetatable(makeValues(), { __name = 'live' })
                table.sort(fast)
                table.sort(live)
                print(render(fast))
                assert(render(fast) == render(live), 'fast/live order mismatch')
                "
            );
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public void SortChecksFullLengthBeforeDecidingWhetherToSort(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(
                @"
                local function check(length, diagnostic)
                    local values = setmetatable({}, { __len = function() return length end })
                    local ok, result = pcall(function()
                        return select('#', table.sort(values, false))
                    end)
                    if diagnostic then
                        assert(not ok and result:find(diagnostic, 1, true), tostring(length))
                    else
                        assert(ok and result == 0, 'nontrivial length check')
                    end
                end
                check(0.5, 'object length is not an integer')
                check(1 / 0, 'object length is not an integer')
                check(2147483647, 'array too big')
                check(2147483648, 'array too big')
                check(-2147483649)
                "
            );
        }
    }
}
