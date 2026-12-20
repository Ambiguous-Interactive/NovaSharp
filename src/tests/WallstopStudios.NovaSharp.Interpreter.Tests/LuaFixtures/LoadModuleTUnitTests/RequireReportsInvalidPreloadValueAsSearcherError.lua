-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: true
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/LoadModuleTUnitTests.cs:354
-- @test: LoadModuleTUnitTests.RequireReportsInvalidPreloadValueAsSearcherError
package.preload['preload.invalid'] = 'notafunction'
                    return require('preload.invalid')
