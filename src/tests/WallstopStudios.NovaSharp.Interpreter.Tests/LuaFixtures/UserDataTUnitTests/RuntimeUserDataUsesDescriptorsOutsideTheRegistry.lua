-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Interop/UserDataTUnitTests.cs:38
-- @test: UserDataTUnitTests.RuntimeUserDataUsesDescriptorsOutsideTheRegistry
-- Compatibility notes: NovaSharp: dynamic access; NovaSharp: NovaSharp json module
return io.tmpfile(), dynamic.prepare('1 + 1'), json.null()
