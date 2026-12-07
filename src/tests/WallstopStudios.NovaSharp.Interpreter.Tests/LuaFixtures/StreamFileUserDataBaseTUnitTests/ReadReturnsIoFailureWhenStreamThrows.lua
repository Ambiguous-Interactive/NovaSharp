-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/StreamFileUserDataBaseTUnitTests.cs:65
-- @test: StreamFileUserDataBaseTUnitTests.ReadReturnsIoFailureWhenStreamThrows
-- Compatibility notes: Test targets Lua 5.5+; Uses injected variable: file
local function show(...)
  local out = { select('#', ...) }
  for i = 1, select('#', ...) do
    local v = select(i, ...)
    out[#out + 1] = type(v) == 'number' and string.format('%d', v) or tostring(v)
  end
  return table.concat(out, ',')
end
local partial = show(file:read(2, '*l'))
local all = show(file:read('*a'))
local ok, err = pcall(function() for line in file:lines() do end end)
return partial .. ';' .. all .. ';' .. tostring(ok) .. ':' .. string.gsub(tostring(err), '^.*: ', '')
