-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/LoadModuleTUnitTests.cs:83
-- @test: LoadModuleTUnitTests.RequireReadsRegistryLoadedTableAfterPackageGlobalReplacement
local loaded = debug.getregistry()._LOADED
                loaded['registry.module'] = 'cached'
                package.loaded = {}
                local result = require('registry.module')
                assert(result == 'cached', 'require should read the registry loaded table')
                return result
