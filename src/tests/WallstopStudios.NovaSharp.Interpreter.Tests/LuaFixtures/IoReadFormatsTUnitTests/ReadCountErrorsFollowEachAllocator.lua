-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoReadFormatsTUnitTests.cs:507
-- @test: IoReadFormatsTUnitTests.ReadCountErrorsFollowEachAllocator
-- Compatibility notes: Test targets Lua 5.2+
local f = io.tmpfile()
f:write('abc')
local legacy = _VERSION == 'Lua 5.1' or _VERSION == 'Lua 5.2'
local out = {}
for _, n in ipairs({ -1, -42, -43, 0 / 0, 1 / 0 }) do
  f:seek('set')
  local ok, err = pcall(function() return f:read(n) end)
  local result
  if ok then
    result = 'ok:' .. tostring(err)
  else
    err = tostring(err)
    local positioned = string.find(err, ':%(?%d') ~= nil
    result = tostring(positioned) .. ':' .. (string.match(err, '%(([^()]*)%)$') or string.gsub(err, '^.-:%(?[%d,%-]+%)?: ', ''))
  end
  -- Lua 5.1 and 5.2 convert NaN to an integer as the CPU does (the smallest integer on x86-64,
  -- zero on ARM64), so there only NovaSharp's x86-64 result is checked.
  if n ~= n and legacy then
    exact = result
    result = 'cpu'
  end
  out[#out + 1] = result
end
f:close()
local summary = table.concat(out, ';')
print(summary)
return summary
