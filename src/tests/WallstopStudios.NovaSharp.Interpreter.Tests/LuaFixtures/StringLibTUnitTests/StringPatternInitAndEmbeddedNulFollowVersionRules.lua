-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/StringLibTUnitTests.cs:556
-- @test: StringLibTUnitTests.StringPatternInitAndEmbeddedNulFollowVersionRules
print(string.find('', '', 2))
print(string.find('ab', '', 3))
print(string.find('ab', '', 4))
print(string.match('ab', '', 4))
print(string.find('a\0b', 'a\0b', 1, true))
print(string.find('a\0b', 'a\0b'))
print(string.match('a\0b', 'a\0b') == nil and 'nil' or (#string.match('a\0b', 'a\0b') == 3 and 'nul-ok' or 'nul-bad'))
print(string.find('a', '%g'))
print(string.find('g', '%g'))
local ok, escaped = pcall(string.match, string.char(0), '%' .. string.char(0))
print(ok and string.format('%02x', string.byte(escaped)) or 'ERR')
local ok2, balanced = pcall(string.match, string.char(0) .. 'x' .. string.char(1), '%b' .. string.char(0) .. string.char(1))
print(ok2 and string.format('%02x%02x%02x', string.byte(balanced, 1), string.byte(balanced, 2), string.byte(balanced, 3)) or 'ERR')
local ok3, first, last = pcall(string.find, string.char(1), '[' .. string.char(0) .. '-' .. string.char(5) .. ']')
print(ok3 and (first .. ',' .. last) or 'ERR')
local ok4, gsubbed, count = pcall(string.gsub, 'a' .. string.char(0) .. 'b', '%' .. string.char(0), 'X')
print(ok4 and (string.format('%02x%02x%02x', string.byte(gsubbed, 1), string.byte(gsubbed, 2), string.byte(gsubbed, 3)) .. ',' .. count) or 'ERR')
return string.find('', '', 2)
