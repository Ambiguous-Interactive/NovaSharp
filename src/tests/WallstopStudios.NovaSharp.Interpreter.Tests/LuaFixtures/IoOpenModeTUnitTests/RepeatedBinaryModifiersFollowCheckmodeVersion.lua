-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoOpenModeTUnitTests.cs:246
-- @test: IoOpenModeTUnitTests.RepeatedBinaryModifiersFollowCheckmodeVersion
-- Compatibility notes: Windows reference Lua aborts when fopen receives repeated b modifiers; NovaSharp expected values were verified against Linux Lua 5.1-5.5.
local out = {}
for _, mode in ipairs({'rbb','wbb','r+bb'}) do
  local name = os.tmpname()
  local seed = assert(io.open(name, 'wb'))
  seed:write('x')
  seed:close()
  local ok, file = pcall(io.open, name, mode)
  if ok and file then
    file:close()
    out[#out + 1] = mode .. '=open'
  elseif ok then
    out[#out + 1] = mode .. '=nil'
  else
    out[#out + 1] = mode .. '=err:' .. tostring(file:match('%((.-)%)$'))
  end
  os.remove(name)
end
local summary = table.concat(out, '|')
print(summary)
return summary
