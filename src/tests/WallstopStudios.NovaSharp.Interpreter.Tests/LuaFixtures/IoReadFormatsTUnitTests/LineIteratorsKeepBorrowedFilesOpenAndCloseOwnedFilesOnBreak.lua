-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoReadFormatsTUnitTests.cs:219
-- @test: IoReadFormatsTUnitTests.LineIteratorsKeepBorrowedFilesOpenAndCloseOwnedFilesOnBreak
local function message(err)
  return string.match(tostring(err), '%((.-)%)$') or (string.gsub(tostring(err), '^.*: ', ''))
end
local name = os.tmpname()
local w = assert(io.open(name, 'w'))
w:write('1\n2\n3\n')
w:close()
local out = {}
local f = assert(io.open(name))
for line in f:lines() do
  out[#out + 1] = line
  break
end
out[#out + 1] = io.type(f)
local ok, err = pcall(f:lines('*z'))
out[#out + 1] = tostring(ok) .. ':' .. message(err)
out[#out + 1] = io.type(f)
out[#out + 1] = f:read('*l')
f:close()
local handle
local function owned()
  local it, state, control, closing = io.lines(name)
  handle = closing
  return it, state, control, closing
end
for line in owned() do
  out[#out + 1] = line
  break
end
out[#out + 1] = handle and io.type(handle) or 'no handle'
os.remove(name)
local summary = table.concat(out, ';')
print(summary)
return summary
