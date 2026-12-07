-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Interop/Descriptors/FileUserDataDescriptorTUnitTests.cs:276
-- @test: FileUserDataDescriptorTUnitTests.ClosedFilesFailBeforeTheirArgumentsAreChecked
-- Compatibility notes: Test targets Lua 5.1
local function detail(...)
  local ok, err = pcall(...)
  if ok then
    return 'ok'
  end
  return string.match(tostring(err), '%(([^()]*)%)$') or (string.gsub(tostring(err), '^.*:%(?[%d,%-]+%)?: ', ''))
end
local f = io.tmpfile()
f:close()
local out = {
  detail(f.read, f, 'x'), detail(f.read, f, -1), detail(f.read, f, {}),
  detail(f.seek, f, 'bad'), detail(f.seek, f, 'set', 1.5), detail(f.setvbuf, f),
  detail(f.write, f, {}), detail(f.write, f), detail(f.lines, f, 'x'),
  detail(f.flush, f), detail(f.close, f),
}
local results = { pcall(io.stdout.close) }
local count = select('#', pcall(io.stdout.close))
out[#out + 1] = count .. ':' .. tostring(results[1]) .. ':' .. (string.match(tostring(results[2]), '%(([^()]*)%)$') or tostring(results[2])) .. ':' .. tostring(results[3])
out[#out + 1] = select('#', io.stdout:close()) .. ':' .. select(2, io.stdout:close())
local summary = table.concat(out, ';')
print(summary)
return summary
