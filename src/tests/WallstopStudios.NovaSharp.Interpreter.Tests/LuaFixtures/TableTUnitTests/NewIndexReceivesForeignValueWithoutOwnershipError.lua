-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/TableTUnitTests.cs:247
-- @test: TableTUnitTests.NewIndexReceivesForeignValueWithoutOwnershipError
local seen = nil
                local t = setmetatable({}, { __newindex = function(_, _, value) seen = value end })
                t.missing = foreign()
                return tostring(rawequal(seen, foreign()))
