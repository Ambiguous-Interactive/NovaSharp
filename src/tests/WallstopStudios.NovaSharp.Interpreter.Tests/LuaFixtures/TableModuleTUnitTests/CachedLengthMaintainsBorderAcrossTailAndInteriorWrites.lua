-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/TableModuleTUnitTests.cs:909
-- @test: TableModuleTUnitTests.CachedLengthMaintainsBorderAcrossTailAndInteriorWrites
local t = { 1, 2, 3, 4, 5, 6, nil, 8 }
                local before = #t
                print((before == 6 or before == 8), t[7] == nil, t[8])
                t[8] = nil
                print(#t, t[7] == nil, t[8] == nil)
                return t
