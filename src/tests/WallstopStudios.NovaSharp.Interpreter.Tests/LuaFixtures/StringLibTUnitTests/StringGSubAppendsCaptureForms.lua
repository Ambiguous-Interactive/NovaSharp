-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/StringLibTUnitTests.cs:529
-- @test: StringLibTUnitTests.StringGSubAppendsCaptureForms
local position = string.gsub('abc', '()b', '%1')
local embedded = string.gsub('a\0bc', '%z', 'Z')
local ordered = string.gsub('hello', '(h)(e)', '%0%2%1')
local whole = string.gsub('abc', '%w', '%0%0')
print(position)
print(embedded == 'aZbc' and 'nul-ok' or 'nul-bad')
print(ordered)
print(whole)
return position, embedded, ordered, whole
