-- @lua-versions: 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Spec/StringPackModuleTUnitTests.cs:744
-- @test: StringPackModuleTUnitTests.PackErrorsNameTheFailingArgumentAndRejectOversizedNumerals
-- Compatibility notes: Test targets Lua 5.3+; Lua 5.3+: string.pack (5.3+); Lua 5.3+: string.packsize (5.3+)
local function describe(fn, needle)
                    local ok, value = pcall(fn)
                    if ok then return 'ok' end
                    return tostring(string.find(tostring(value), needle, 1, true) ~= nil)
                end

                -- Not printed: Lua 5.5 widened the numeral limit beyond NovaSharp's
                -- int-sized format buffers, so the value is asserted per version in C#.
                local cOverflowOk = pcall(string.packsize, 'c4294967296')
                print('z0', describe(function() return string.packsize('z0') end, 'variable-length'))
                print('bb', describe(function() return string.pack('bb', 0, 128) end, '#3'))
                print('bB', describe(function() return string.pack('bB', 0, -1) end, '#3'))
                print('bc1', describe(function() return string.pack('bc1', 0, 'xx') end, '#3'))
                print('bz', describe(function() return string.pack('bz', 0, 'a\0b') end, '#3'))
                print('s1', describe(function() return string.pack('s1', string.rep('a', 256)) end, '#2'))

                local zzOk, zzMessage = pcall(string.unpack, 'zz', 'abc')
                local s4Ok, s4Message = pcall(string.unpack, 's4', string.char(255, 255, 255, 127) .. 'abc')
                local zzNeedle = _VERSION == 'Lua 5.3' and 'data string too short' or 'unfinished string'
                print(
                    'cursors',
                    tostring(zzOk),
                    tostring(string.find(tostring(zzMessage), zzNeedle, 1, true) ~= nil),
                    tostring(s4Ok),
                    tostring(string.find(tostring(s4Message), 'data string too short', 1, true) ~= nil)
                )
                return zzOk, s4Ok, cOverflowOk
