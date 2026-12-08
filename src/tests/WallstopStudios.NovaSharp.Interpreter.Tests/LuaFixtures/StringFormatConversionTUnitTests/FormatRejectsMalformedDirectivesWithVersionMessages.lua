-- @lua-versions: all
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/StringFormatConversionTUnitTests.cs:262
-- @test: StringFormatConversionTUnitTests.FormatRejectsMalformedDirectivesWithVersionMessages
local function show(s)
  return (s:gsub('[^ -~]', function(c) return '<' .. c:byte() .. '>' end))
end
local function run(formats)
  local out = {}
  for _, format in ipairs(formats) do
    local ok, message = pcall(string.format, format, 1)
    local text = ok and ('ok:' .. message) or message:gsub("'string%.format'", "'format'")
    out[#out + 1] = show(text)
  end
  return table.concat(out, ' | ')
end
local summary = run({ '%y', '%5y', '%-y', '%', '%5.c', '%#c', '%1-d', '%123d', '%------d',
  '%--------------------9f', '%#q', '%ld' })
print(summary)
-- C leaves the 0 flag undefined for %s, so before Lua 5.4 its padding depends on the C library: returned, not printed.
return summary .. ' || ' .. run({ '%05s' })
