-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:909
-- @test: WeakTableTUnitTests.WeakTableCursorValidationMatchesReference
local array = setmetatable({true}, { __mode = 'v' })
                local hash = setmetatable({}, { __mode = 'v' })
                hash[2] = true
                local intArray = pcall(next, array, 1)
                local floatArray = pcall(next, array, 1.0)
                local intHash = pcall(next, hash, 2)
                local floatHash = pcall(next, hash, 2.0)
                local outcome = tostring(intArray) .. ',' .. tostring(floatArray) .. ',' .. tostring(intHash) .. ',' .. tostring(floatHash)
                print(outcome)
                return outcome
