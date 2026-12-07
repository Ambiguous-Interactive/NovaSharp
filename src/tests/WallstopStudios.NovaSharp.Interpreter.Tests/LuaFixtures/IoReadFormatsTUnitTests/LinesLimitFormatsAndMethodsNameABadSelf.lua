-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoReadFormatsTUnitTests.cs:417
-- @test: IoReadFormatsTUnitTests.LinesLimitFormatsAndMethodsNameABadSelf
-- Compatibility notes: Test targets Lua 5.1
local unpack = table.unpack or unpack
local f = io.tmpfile()
local out = {}
local function count(n, method)
  local formats = {}
  for i = 1, n do formats[i] = '*l' end
  local ok, err
  if method then
    ok, err = pcall(function() return f:lines(unpack(formats)) end)
  else
    ok, err = pcall(f.lines, f, unpack(formats))
  end
  return ok and 'ok' or (string.match(tostring(err), 'bad argument #%d+') .. ' ' .. string.match(tostring(err), '%(([^()]*)%)$'))
end
for _, n in ipairs({ 17, 18, 250, 251 }) do
  out[#out + 1] = n .. '=' .. count(n, false) .. '/' .. count(n, true)
end
local ok, err = pcall(function() local o = { read = f.read } return o:read() end)
out[#out + 1] = string.match(tostring(err), "calling '%w+' on bad self %b()")
ok, err = pcall(function() local o = { seek = f.seek } return o.seek(o) end)
out[#out + 1] = string.match(tostring(err), "bad argument #%d+ to '%w+' %b()") or tostring(err)
f:close()
local summary = table.concat(out, ';')
print(summary)
return summary
