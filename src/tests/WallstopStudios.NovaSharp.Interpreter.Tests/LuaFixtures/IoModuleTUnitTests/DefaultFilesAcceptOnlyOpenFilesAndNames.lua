-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoModuleTUnitTests.cs:297
-- @test: IoModuleTUnitTests.DefaultFilesAcceptOnlyOpenFilesAndNames
-- Compatibility notes: Test targets Lua 5.2+
local function try(f, ...)
  local ok, err = pcall(f, ...)
  return ok and 'ok' or (string.gsub(tostring(err), "to '[^']*'", "to 'F'"))
end
local name = os.tmpname()
local closed = assert(io.open(name, 'w'))
closed:close()
os.remove(name)
local input, output = io.input(), io.output()
local out = {
  try(io.input, closed),
  try(io.output, closed),
  try(io.close, closed),
  try(io.input, {}),
  try(io.output, true),
  try(io.close, 1),
  try(io.close, nil),
  try(io.input, 1234567),
  try(io.input, 1.5),
  try(io.flush, {}),
  tostring(io.input() == input and io.output() == output),
}
local summary = table.concat(out, ';')
print(summary)
return summary
