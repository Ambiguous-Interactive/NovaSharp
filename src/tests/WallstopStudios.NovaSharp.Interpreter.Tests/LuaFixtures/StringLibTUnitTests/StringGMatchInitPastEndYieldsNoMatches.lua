-- @lua-versions: 5.4+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/StringLibTUnitTests.cs:699
-- @test: StringLibTUnitTests.StringGMatchInitPastEndYieldsNoMatches
local pastEnd = 0
for _ in string.gmatch('ab', '', 4) do pastEnd = pastEnd + 1 end
local atEnd = 0
for _ in string.gmatch('ab', '', 3) do atEnd = atEnd + 1 end
print(pastEnd, atEnd)
return pastEnd, atEnd
