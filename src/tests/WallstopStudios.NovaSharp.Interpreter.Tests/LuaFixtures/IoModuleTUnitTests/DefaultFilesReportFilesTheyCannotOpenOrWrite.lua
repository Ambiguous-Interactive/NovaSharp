-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/IoModuleTUnitTests.cs:238
-- @test: IoModuleTUnitTests.DefaultFilesReportFilesTheyCannotOpenOrWrite
-- Compatibility notes: Test targets Lua 5.1; Uses injected variable: file
local path = '/nonexistent-directory-for-novasharp/missing.txt'
-- io.output creates or truncates its file, so fail rather than touch a real one.
assert(not io.open(path), 'the reserved test path exists: ' .. path)
local function detail(...)
  local ok, err = pcall(...)
  if ok then
    return 'ok'
  end
  err = string.gsub(tostring(err), '^.*:%(?[%d,%-]+%)?: ', '')
  err = string.gsub(err, "to '[^']*'", "to 'F'")
  return (string.gsub(err, (string.gsub(path, '%p', '%%%0')), 'PATH'))
end
local function pack(...)
  return { n = select('#', ...), ... }
end
local out = { detail(io.input, path), detail(io.output, path) }
-- os.tmpname creates the file only on POSIX builds.
local name = os.tmpname()
assert(io.open(name, 'w')):close()
local r = assert(io.open(name, 'r'))
local method = pack(r:write('a'))
local empty = select('#', r:write())
io.output(r)
local module = pack(io.write('', 'a'))
io.output(io.stdout)
r:close()
os.remove(name)
out[#out + 1] = tostring(empty)
out[#out + 1] = method.n .. ':' .. tostring(method[2]) .. ':' .. tostring(method[3]) .. ':' .. tostring(method[4])
out[#out + 1] = module.n .. ':' .. tostring(module[2]) .. ':' .. tostring(module[3]) .. ':' .. tostring(module[4])
local summary = table.concat(out, ';')
print(summary)
return summary
