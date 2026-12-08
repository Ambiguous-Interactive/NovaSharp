-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/StringFormatConversionTUnitTests.cs:235
-- @test: StringFormatConversionTUnitTests.FormatRejectsMalformedDirectivesWithVersionMessages
local function show(s)
  return (s:gsub('[^ -~]', function(c) return '<' .. c:byte() .. '>' end))
end
local out = {}
for _, format in ipairs({ '%y', '%5y', '%-y', '%', '%5.c', '%#c', '%05s', '%1-d', '%123d', '%------d',
  '%--------------------9f', '%#q', '%ld' }) do
  local ok, message = pcall(string.format, format, 1)
  local text = ok and ('ok:' .. message) or message:gsub("'string%.format'", "'format'")
  out[#out + 1] = show(text)
end
local summary = table.concat(out, ' | ')
print(summary)
return summary
