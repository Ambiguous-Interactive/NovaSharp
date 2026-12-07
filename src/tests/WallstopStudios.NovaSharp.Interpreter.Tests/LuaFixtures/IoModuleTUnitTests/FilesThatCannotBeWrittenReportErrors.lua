-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoModuleTUnitTests.cs:179
-- @test: IoModuleTUnitTests.FilesThatCannotBeWrittenReportErrors
-- Compatibility notes: Test targets Lua 5.1; Lua 5.3+: bitwise OR; Uses injected variable: file
-- os.tmpname creates the file only on POSIX builds.
local name = os.tmpname()
assert(io.open(name, 'w')):close()
local r = assert(io.open(name, 'r'))
local function try(file, ...)
  local t = { pcall(file.write, file, ...) }
  if not t[1] then
    return 'error:' .. string.match(tostring(t[2]), 'bad argument #%d+')
  end
  return (rawequal(t[2], file) and 'file' or tostring(t[2])) .. '|' .. tostring(t[3]) .. '|' .. tostring(t[4])
end
local out = {
  try(r, 'a', {}),
  try(r, {}, 'a'),
  try(r, '', {}),
  try(r, 1, {}),
  try(r, ''),
  try(r),
  try(io.stdin, 'x'),
  r:read('*a'),
}
r:close()
os.remove(name)
local _, missing = io.open('/nonexistent-directory-for-novasharp/x.txt')
out[#out + 1] = missing
local summary = table.concat(out, ';')
print(summary)
return summary
