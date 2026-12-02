-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/LoadModuleTUnitTests.cs:106
-- @test: LoadModuleTUnitTests.RequireHonorsLoadedTableIndexMetamethod
local loaded = debug.getregistry()._LOADED
                setmetatable(loaded, {
                    __index = function(_, key)
                        if key == 'indexed.module' then
                            return 'from_index'
                        end
                    end,
                })
                local result = require('indexed.module')
                assert(result == 'from_index', 'require should follow the loaded __index')
                return result
