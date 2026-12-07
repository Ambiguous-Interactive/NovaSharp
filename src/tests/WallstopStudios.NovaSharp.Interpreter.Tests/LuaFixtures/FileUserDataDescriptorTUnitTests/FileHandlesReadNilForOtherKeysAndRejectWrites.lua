-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Interop/Descriptors/FileUserDataDescriptorTUnitTests.cs:98
-- @test: FileUserDataDescriptorTUnitTests.FileHandlesReadNilForOtherKeysAndRejectWrites
-- Compatibility notes: Test targets Lua 5.3+
local f = io.stdout
local reads = f.Write == nil and f.Close == nil and f.ToString == nil and f.foo == nil
  and f[1] == nil and f[f] == nil
local okName, nameError = pcall(function() f.foo = 1 end)
local okNumber, numberError = pcall(function() f[1] = 1 end)
print(reads, okName, okNumber, f.write ~= nil)
return reads, okName, tostring(nameError), okNumber, tostring(numberError), f.write ~= nil
