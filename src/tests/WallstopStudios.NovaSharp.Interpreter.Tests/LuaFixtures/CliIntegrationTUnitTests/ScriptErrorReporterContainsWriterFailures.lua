-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: true
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Cli/CliIntegrationTUnitTests.cs:424
-- @test: CliIntegrationTUnitTests.ScriptErrorReporterContainsWriterFailures
error('boom')
