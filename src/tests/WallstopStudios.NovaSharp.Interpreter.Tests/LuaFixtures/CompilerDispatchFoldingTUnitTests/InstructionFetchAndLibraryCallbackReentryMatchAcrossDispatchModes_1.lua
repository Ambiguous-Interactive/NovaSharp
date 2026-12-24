-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Units/Execution/CompilerDispatchFoldingTUnitTests.cs:1200
-- @test: CompilerDispatchFoldingTUnitTests.InstructionFetchAndLibraryCallbackReentryMatchAcrossDispatchModes
return setmetatable({}, { __call = function(_, left, right) return left * 10 + right end })
