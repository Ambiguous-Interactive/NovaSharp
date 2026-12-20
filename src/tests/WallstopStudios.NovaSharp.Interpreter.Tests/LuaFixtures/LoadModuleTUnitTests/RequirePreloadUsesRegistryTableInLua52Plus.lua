-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/LoadModuleTUnitTests.cs:262
-- @test: LoadModuleTUnitTests.RequirePreloadUsesRegistryTableInLua52Plus
package.preload['preload.first'] = function() return 'first' end
                package.preload['preload.second'] = function() return 'second' end
                local registry = debug.getregistry()
                if registry._PRELOAD ~= nil then
                    registry._PRELOAD['preload.third'] = function() return 'third' end
                end
                local results = { require('preload.first'), (require('preload.second')) }
                if registry._PRELOAD ~= nil then
                    results[#results + 1] = require('preload.third')
                end
                local summary = table.concat(results, '|')
                print(summary)
                return summary
