-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/LoadModuleTUnitTests.cs:197
-- @test: LoadModuleTUnitTests.RequireCachesPreloadResultsAndNestedChains
local loadCount = 0
                package.preload['preload.inner'] = function(name)
                    loadCount = loadCount + 1
                    return 'inner:' .. tostring(name)
                end
                package.preload['preload.outer'] = function(name)
                    return { name = name, inner = require('preload.inner') }
                end
                local first = require('preload.outer')
                local second = require('preload.outer')
                local innerSecond = require('preload.inner')
                assert(first == second)
                assert(first.inner == 'inner:preload.inner')
                assert(innerSecond == first.inner)
                assert(loadCount == 1)
                package.preload['preload.nil'] = function() return nil end
                assert(require('preload.nil') == true)
                assert(package.loaded['preload.nil'] == true)
                package.preload['preload.cached'] = function() error('should not run') end
                package.loaded['preload.cached'] = 'cached'
                assert(require('preload.cached') == 'cached')
                local summary = tostring(loadCount) .. '|' .. first.inner .. '|' .. tostring(require('preload.nil'))
                print(summary)
                return summary
