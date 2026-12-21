-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/LoadModuleTUnitTests.cs:157
-- @test: LoadModuleTUnitTests.RequireUsesPackagePreloadBeforeScriptLoader
local calls = {}
                package.preload['preload.priority'] = function(...)
                    local name, data = ...
                    local index = #calls
                    calls[index + 1] = tostring(name)
                    calls[index + 2] = tostring(select('#', ...))
                    calls[index + 3] = tostring(data)
                    return { name = name, data = data }
                end
                local module = require('preload.priority')
                assert(module.name == 'preload.priority')
                assert(module.data == nil or module.data == ':preload:')
                local summary = table.concat(calls, '|') .. '|' .. tostring(module.name) .. '|' .. tostring(package.loaded['preload.priority'] == module)
                print(summary)
                return summary
