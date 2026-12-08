-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/StringFormatConversionTUnitTests.cs:54
-- @test: StringFormatConversionTUnitTests.FormatAlternateFlagKeepsTheDecimalPoint
local summary = string.format('%#g|%#.0f|%#.0e|%#.3g|%#x|%#o|%#.0g|%#10.3G|%-#8.0f|',
  1, 1, 5, 100, 255, 8, 0, 1e-10, 2)
print(summary)
return summary
