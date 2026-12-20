-- @lua-versions: 5.1+
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Modules/LoadModuleTUnitTests.cs:296
-- @test: LoadModuleTUnitTests.RequirePackageReplacementMatchesReferenceSemantics
local originalPreload = package.preload
                originalPreload['preload.original'] = function() return 'original' end
                package.preload = { ['preload.replacement'] = function() return 'replacement' end }
                local replacementOk = pcall(require, 'preload.replacement')
                local originalOk, originalValue = pcall(require, 'preload.original')
                package.preload = originalPreload
                local originalPackage = package
                package = { preload = { ['preload.global'] = function() return 'replaced-global' end } }
                originalPreload['preload.global'] = function() return 'bound-global' end
                local globalOk, globalValue = pcall(require, 'preload.global')
                package = originalPackage
                local summary = tostring(replacementOk) .. '|' .. tostring(originalOk) .. '|' .. tostring(originalOk and originalValue or 'failed') .. '|' .. tostring(globalOk) .. '|' .. tostring(globalOk and globalValue or 'failed')
                print(summary)
                return summary
