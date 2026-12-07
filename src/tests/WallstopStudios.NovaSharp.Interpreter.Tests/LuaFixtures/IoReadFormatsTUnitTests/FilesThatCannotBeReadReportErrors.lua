-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoReadFormatsTUnitTests.cs:395
-- @test: IoReadFormatsTUnitTests.FilesThatCannotBeReadReportErrors
-- Compatibility notes: Lua 5.3+: bitwise OR
local function message(err)
  return string.match(tostring(err), '%(([^()]*)%)$') or (string.gsub(tostring(err), '^.*: ', ''))
end
-- The message and number of a failed read come from the C library (MSVC's leaves errno
-- unset), so the comparison checks the result's shape and exact keeps NovaSharp's values.
local shapes, details = {}, {}
local function try(...)
  local ok, a, b, c = pcall(...)
  if not ok then
    shapes[#shapes + 1] = 'error'
    details[#details + 1] = 'error:' .. message(a)
  else
    shapes[#shapes + 1] = type(a) .. '|' .. type(b) .. '|' .. type(c)
    details[#details + 1] = tostring(a) .. '|' .. tostring(b) .. '|' .. tostring(c)
  end
end
local name = os.tmpname()
local w = assert(io.open(name, 'w'))
try(w.read, w, '*a')
try(w.read, w, 5)
try(w.read, w, 0)
try(w.read, w, '*l')
try(w.read, w)
try(w:lines())
w:close()
os.remove(name)
local _, missing = pcall(io.lines, name)
shapes[#shapes + 1] = (string.gsub(message(missing), (string.gsub(name, '%p', '%%%0')), 'NAME'))
exact = table.concat(details, ';')
local summary = table.concat(shapes, ';')
print(summary)
return summary
