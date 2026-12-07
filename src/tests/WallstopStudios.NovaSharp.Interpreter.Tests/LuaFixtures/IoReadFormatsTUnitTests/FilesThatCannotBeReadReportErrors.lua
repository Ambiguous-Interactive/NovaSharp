-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoReadFormatsTUnitTests.cs:369
-- @test: IoReadFormatsTUnitTests.FilesThatCannotBeReadReportErrors
-- Compatibility notes: Test targets Lua 5.1; Lua 5.3+: bitwise OR
local function message(err)
  return string.match(tostring(err), '%(([^()]*)%)$') or (string.gsub(tostring(err), '^.*: ', ''))
end
local function try(...)
  local ok, a, b, c = pcall(...)
  if not ok then
    return 'error:' .. message(a)
  end
  return tostring(a) .. '|' .. tostring(b) .. '|' .. tostring(c)
end
local name = os.tmpname()
local w = assert(io.open(name, 'w'))
local out = {
  try(w.read, w, '*a'),
  try(w.read, w, 5),
  try(w.read, w, 0),
  try(w.read, w, '*l'),
  try(w.read, w),
  try(w:lines()),
}
w:close()
os.remove(name)
out[#out + 1] = try(io.lines, name)
local summary = (string.gsub(table.concat(out, ';'), name, 'NAME', 1, true))
print(summary)
return summary
