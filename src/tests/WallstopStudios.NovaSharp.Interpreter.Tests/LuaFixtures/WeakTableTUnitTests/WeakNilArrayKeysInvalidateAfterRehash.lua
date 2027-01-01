-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/WeakTableTUnitTests.cs:839
-- @test: WeakTableTUnitTests.WeakNilArrayKeysInvalidateAfterRehash
local weak = setmetatable({}, { __mode = 'v' })
                weak[1], weak[2], weak[3], weak[4] = true, true, true, true
                weak[1], weak[2], weak[3] = nil, nil, nil
                local beforeOk, beforeKey, beforeValue = pcall(next, weak, 1)
                weak[5] = true
                local afterOk = pcall(next, weak, 1)
                print(beforeOk, beforeKey, beforeValue, afterOk)
                local outcome = beforeOk
                    and beforeKey == 4
                    and beforeValue == true
                    and not afterOk
                    and 'PASS' or 'FAIL'
                print(outcome)
                return outcome
