-- @lua-versions: 5.2+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoOpenModeTUnitTests.cs:87
-- @test: IoOpenModeTUnitTests.InvalidModesAreRejectedWithInvalidMode
local out = {}
for _, mode in ipairs({'rw','rb+','r++','rt','x',''}) do
  local name = os.tmpname()
  local seed = assert(io.open(name, 'wb'))
  seed:write('abcdef')
  seed:close()
  local ok, file = pcall(io.open, name, mode)
  local label = mode == '' and '<empty>' or mode
  if ok and file then
    file:close()
    out[#out + 1] = label .. '=open'
  elseif ok then
    out[#out + 1] = label .. '=nil'
  else
    out[#out + 1] = label .. '=err:' .. tostring(file:match('%((.-)%)$'))
  end
  os.remove(name)
end
local summary = table.concat(out, '|')
print(summary)
return summary
