-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Interop/Descriptors/FileUserDataDescriptorTUnitTests.cs:129
-- @test: FileUserDataDescriptorTUnitTests.FileMethodErrorsCountTheReceiverOnlyWhenCalledAsAFunction
-- Compatibility notes: Test targets Lua 5.3+
local f = io.tmpfile()
local function message(fn)
  local ok, err = pcall(fn)
  return ok and 'no error' or tostring(err)
end
local results = {
  message(function() return f:write({}) end),
  message(function() return f.write(f, 'a', {}) end),
  message(function() return f:seek('bad') end),
  message(function() return f.seek(f, 'bad') end),
  message(function() return f:seek('set', {}) end),
  message(function() return f:setvbuf('bad') end),
  message(function() return f.setvbuf(f, 'bad') end),
  message(function() f:write('x'); f:seek('set'); return f:read('x') end),
}
f:close()
for i = 1, #results do
  print(string.match(results[i], 'bad argument #%d+'), string.match(results[i], '%(([^()]*)%)$'))
end
return results[1], results[2], results[3], results[4], results[5], results[6], results[7],
       results[8]
