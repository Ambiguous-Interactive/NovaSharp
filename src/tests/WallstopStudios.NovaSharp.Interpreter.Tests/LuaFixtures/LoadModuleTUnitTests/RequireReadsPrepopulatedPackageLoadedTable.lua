-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/LoadModuleTUnitTests.cs:105
-- @test: LoadModuleTUnitTests.RequireReadsPrepopulatedPackageLoadedTable
package.loaded['preloaded.module'] = 'preloaded'
                local result = require('preloaded.module')
                assert(result == 'preloaded', 'require should use package.loaded')
                return result
