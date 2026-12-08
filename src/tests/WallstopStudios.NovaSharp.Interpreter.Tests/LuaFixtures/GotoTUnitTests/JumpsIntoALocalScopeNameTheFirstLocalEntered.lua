-- @lua-versions: 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/EndToEnd/GotoTUnitTests.cs:388
-- @test: GotoTUnitTests.JumpsIntoALocalScopeNameTheFirstLocalEntered
-- Compatibility notes: Test targets Lua 5.2+; Lua 5.3+: bitwise OR; Lua 5.2+: goto statement (5.2+); Lua 5.2+: label (5.2+)
local function compile(source)
  local chunk, err = load(source)
  if chunk then return 'ok' end
  return string.match(err, [[<goto .-'[^']*']])
end
local out = {
  compile('local i = 0 repeat i = i + 1 if i == 1 then goto cont end local x = i ::cont:: until i >= 2'),
  compile('do goto a local x = 1 ::a:: print(x) ::b:: end'),
  compile('do goto a local first = 1 local second = 2 ::a:: print(first, second) end'),
  compile('do do goto a end local x = 1 ::a:: print(x) end'),
  compile('do goto a local c = 1 ::a:: ; ::b:: return c end'),
}
local summary = table.concat(out, ' | ')
print(summary)
return summary
