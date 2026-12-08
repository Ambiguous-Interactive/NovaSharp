-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/StringFormatFiniteTUnitTests.cs:25
-- @test: StringFormatFiniteTUnitTests.FormatScansEveryDirectivePartAndKeepsLiteralText
local out = {
  string.format('[%5.2s;%-5s;%.3s;%5s]', 'abc', 'ab', 'abcdef', 'xy'),
  string.format('[%05d;%-5d;%+d;% d;%+ d;%5.3d;%.0d]', 42, 42, 5, 7, 9, 7, 0),
  string.format('[%x;%X;%#x;%#o;%o;%08X;%-#6x]', 255, 255, 255, 8, 8, 48879, 26),
  string.format('[%c%c%c;%%;100%%]', 76, 117, 97),
  string.format('[%e;%.2E;%10.3f;%-10.1f;%+.1f]', 1234.5, 0.000123, 3.14159, 2.25, 1.75),
  string.format('[%g;%.3g;%G;%g]', 0.0001, 123456, 1e-10, 1e20),
  string.format('%s and %s at %d%%', 'this', 'that', 50),
  string.format('no directives here'),
  string.format('%%d stays literal: %d', 3),
}
local summary = table.concat(out, ' ')
print(summary)
return summary
