-- @lua-versions: 5.2+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/StringFormatConversionTUnitTests.cs:235
-- @test: StringFormatConversionTUnitTests.FormatHexFloatRoundsHalfToEvenAndKeepsSubnormals
-- C leaves the %a leading digit and subnormal form to the library, so the text is returned, not printed.
-- Lua built as C89, like the Windows reference, rejects %a modifiers, so the call is protected.
local ok, text = pcall(string.format, '%.0a|%.1a|%.1a|%.1a|%a|%.2a|%010a|%-+10A|%#.0a|%.3a',
  1.5, 1.03125, 1.09375, 1.99, 4.9e-324, 2 ^ -1074, 1.5, 0.5, 1, -1 / math.huge)
return text
