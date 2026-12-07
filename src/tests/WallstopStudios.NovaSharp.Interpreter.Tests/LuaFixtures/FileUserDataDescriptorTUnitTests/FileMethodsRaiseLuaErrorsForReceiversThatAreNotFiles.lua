-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Interop/Descriptors/FileUserDataDescriptorTUnitTests.cs:56
-- @test: FileUserDataDescriptorTUnitTests.FileMethodsRaiseLuaErrorsForReceiversThatAreNotFiles
local f = io.stdout
local function message(fn, ...)
  local ok, err = pcall(fn, ...)
  return ok and 'no error' or tostring(err)
end
local results = { message(f.write, 'x'), message(f.flush, {}), message(f.lines),
       message(f.seek, 1), message(f.close, f.close), message(f.setvbuf, nil, 'no') }
for i = 1, #results do
  print(string.match(results[i], 'bad argument #%d+'), string.match(results[i], '%(([^()]*)%)$'))
end
return results[1], results[2], results[3], results[4], results[5], results[6]
