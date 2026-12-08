-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/StringLibTUnitTests.cs:639
-- @test: StringLibTUnitTests.StringPatternCaptureErrorsFollowVersionWording
print(select(2, pcall(string.gsub, 'a', 'a', '%9')))
print(select(2, pcall(string.match, 'a', '%1')))
return select(2, pcall(string.gsub, 'a', 'a', '%9'))
