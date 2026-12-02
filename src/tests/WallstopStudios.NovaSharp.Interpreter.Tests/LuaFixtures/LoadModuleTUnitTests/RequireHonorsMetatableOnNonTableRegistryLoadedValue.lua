-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/LoadModuleTUnitTests.cs:381
-- @test: LoadModuleTUnitTests.RequireHonorsMetatableOnNonTableRegistryLoadedValue
debug.setmetatable(false, {
                    __index = function(_, key)
                        if key == 'boolean.module' then
                            return 'cached'
                        end
                    end,
                })
                debug.getregistry()._LOADED = false
                local result = require('boolean.module')
                assert(result == 'cached', 'require should index a non-table loaded value')
                return result
