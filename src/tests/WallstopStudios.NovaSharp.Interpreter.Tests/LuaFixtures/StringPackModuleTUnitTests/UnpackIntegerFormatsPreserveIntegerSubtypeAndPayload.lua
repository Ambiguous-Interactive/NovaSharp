-- @lua-versions: 5.3, 5.4, 5.5
-- @novasharp-only: false
-- @expects-error: false
-- @source: src/tests/WallstopStudios.NovaSharp.Interpreter.Tests.TUnit/Spec/StringPackModuleTUnitTests.cs:516
-- @test: StringPackModuleTUnitTests.UnpackIntegerFormatsPreserveIntegerSubtypeAndPayload
-- Compatibility notes: Test targets Lua 5.3+; Lua 5.3+: math.type (5.3+); Lua 5.3+: math.maxinteger (5.3+); Lua 5.3+: math.mininteger (5.3+); Lua 5.3+: string.pack (5.3+); Lua 5.3+: string.unpack (5.3+)
local specs = {
                    'b', 'B', 'h', 'H', 'l', 'L', 'j', 'J', 'T',
                    'i1', 'i2', 'i4', 'i8', 'I1', 'I2', 'I4', 'I8'
                }
                local failures = 0
                for _, spec in ipairs(specs) do
                    local packed = string.pack(spec, 1)
                    local value = string.unpack(spec, packed)
                    if math.type(value) ~= 'integer' then failures = failures + 1 end
                end

                local maxInteger = string.unpack('j', string.pack('j', math.maxinteger))
                local minInteger = string.unpack('j', string.pack('j', math.mininteger))
                local unsignedInteger = string.unpack('J', string.pack('J', -1))
                local explicitWide = string.unpack('i8', string.pack('i8', math.mininteger))
                local bigEndian = string.unpack('>j', string.pack('>j', math.maxinteger))
                local littleEndianJ = string.unpack('<J', string.pack('<J', math.mininteger))
                print('subtype', failures, maxInteger, minInteger, unsignedInteger,
                    explicitWide, bigEndian, littleEndianJ)
                return failures, maxInteger, minInteger, unsignedInteger, explicitWide,
                    bigEndian, littleEndianJ
