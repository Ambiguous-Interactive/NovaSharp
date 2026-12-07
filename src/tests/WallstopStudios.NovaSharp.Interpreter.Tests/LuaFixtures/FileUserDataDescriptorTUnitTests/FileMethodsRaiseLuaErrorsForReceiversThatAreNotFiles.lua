-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Interop/Descriptors/FileUserDataDescriptorTUnitTests.cs:55
-- @test: FileUserDataDescriptorTUnitTests.FileMethodsRaiseLuaErrorsForReceiversThatAreNotFiles
local f = io.stdout
local function message(fn, ...)
  local ok, err = pcall(fn, ...)
  return ok and 'no error' or tostring(err)
end
return message(f.write, 'x'), message(f.flush, {}), message(f.lines),
       message(f.seek, 1), message(f.close, f.close), message(f.setvbuf, nil, 'no')
