-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/StringFormatConversionTUnitTests.cs:172
-- @test: StringFormatConversionTUnitTests.FormatQuotedLiteralFollowsTheVersion
local function show(s)
  return (s:gsub('[^ -~]', function(c) return '<' .. c:byte() .. '>' end))
end
local out = {}
for _, value in ipairs({ 1 / 3, 42, 1.0, -0.5, 1e300, math.huge, -math.huge }) do
  out[#out + 1] = string.format('%q', value)
end
out[#out + 1] = show(string.format('%q', 'a\r\0001\127"\\'))
local ok, message = pcall(string.format, '%q', {})
out[#out + 1] = ok and 'accepted' or (message:gsub("'string%.format'", "'format'"):gsub("'%?'", "'format'"))
local summary = table.concat(out, ' ')
print(summary)
return summary
