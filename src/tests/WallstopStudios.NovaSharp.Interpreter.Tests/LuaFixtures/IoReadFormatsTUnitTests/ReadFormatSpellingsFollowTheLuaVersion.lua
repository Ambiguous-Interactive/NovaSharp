-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoReadFormatsTUnitTests.cs:26
-- @test: IoReadFormatsTUnitTests.ReadFormatSpellingsFollowTheLuaVersion
local f = io.tmpfile()
f:write('7\nline\nrest')
local out = {}
for _, format in ipairs({ '*n', 'n', '*l', 'l', '*L', 'L', '*a', 'a', '*line', '*x', 'x', '' }) do
  f:seek('set')
  local ok, value = pcall(f.read, f, format)
  local shown = ok and string.gsub(tostring(value), '\n', '|') or string.match(tostring(value), '%((.-)%)$')
  out[#out + 1] = format .. '=' .. shown
end
f:close()
local summary = table.concat(out, ' ')
print(summary)
return summary
