-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/StringLibTUnitTests.cs:636
-- @test: StringLibTUnitTests.StringGMatchRepeatedEmptyMatchFollowsVersionRules
local function collect(s, p)
    local count = 0
    for _ in string.gmatch(s, p) do count = count + 1 end
    return count
end
print(collect('a', 'a*'), collect('abc', 'a*'), collect('aaa', 'a?'))
print(collect('ab', '.*'), collect('ab', ''), collect('x1y', '(%d*)'))
return collect('a', 'a*'), collect('abc', 'a*'), collect('aaa', 'a?'),
    collect('ab', '.*'), collect('ab', ''), collect('x1y', '(%d*)')
