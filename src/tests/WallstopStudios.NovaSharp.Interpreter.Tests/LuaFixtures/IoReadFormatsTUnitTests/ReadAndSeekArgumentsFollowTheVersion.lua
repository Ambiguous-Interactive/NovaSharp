-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoReadFormatsTUnitTests.cs:319
-- @test: IoReadFormatsTUnitTests.ReadAndSeekArgumentsFollowTheVersion
-- Compatibility notes: Test targets Lua 5.1
local function message(err)
  return string.match(tostring(err), '%(([^()]*)%)$') or (string.gsub(tostring(err), '^.*: ', ''))
end
local function try(...)
  local ok, value = pcall(...)
  return ok and tostring(value) or 'error:' .. message(value)
end
local f = io.tmpfile()
f:write('abcdef')
f:seek('set')
local out = {
  try(f.read, f, {}),
  try(f.read, f, true),
  try(f.read, f, 2.7),
  try(f.read, f, -0.7),
  try(f.read, f, -1),
  try(f.seek, f, 'set', 1.5),
  try(f.seek, f, 'set', 2),
  try(f.setvbuf, f, 'no', 'x'),
  try(f.setvbuf, f, 'no', 1.5),
}
f:close()
local summary = table.concat(out, ';')
print(summary)
return summary
