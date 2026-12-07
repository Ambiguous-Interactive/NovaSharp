-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Interop/Descriptors/FileUserDataDescriptorTUnitTests.cs:199
-- @test: FileUserDataDescriptorTUnitTests.FileMethodLookupsAndWritesDoNotAllocate
handle = io.tmpfile()
probe = function(n)
  local f, w = handle, nil
  for i = 1, n do
    w = f.write
    f:write('')
  end
  return w
end
