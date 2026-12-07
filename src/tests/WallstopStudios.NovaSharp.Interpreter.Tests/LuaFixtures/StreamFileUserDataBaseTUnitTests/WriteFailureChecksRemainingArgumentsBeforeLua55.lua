-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/StreamFileUserDataBaseTUnitTests.cs:138
-- @test: StreamFileUserDataBaseTUnitTests.WriteFailureChecksRemainingArgumentsBeforeLua55
-- Compatibility notes: Test targets Lua 5.5+; Uses injected variable: file
local function show(...)
  local out = { select('#', ...) }
  for i = 1, select('#', ...) do
    local v = select(i, ...)
    out[#out + 1] = type(v) == 'number' and string.format('%d', v) or tostring(v)
  end
  return table.concat(out, ',')
end
local first = show(file:write('ab', 'c', 'd'))
local ok, result = pcall(function()
  return show(file:write('ab', 'c', {}))
end)
local second = ok and result or string.match(tostring(result), 'bad argument #%d+')
  .. ' ' .. string.match(tostring(result), '%(([^()]*)%)$')
return first .. ';' .. tostring(ok) .. ':' .. second
