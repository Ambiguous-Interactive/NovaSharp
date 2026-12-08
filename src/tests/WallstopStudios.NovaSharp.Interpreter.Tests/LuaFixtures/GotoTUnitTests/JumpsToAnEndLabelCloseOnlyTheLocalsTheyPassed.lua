-- @lua-versions: 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/GotoTUnitTests.cs:432
-- @test: GotoTUnitTests.JumpsToAnEndLabelCloseOnlyTheLocalsTheyPassed
-- Compatibility notes: Test targets Lua 5.2+; Lua 5.4+: close attribute; Lua 5.2+: goto statement (5.2+); Lua 5.2+: label (5.2+)
local log = {}
local function closer(name)
  return setmetatable({}, { __close = function() log[#log + 1] = name end })
end
for i = 1, 3 do
  if i == 2 then goto continue end
  local c <close> = closer('loop' .. i)
  log[#log + 1] = 'body' .. i
  ::continue::
end
do local a <close> = closer('a') end
do
  if #log > 0 then goto skip end
  local b <close> = closer('b')
  log[#log + 1] = 'unreached'
  ::skip::
end
do
  local outer <close> = closer('outer')
  do
    local inner <close> = closer('inner')
    if inner then goto finish end
  end
  local after <close> = closer('after')
  log[#log + 1] = 'unreached'
  ::finish::
end
local summary = table.concat(log, ' ')
print(summary)
return summary
