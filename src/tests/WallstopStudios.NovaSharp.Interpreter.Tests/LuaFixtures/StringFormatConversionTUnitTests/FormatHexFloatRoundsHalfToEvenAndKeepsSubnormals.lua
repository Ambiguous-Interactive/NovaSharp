-- @lua-versions: 5.2+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/StringFormatConversionTUnitTests.cs:211
-- @test: StringFormatConversionTUnitTests.FormatHexFloatRoundsHalfToEvenAndKeepsSubnormals
local summary = string.format('%.0a|%.1a|%.1a|%.1a|%a|%.2a|%010a|%-+10A|%#.0a|%.3a',
  1.5, 1.03125, 1.09375, 1.99, 4.9e-324, 2 ^ -1074, 1.5, 0.5, 1, -1 / math.huge)
print(summary)
return summary
