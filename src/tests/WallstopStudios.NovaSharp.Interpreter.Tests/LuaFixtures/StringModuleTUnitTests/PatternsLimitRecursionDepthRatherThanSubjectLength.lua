-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/StringModuleTUnitTests.cs:735
-- @test: StringModuleTUnitTests.PatternsLimitRecursionDepthRatherThanSubjectLength
local function try(f, ...)
  local ok, a, b = pcall(f, ...)
  if not ok then
    return 'error:' .. string.match(tostring(a), '[^:]*$')
  end
  return tostring(type(a) == 'string' and #a or a) .. '/' .. tostring(type(b) == 'string' and #b or b)
end
local s = string.rep('a', 1000)
local count = 0
for part in string.gmatch(string.rep(s .. ';', 3), '(.-);') do
  count = count + #part
end
local out = {
  try(string.match, '  ' .. s .. '  ', '^%s*(.-)%s*$'),
  try(string.match, s .. ',x', '(.-),'),
  try(string.find, s .. 'b', 'a-b'),
  try(string.gsub, s .. ' ', '%s+$', ''),
  try(string.match, s, '^(.*)b'),
  tostring(count),
  -- An item that matches nothing costs no depth.
  try(string.find, 'b', string.rep('a*', 1000) .. 'b'),
  try(string.find, 'b', string.rep('a-', 1000) .. 'b'),
  try(string.find, string.rep('x,', 100), '^' .. string.rep('[^,]*,%s*', 100) .. '$'),
}
-- Lua 5.2 and later limit the recursion depth to 200. Lua 5.1 has no limit; NovaSharp keeps it
-- there too, because a deeper .NET stack cannot be caught (#376), so 5.1 does not compare it.
exact = try(string.match, string.rep('a', 199), string.rep('a?', 199))
  .. ' '
  .. try(string.match, string.rep('a', 200), string.rep('a?', 200))
  .. ' '
  .. try(string.find, string.rep('a', 200) .. 'b', string.rep('a-', 200) .. 'b')
out[#out + 1] = _VERSION == 'Lua 5.1' and 'not-compared-see-#376' or exact
local summary = table.concat(out, ' ')
print(summary)
return summary
