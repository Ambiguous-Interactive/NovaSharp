-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoReadFormatsTUnitTests.cs:63
-- @test: IoReadFormatsTUnitTests.ReadStopsAtTheFirstFormatThatFails
-- Compatibility notes: Test targets Lua 5.1
local function show(...)
  local parts = { select('#', ...) }
  for i = 1, select('#', ...) do
    parts[#parts + 1] = tostring((select(i, ...)))
  end
  return table.concat(parts, ',')
end
local f = io.tmpfile()
f:write('12 abc\n+\nlast')
f:seek('set')
local out = {
  show(f:read('*n', '*n', '*l')),
  show(f:read('*l')),
}
-- A failed number keeps a lone sign consumed. Lua 5.1 and 5.2 read numbers with fscanf, and
-- BSD libc pushes the sign back, so there only NovaSharp's glibc result is checked.
exact = show(f:read('*n')) .. ' ' .. show(f:read('*l'))
out[#out + 1] = (_VERSION == 'Lua 5.1' or _VERSION == 'Lua 5.2') and 'fscanf' or exact
out[#out + 1] = show(f:read('*l', 10, 0))
out[#out + 1] = show(f:read(0))
out[#out + 1] = show(f:read('*a', '*a'))
f:close()
local summary = table.concat(out, ' ')
print(summary)
return summary
