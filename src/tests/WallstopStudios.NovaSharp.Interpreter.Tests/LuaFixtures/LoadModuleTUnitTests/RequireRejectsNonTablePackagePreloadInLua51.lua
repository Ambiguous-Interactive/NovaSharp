-- @lua-versions: 5.1
-- @novasharp-only: false
-- @expects-error: true
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/LoadModuleTUnitTests.cs:332
-- @test: LoadModuleTUnitTests.RequireRejectsNonTablePackagePreloadInLua51
package.preload = 'not-a-table'
                    return require('preload.invalid')
