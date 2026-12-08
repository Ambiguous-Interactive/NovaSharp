-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/StringLibTUnitTests.cs:551
-- @test: StringLibTUnitTests.StringPatternInitAndEmbeddedNulFollowVersionRules
print(string.find('', '', 2))
print(string.find('ab', '', 3))
print(string.find('ab', '', 4))
print(string.match('ab', '', 4))
print(string.find('a\0b', 'a\0b', 1, true))
print(string.find('a\0b', 'a\0b'))
print(string.match('a\0b', 'a\0b'))
print(string.find('a', '%g'))
print(string.find('g', '%g'))
return string.find('', '', 2)
