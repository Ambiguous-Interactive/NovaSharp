-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/LoadModuleTUnitTests.cs:328
-- @test: LoadModuleTUnitTests.RequireCoercesModuleNameBeforeCacheLookup
package.loaded['5'] = 'cached'
                local result = require(5)
                assert(result == 'cached', 'require should coerce the name before lookup')
                return result
