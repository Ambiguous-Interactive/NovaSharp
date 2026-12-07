-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Interop/Descriptors/FileUserDataDescriptorTUnitTests.cs:171
-- @test: FileUserDataDescriptorTUnitTests.WriteReturnsTheFileItCalledOn
local f = io.tmpfile()
local method = f:write('a')
local call = f.write(f, 'b')
local module = io.write('')
f:close()
return method, call, rawequal(method, f), rawequal(call, f), rawequal(module, io.output())
