-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Interop/Descriptors/FileUserDataDescriptorTUnitTests.cs:30
-- @test: FileUserDataDescriptorTUnitTests.FileMethodsAreSharedAndTakeTheFileFromArgumentOne
local tmp = io.tmpfile()
local same = tmp.write == tmp.write
local shared = tmp.write == io.stdout.write and tmp.seek == io.stdin.seek
io.stdout.write(tmp, 'ab', 1)
tmp.seek(tmp, 'set')
local text = tmp.read(tmp, '*a')
tmp:close()
print(same, shared, text)
return same, shared, text
