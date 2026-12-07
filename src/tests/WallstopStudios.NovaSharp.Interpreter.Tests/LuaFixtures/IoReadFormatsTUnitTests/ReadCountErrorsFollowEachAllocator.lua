-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoReadFormatsTUnitTests.cs:541
-- @test: IoReadFormatsTUnitTests.ReadCountErrorsFollowEachAllocator
-- Compatibility notes: Test targets Lua 5.2+; Lua 5.3+: math.maxinteger (5.3+)
local f = io.tmpfile()
f:write('abc')
local legacy = _VERSION == 'Lua 5.1' or _VERSION == 'Lua 5.2'
local out = {}
local function attempt(n)
  f:seek('set')
  local ok, err = pcall(function() return f:read(n) end)
  if ok then
    return 'ok:' .. tostring(err)
  end
  err = tostring(err)
  local positioned = string.find(err, ':%(?%d') ~= nil
  return tostring(positioned) .. ':' .. (string.match(err, '%(([^()]*)%)$') or string.gsub(err, '^.*:%(?[%d,%-]+%)?: ', ''))
end
-- Lua 5.2 and later allocate a count's whole buffer before reading. No 64-bit Linux, Windows, or
-- macOS process can allocate 2^52 bytes or more, so those counts fail on every platform.
local counts = { -1, -42, -43, 0 / 0, 1 / 0, 2 ^ 52, 2 ^ 62, math.maxinteger or 2 ^ 53, (math.maxinteger or 2 ^ 53) - 1 }
for _, n in ipairs(counts) do
  local result = attempt(n)
  -- Lua 5.1 and 5.2 convert NaN to an integer as the CPU does (the smallest integer on x86-64,
  -- zero on ARM64), so there only NovaSharp's x86-64 result is checked.
  if n ~= n and legacy then
    exact = result
    result = 'cpu'
  end
  out[#out + 1] = result
end
-- Whether reference Lua can allocate less than the 2^47-byte address space depends on the
-- machine's memory and overcommit policy, so only NovaSharp's boundary is checked.
boundary = attempt(2 ^ 47 - 1) .. ';' .. attempt(2 ^ 47)
f:close()
local summary = table.concat(out, ';')
print(summary)
return summary
