-- @lua-versions: novasharp-only
-- @novasharp-only: true
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Sandbox/SandboxAccessRestrictionTUnitTests.cs:103
-- @test: SandboxAccessRestrictionTUnitTests.RestrictedModuleRequirePreloadThrowsSandboxViolationException
-- Compatibility notes: Test class 'SandboxAccessRestrictionTUnitTests' uses NovaSharp-specific Sandbox functionality
package.preload['preload.restricted'] = function() return 1 end; return require('preload.restricted')
