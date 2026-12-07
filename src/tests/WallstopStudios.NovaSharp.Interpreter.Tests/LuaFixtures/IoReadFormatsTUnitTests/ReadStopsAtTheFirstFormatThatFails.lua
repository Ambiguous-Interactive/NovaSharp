-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoReadFormatsTUnitTests.cs:63
-- @test: IoReadFormatsTUnitTests.ReadStopsAtTheFirstFormatThatFails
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
  show(f:read('*n')),
  show(f:read('*l')),
  show(f:read('*l', 10, 0)),
  show(f:read(0)),
  show(f:read('*a', '*a')),
}
f:close()
local summary = table.concat(out, ' ')
print(summary)
return summary
