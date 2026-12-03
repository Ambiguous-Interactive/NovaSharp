-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/TableNextContractTUnitTests.cs:157
-- @test: TableNextContractTUnitTests.NextComparisonDoesNotAliasPendingResults
local t = { 10, 20 }
                local equal = next(t) == next(t, 1)
                print(equal)
                return equal
