-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoModuleTUnitTests.cs:693
-- @test: IoModuleTUnitTests.ClosedDefaultFilesRaiseTheVersionMessage
-- Compatibility notes: Test targets Lua 5.1
local function try(f, ...)
  local ok, value = pcall(f, ...)
  if ok then
    return 'ok:' .. tostring(io.type(value) or value)
  end
  return (string.gsub(tostring(value), '^.*: ', ''))
end
local stdout, stdin = io.output(), io.input()
local out = io.tmpfile()
io.output(out)
out:close()
local input = io.tmpfile()
io.input(input)
input:close()
local results = {
  try(io.write),
  try(io.write, 'x'),
  try(io.flush),
  try(io.read),
  try(io.read, 0),
  try(io.lines),
  try(io.close),
}
io.output(stdout)
io.input(stdin)
local summary = table.concat(results, ';')
print(summary)
return summary
