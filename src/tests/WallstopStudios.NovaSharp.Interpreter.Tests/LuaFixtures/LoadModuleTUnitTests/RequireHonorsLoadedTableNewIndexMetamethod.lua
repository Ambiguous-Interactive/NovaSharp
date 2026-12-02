-- @lua-versions: 5.2+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/LoadModuleTUnitTests.cs:134
-- @test: LoadModuleTUnitTests.RequireHonorsLoadedTableNewIndexMetamethod
-- Lua 5.1 installs a load sentinel before calling the loader, so its first
-- __newindex write observes a different value than later profiles.
local loaded = debug.getregistry()._LOADED
                setmetatable(loaded, {
                    __newindex = function(target, key, value)
                        rawset(target, key, 'stored_' .. tostring(value))
                    end,
                })
                local result = require('indexed.module')
                assert(result == 'stored_value', 'require should follow the loaded __newindex')
                return result
