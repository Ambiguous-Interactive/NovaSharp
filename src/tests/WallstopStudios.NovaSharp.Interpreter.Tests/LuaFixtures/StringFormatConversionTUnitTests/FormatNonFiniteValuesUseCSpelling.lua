-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/StringFormatConversionTUnitTests.cs:78
-- @test: StringFormatConversionTUnitTests.FormatNonFiniteValuesUseCSpelling
local nan = string.format('%f|%5.1e|%-6g|%+G', 0 / 0, 0 / 0, 0 / 0, 0 / 0):gsub('%-', '')
local summary = string.format('[%f|%5.1e|%-6g|%+G|%010f|% E]', math.huge, -math.huge,
  math.huge, math.huge, -math.huge, math.huge) .. ' ' .. nan
print(summary)
return summary
