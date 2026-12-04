-- @lua-versions: 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Spec/StringPackModuleTUnitTests.cs:745
-- @test: StringPackModuleTUnitTests.PackErrorsNameTheFailingArgumentAndRejectOversizedNumerals
-- Compatibility notes: Test targets Lua 5.3+; Lua 5.3+: string.pack (5.3+); Lua 5.3+: string.packsize (5.3+)
local function describe(fn, needle)
                    local ok, value = pcall(fn)
                    if ok then return 'ok' end
                    return tostring(string.find(tostring(value), needle, 1, true) ~= nil)
                end

                local cHugeOk, cHugeValue = pcall(string.packsize, 'c4294967296')
                print('c-huge', tostring(cHugeOk), tostring(cHugeOk and cHugeValue or 'rejected'))
                local z0 = describe(function() return string.packsize('z0') end, 'variable-length')
                local bb = describe(function() return string.pack('bb', 0, 128) end, '#3')
                local bB = describe(function() return string.pack('bB', 0, -1) end, '#3')
                local bc1 = describe(function() return string.pack('bc1', 0, 'xx') end, '#3')
                local bz = describe(function() return string.pack('bz', 0, 'a\0b') end, '#3')
                local s1 = describe(function() return string.pack('s1', string.rep('a', 256)) end, '#2')
                print('diagnostics', z0, bb, bB, bc1, bz, s1)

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
                return zzOk, s4Ok, cHugeOk, cHugeValue,
                    z0 ~= 'false', bb ~= 'false', bB ~= 'false',
                    bc1 ~= 'false', bz ~= 'false', s1 ~= 'false'
