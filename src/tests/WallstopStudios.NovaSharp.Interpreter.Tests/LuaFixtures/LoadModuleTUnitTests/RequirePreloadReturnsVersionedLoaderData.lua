-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/LoadModuleTUnitTests.cs:236
-- @test: LoadModuleTUnitTests.RequirePreloadReturnsVersionedLoaderData
package.preload['preload.tuple'] = function(name)
                    return 'module:' .. tostring(name)
                end
                local moduleName, loaderData = require('preload.tuple')
                local summary = tostring(moduleName) .. '|' .. tostring(loaderData)
                print(summary)
                return summary
