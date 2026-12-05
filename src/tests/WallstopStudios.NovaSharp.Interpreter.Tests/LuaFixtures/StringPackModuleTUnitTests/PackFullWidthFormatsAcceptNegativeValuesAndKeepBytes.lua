-- @lua-versions: 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Spec/StringPackModuleTUnitTests.cs:566
-- @test: StringPackModuleTUnitTests.PackFullWidthFormatsAcceptNegativeValuesAndKeepBytes
-- Compatibility notes: Test targets Lua 5.3+; Lua 5.3+: bitwise OR; Lua 5.3+: string.pack (5.3+)
local function hex(value)
                    local parts = {}
                    for i = 1, #value do
                        parts[#parts + 1] = string.format('%02x', value:byte(i))
                    end
                    return table.concat(parts, ' ')
                end

                local function rejected(fn)
                    return not pcall(fn)
                end

                local results = {
                    hex(string.pack('<J', -1)),
                    hex(string.pack('<T', -1)),
                    hex(string.pack('<I8', -1)),
                    hex(string.pack('<i8', -1)),
                    hex(string.pack('<i16', -1)),
                    hex(string.pack('<I16', -1)),
                    tostring(rejected(function() return string.pack('B', -1) end)),
                    tostring(rejected(function() return string.pack('H', -1) end)),
                    tostring(rejected(function() return string.pack('I4', -1) end)),
                    tostring(rejected(function() return string.pack('b', 128) end)),
                    tostring(rejected(function() return string.pack('i4', 2147483648) end)),
                }

                print('pack', table.concat(results, '|'))
                return hex(string.pack('<J', -1)),
                    hex(string.pack('<T', -1)),
                    hex(string.pack('<I8', -1)),
                    hex(string.pack('<i8', -1)),
                    hex(string.pack('<i16', -1)),
                    hex(string.pack('<I16', -1)),
                    rejected(function() return string.pack('B', -1) end),
                    rejected(function() return string.pack('H', -1) end),
                    rejected(function() return string.pack('I4', -1) end),
                    rejected(function() return string.pack('b', 128) end),
                    rejected(function() return string.pack('i4', 2147483648) end)
