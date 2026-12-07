-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoReadFormatsTUnitTests.cs:277
-- @test: IoReadFormatsTUnitTests.ReadNumbersStopWhereReadNumberStops
-- Compatibility notes: Test targets Lua 5.1; Lua 5.2+: hex float with exponent (5.2+); Uses injected variable: r
local function open(text)
  local f = io.tmpfile()
  f:write(text)
  f:seek('set')
  return f
end
local out = {}
local f = open('0x1p1f')
out[#out + 1] = tostring(f:read('*n')) .. '+' .. f:read('*a')
f:close()
f = open('\160' .. '5 \t\v\f\r\n7')
out[#out + 1] = tostring(f:read('*n')) .. '/' .. tostring(f:read('*n'))
f:close()
f = open(string.rep('1', 200) .. ' ' .. string.rep('2', 201) .. 'x')
local first = f:read('*n')
out[#out + 1] = (first and 'ok' or 'nil') .. '/' .. tostring(f:read('*n')) .. '/' .. #f:read('*a')
f:close()
local summary = table.concat(out, ';')
print(summary)
return summary
