-- @lua-versions: 5.2, 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/GotoTUnitTests.cs:305
-- @test: GotoTUnitTests.LabelsAtTheEndOfABlockAreOutsideItsLocals
-- Compatibility notes: Test targets Lua 5.2+; Lua 5.2+: goto statement (5.2+); Lua 5.2+: label (5.2+); Lua 5.2+: load with string arg (5.2+)
local out = {}
local i = 0
while i < 2 do
  i = i + 1
  if i == 1 then goto continue end
  local x = i
  out[#out + 1] = 'while' .. x
  ::continue::
end
for j = 1, 3 do
  if j == 2 then goto skip end
  local y = j * 10
  out[#out + 1] = 'for' .. y
  ::skip::
end
for _, k in ipairs({ 'p', 'q' }) do
  if k == 'p' then goto next_item end
  local z = k
  out[#out + 1] = 'in' .. z
  ::next_item::
end
local n = 0
repeat
  n = n + 1
  do
    if n == 1 then goto inner end
    local w = n
    out[#out + 1] = 'do' .. w
    ::inner::
  end
until n >= 2
if n > 0 then
  if n > 1 then goto then_end end
  local t = n
  out[#out + 1] = 'then' .. t
  ::then_end::
else
  out[#out + 1] = 'else'
end
do
  if n > 1 then goto voids end
  local v = n
  out[#out + 1] = 'void' .. v
  ::voids:: ;
  ::more:: ; ;
end
local function body(flag)
  if flag then goto done end
  local b = 'body'
  out[#out + 1] = b
  ::done::
end
body(true)
body(false)
local chunk = load('goto fin local m = 1 print(m) ::fin::')
out[#out + 1] = 'chunk' .. tostring(chunk ~= nil)
local summary = table.concat(out, ' ')
print(summary)
return summary
