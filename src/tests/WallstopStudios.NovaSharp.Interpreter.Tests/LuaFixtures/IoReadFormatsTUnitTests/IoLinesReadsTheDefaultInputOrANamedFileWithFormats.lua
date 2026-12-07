-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoReadFormatsTUnitTests.cs:170
-- @test: IoReadFormatsTUnitTests.IoLinesReadsTheDefaultInputOrANamedFileWithFormats
-- Compatibility notes: Test targets Lua 5.1
local function message(err)
  return string.match(tostring(err), '%((.-)%)$') or (string.gsub(tostring(err), '^.*: ', ''))
end
-- Reading to the end closes the file io.lines opened, so the file can be removed on Windows.
local function countAndDrain(iterator, ...)
  for _ in iterator do
  end
  return select('#', ...) + 1
end
local name = os.tmpname()
local file = assert(io.open(name, 'w'))
file:write('4\n5\n')
file:close()
local out = {}
io.input(name)
out[#out + 1] = type(io.lines())
out[#out + 1] = select('#', io.lines())
local ok, default = pcall(io.lines, nil, '*n')
if ok then
  out[#out + 1] = type(default())
  out[#out + 1] = type(default())
  out[#out + 1] = select('#', default())
else
  out[#out + 1] = message(default)
end
out[#out + 1] = io.type(io.input())
io.input():close()
local owned = io.lines(name, '*n')
out[#out + 1] = type(owned())
out[#out + 1] = type(owned())
out[#out + 1] = select('#', owned())
out[#out + 1] = message(select(2, pcall(owned)))
out[#out + 1] = countAndDrain(io.lines(name))
out[#out + 1] = tostring(os.remove(name))
local summary = table.concat(out, ';')
print(summary)
return summary
