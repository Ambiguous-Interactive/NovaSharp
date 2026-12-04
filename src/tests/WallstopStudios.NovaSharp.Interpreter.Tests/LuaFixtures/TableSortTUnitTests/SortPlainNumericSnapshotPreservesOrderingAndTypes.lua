-- @lua-versions: 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/TableSortTUnitTests.cs:97
-- @test: TableSortTUnitTests.SortPlainNumericSnapshotPreservesOrderingAndTypes
-- Compatibility notes: Test targets Lua 5.3+; Lua 5.3+: math.type (5.3+)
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
