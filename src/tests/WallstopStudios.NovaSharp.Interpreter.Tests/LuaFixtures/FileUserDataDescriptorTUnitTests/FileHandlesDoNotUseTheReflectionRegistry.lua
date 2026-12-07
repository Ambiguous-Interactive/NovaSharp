-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Interop/Descriptors/FileUserDataDescriptorTUnitTests.cs:249
-- @test: FileUserDataDescriptorTUnitTests.FileHandlesDoNotUseTheReflectionRegistry
local f = io.tmpfile() f:write('x') return f
