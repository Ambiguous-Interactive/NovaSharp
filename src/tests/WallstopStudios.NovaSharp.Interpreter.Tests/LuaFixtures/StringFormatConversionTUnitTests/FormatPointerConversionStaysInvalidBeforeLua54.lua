-- @lua-versions: 5.1-5.3
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/StringFormatConversionTUnitTests.cs:424
-- @test: StringFormatConversionTUnitTests.FormatPointerConversionStaysInvalidBeforeLua54
local cases = { '%p', '%5p', '%-5p', '%.3p', '%010p', '%p%p' }
local out = {}
for _, spec in ipairs(cases) do
  local ok, message = pcall(string.format, spec, 1, 2)
  out[#out + 1] = ok and ('ok:' .. message)
    or (message:gsub("'string%.format'", "'format'"):gsub("'%?'", "'format'"))
end
local summary = table.concat(out, '|')
print(summary)
return summary
