-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/LoadModuleTUnitTests.cs:134
-- @test: LoadModuleTUnitTests.PackagePreloadIsInitializedByVersion
local packagePreload = package.preload
                assert(type(packagePreload) == 'table', 'package.preload should be a table')
                local registryPreload = debug.getregistry()._PRELOAD
                local summary = tostring(type(registryPreload)) .. '|' .. tostring(registryPreload == packagePreload)
                print(summary)
                return summary
