-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoOpenModeTUnitTests.cs:35
-- @test: IoOpenModeTUnitTests.OpenModesFollowFopenSemantics
local modes = {'r','w','a','r+','w+','a+','rb','wb','ab','r+b','w+b','a+b'}
local out = {}
local function readAll(path)
  local f = assert(io.open(path, 'rb'))
  local content = f:read('*a')
  f:close()
  return content
end
for _, mode in ipairs(modes) do
  local missing = os.tmpname()
  os.remove(missing)
  local created = io.open(missing, mode)
  local missingResult = created ~= nil and 'open' or 'nil'
  if created then created:close() end
  os.remove(missing)

  local existing = os.tmpname()
  local seed = assert(io.open(existing, 'wb'))
  seed:write('abcdef')
  seed:close()
  local opened = io.open(existing, mode)
  local existingResult
  if not opened then
    existingResult = 'nil'
  else
    opened:write('XY')
    opened:close()
    existingResult = readAll(existing)
  end
  os.remove(existing)
  out[#out + 1] = mode .. ':' .. missingResult .. ':' .. existingResult
end
for _, mode in ipairs({'a','a+','ab','a+b'}) do
  local existing = os.tmpname()
  local seed = assert(io.open(existing, 'wb'))
  seed:write('abcdef')
  seed:close()
  local opened = assert(io.open(existing, mode))
  local seekResult = opened:seek('set', 2)
  opened:write('Z')
  opened:close()
  out[#out + 1] = mode .. ':seek=' .. tostring(seekResult) .. ':' .. readAll(existing)
  os.remove(existing)
end
local summary = table.concat(out, '|')
print(summary)
return summary
