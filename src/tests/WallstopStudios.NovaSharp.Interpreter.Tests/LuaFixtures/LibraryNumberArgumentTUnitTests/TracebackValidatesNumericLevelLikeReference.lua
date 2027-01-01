-- @lua-versions: 5.2+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/CoreLib/LibraryNumberArgumentTUnitTests.cs:253
-- @test: LibraryNumberArgumentTUnitTests.TracebackValidatesNumericLevelLikeReference
-- Compatibility notes: Test targets Lua 5.1; Lua 5.3+: bitwise OR; Lua 5.2+: debug.traceback with nil level (5.2+)
local function outcome(call)
  local ok, value = pcall(call)
  if ok then return 'ok' end
  local message = tostring(value)
  if message:find('number expected', 1, true) then return 'not-number' end
  if message:find('number has no integer representation', 1, true) then return 'no-int' end
  return 'error'
end
local co = coroutine.create(function() end)
local summary = table.concat({
  outcome(function() return debug.traceback('x', 'nope') end),
  outcome(function() return debug.traceback('x', 1.5) end),
  outcome(function() return debug.traceback('x', '0x1') end),
  outcome(function() return debug.traceback(co, 'x', 'nope') end),
  outcome(function() return debug.traceback(co, 'x', 1.5) end),
  outcome(function() return debug.traceback('x', nil) end),
}, '|')
print(summary)
return summary
