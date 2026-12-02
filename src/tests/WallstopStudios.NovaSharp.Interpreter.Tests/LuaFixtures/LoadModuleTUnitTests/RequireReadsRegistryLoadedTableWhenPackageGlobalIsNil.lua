-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/LoadModuleTUnitTests.cs:349
-- @test: LoadModuleTUnitTests.RequireReadsRegistryLoadedTableWhenPackageGlobalIsNil
local loaded = debug.getregistry()._LOADED
                loaded['nil.package'] = 'cached'
                package = nil
                local result = require('nil.package')
                assert(result == 'cached', 'require should use the registry loaded table')
                return result
