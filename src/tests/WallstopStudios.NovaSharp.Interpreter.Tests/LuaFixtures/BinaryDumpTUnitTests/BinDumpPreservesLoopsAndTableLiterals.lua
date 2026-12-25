-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/BinaryDumpTUnitTests.cs:64
-- @test: BinaryDumpTUnitTests.BinDumpPreservesLoopsAndTableLiterals
local load_chunk = loadstring or load
                local dumped = string.dump(function(n)
                    local t = { 'a', 'b', 'c' }
                    local total = 0
                    for i = 1, n do
                        total = total + (i % 3)
                    end
                    return total .. t[2]
                end)
                local fn = load_chunk(dumped)
                return fn(7)
