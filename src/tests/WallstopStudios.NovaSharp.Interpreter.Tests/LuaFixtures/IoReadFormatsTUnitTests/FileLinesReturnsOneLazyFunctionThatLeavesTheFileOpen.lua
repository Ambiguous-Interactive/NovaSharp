-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoReadFormatsTUnitTests.cs:107
-- @test: IoReadFormatsTUnitTests.FileLinesReturnsOneLazyFunctionThatLeavesTheFileOpen
local function message(err)
  return (string.gsub(tostring(err), '^.*: ', ''))
end
local f = io.tmpfile()
f:write('10\n20 30\nthree\n')
f:seek('set')
local out = { type(f:lines()), select('#', f:lines()) }
local it = f:lines()
out[#out + 1] = it()
out[#out + 1] = f:read('*l')
out[#out + 1] = it()
out[#out + 1] = select('#', it())
out[#out + 1] = io.type(f)
f:seek('set')
local values = {}
for a, b in f:lines('*n', '*n') do
  values[#values + 1] = tostring(a) .. '/' .. tostring(b)
end
out[#out + 1] = table.concat(values, ' ')
f:close()
out[#out + 1] = message(select(2, pcall(it)))
out[#out + 1] = message(select(2, pcall(f.lines, f)))
local summary = table.concat(out, ';')
print(summary)
return summary
