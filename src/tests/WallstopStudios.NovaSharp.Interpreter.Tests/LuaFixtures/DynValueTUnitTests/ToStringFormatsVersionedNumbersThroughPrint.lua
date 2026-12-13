-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/DataTypes/DynValueTUnitTests.cs:744
-- @test: DynValueTUnitTests.ToStringFormatsVersionedNumbersThroughPrint
local parts = { tostring(5.0), tostring(2), tostring("x"), tostring(true) }
                print(table.concat(parts, ","))
                print(5.0, 2, "x", true)
                print(table.concat({5.0, 2.5, "x"}, "|"))
