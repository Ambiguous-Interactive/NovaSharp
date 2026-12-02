-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/LoadModuleTUnitTests.cs:303
-- @test: LoadModuleTUnitTests.RequireReadsRegistryLoadedThroughIndexHook
local registry = debug.getregistry()
                local loaded = registry._LOADED
                loaded['registry.hook.module'] = 'cached'
                registry._LOADED = nil
                setmetatable(registry, {
                    __index = function(_, key)
                        if key == '_LOADED' then
                            return loaded
                        end
                    end,
                })
                local result = require('registry.hook.module')
                assert(result == 'cached', 'require should honor the registry __index')
                return result
