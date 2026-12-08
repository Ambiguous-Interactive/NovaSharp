-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/StringLibTUnitTests.cs:529
-- @test: StringLibTUnitTests.StringGSubAppendsCaptureForms
local position, positionCount = string.gsub('abc', '()b', '%1')
local embedded, embeddedCount = string.gsub('a\0bc', '%z', 'Z')
local ordered, orderedCount = string.gsub('hello', '(h)(e)', '%0%2%1')
local whole, wholeCount = string.gsub('abc', '%w', '%0%0')
print(position, positionCount)
print(embedded == 'aZbc' and 'nul-ok' or 'nul-bad', embeddedCount)
print(ordered, orderedCount)
print(whole, wholeCount)
return position, positionCount, embedded, embeddedCount,
    ordered, orderedCount, whole, wholeCount
