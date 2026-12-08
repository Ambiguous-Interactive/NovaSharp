-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/StringFormatConversionTUnitTests.cs:59
-- @test: StringFormatConversionTUnitTests.FormatAlternateFlagKeepsTheDecimalPoint
local summary = string.format('%#g|%#.0f|%#.0e|%#.3g|%#x|%#o|%#.0g|%#10.3G|%-#8.0f|%#.3g|',
  1, 1, 5, 100, 255, 8, 0, 1e-10, 2, 1000)
print(summary)
-- When rounding alone carries a fixed-style %#g value into exponent form, glibc keeps no fraction digits where the C standard keeps them, so these are returned, not printed.
return summary .. ' ' .. string.format('%#.3g|%#g|%#10.2G', 999.9, 999999.5, -99.97)
