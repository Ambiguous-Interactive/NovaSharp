namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Spec
{
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using global::TUnit.Assertions.Extensions;
    using global::TUnit.Core;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    /// <summary>
    /// Tests for Lua 5.3+ string.pack, string.unpack, and string.packsize functions.
    /// These functions provide binary serialization/deserialization capabilities.
    /// </summary>
    public sealed class StringPackModuleTUnitTests : LuaSpecTestBase
    {
        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task PackUnpackInteger(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local packed = string.pack('i4', 42)
                local unpacked = string.unpack('i4', packed)
                return unpacked
                "
            );

            await Assert.That(result.Number).IsEqualTo(42);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task PackUnpackNegativeInteger(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local packed = string.pack('i4', -12345)
                local unpacked = string.unpack('i4', packed)
                return unpacked
                "
            );

            await Assert.That(result.Number).IsEqualTo(-12345);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task PackUnpackSignedByte(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local packed = string.pack('b', -1)
                local unpacked = string.unpack('b', packed)
                return unpacked
                "
            );

            await Assert.That(result.Number).IsEqualTo(-1);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task PackUnpackUnsignedByte(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local packed = string.pack('B', 255)
                local unpacked = string.unpack('B', packed)
                return unpacked
                "
            );

            await Assert.That(result.Number).IsEqualTo(255);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task PackUnpackDouble(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local packed = string.pack('d', 3.14159265358979)
                local unpacked = string.unpack('d', packed)
                return unpacked
                "
            );

            await Assert.That(result.Number).IsEqualTo(3.14159265358979);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task PackUnpackFloat(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local packed = string.pack('f', 3.14)
                local unpacked = string.unpack('f', packed)
                return math.abs(unpacked - 3.14) < 0.001
                "
            );

            await Assert.That(result.Boolean).IsTrue();
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task PackUnpackZeroTerminatedString(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local packed = string.pack('z', 'hello')
                local unpacked = string.unpack('z', packed)
                return unpacked
                "
            );

            await Assert.That(result.String).IsEqualTo("hello");
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task PackUnpackLengthPrefixedString(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local packed = string.pack('s4', 'world')
                local unpacked = string.unpack('s4', packed)
                return unpacked
                "
            );

            await Assert.That(result.String).IsEqualTo("world");
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task PackUnpackFixedSizeString(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local packed = string.pack('c10', 'test')
                local unpacked = string.unpack('c10', packed)
                return #unpacked
                "
            );

            await Assert.That(result.Number).IsEqualTo(10);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task PackUnpackLittleEndian(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local packed = string.pack('<I2', 0x0102)
                local b1 = string.byte(packed, 1)
                local b2 = string.byte(packed, 2)
                return b1, b2
                "
            );

            await Assert.That(result.Tuple.Length).IsEqualTo(2);
            await Assert.That(result.Tuple[0].Number).IsEqualTo(0x02);
            await Assert.That(result.Tuple[1].Number).IsEqualTo(0x01);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task PackUnpackBigEndian(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local packed = string.pack('>I2', 0x0102)
                local b1 = string.byte(packed, 1)
                local b2 = string.byte(packed, 2)
                return b1, b2
                "
            );

            await Assert.That(result.Tuple.Length).IsEqualTo(2);
            await Assert.That(result.Tuple[0].Number).IsEqualTo(0x01);
            await Assert.That(result.Tuple[1].Number).IsEqualTo(0x02);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task PackUnpackMultipleValues(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local packed = string.pack('i4 i4 z', 100, 200, 'test')
                local a, b, c = string.unpack('i4 i4 z', packed)
                return a, b, c
                "
            );

            await Assert.That(result.Tuple.Length).IsEqualTo(3);
            await Assert.That(result.Tuple[0].Number).IsEqualTo(100);
            await Assert.That(result.Tuple[1].Number).IsEqualTo(200);
            await Assert.That(result.Tuple[2].String).IsEqualTo("test");
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task PackSizeReturnsCorrectSize(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString("return string.packsize('i4 d B')");

            await Assert.That(result.Number).IsEqualTo(4 + 8 + 1);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task PackSizeThrowsOnVariableLength(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.DoString("return string.packsize('z')")
            );

            await Assert.That(exception.Message).Contains("variable-length");
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task UnpackReturnsNextPosition(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local packed = string.pack('i4 i4', 10, 20)
                local a, b, nextpos = string.unpack('i4 i4', packed)
                return nextpos
                "
            );

            await Assert.That(result.Number).IsEqualTo(9);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task UnpackWithPosition(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local data = string.char(10, 20, 30)
                local last = string.unpack('B', data, -1)
                local first = string.unpack('B', data, -3)
                local numericString = string.unpack('B', data, ""2"")
                local hexString = string.unpack('B', data, ""0x2"")
                local signedHexString = string.unpack('B', data, ""-0x1"")
                local hexFloatString = string.unpack('B', data, ""0x1p0"")
                local fullMaskString = string.unpack('B', data, ""0xffffffffffffffff"")
                local negativeFullMaskString = string.unpack(
                    'B',
                    data,
                    ""-0xffffffffffffffff""
                )
                local integralFloat = string.unpack('B', data, 1.0)
                local zeroOk, zeroResult = pcall(string.unpack, 'B', data, 0)
                local beforeOk, beforeResult = pcall(string.unpack, 'B', data, -4)
                local fractionOk, fractionError = pcall(string.unpack, 'B', data, 1.5)
                local infinityOk, infinityError = pcall(string.unpack, 'B', data, math.huge)
                local nanOk, nanError = pcall(string.unpack, 'B', data, 0 / 0)
                local thousandsOk, thousandsError = pcall(
                    string.unpack,
                    'B',
                    data,
                    ""1,000""
                )
                local endOk, endError = pcall(string.unpack, 'B', data, 4)
                local beyondOk, beyondError = pcall(string.unpack, 'B', data, 5)
                local preciseOk, preciseError = pcall(
                    string.unpack,
                    'B',
                    data,
                    ""9007199254740993""
                )
                local maxIntegerOk, maxIntegerError = pcall(
                    string.unpack,
                    'B',
                    data,
                    ""9223372036854775807""
                )
                print(
                    'relative',
                    last,
                    first,
                    numericString,
                    hexString,
                    signedHexString,
                    hexFloatString,
                    fullMaskString,
                    negativeFullMaskString,
                    integralFloat
                )
                print(
                    'zero-before',
                    zeroOk,
                    zeroOk and zeroResult or string.find(zeroResult, 'initial position') ~= nil,
                    beforeOk,
                    beforeOk and beforeResult or string.find(beforeResult, 'initial position') ~= nil
                )
                print(
                    'integer-errors',
                    fractionOk,
                    string.find(fractionError, 'integer representation') ~= nil,
                    infinityOk,
                    string.find(infinityError, 'integer representation') ~= nil,
                    nanOk,
                    string.find(nanError, 'integer representation') ~= nil,
                    thousandsOk,
                    string.find(thousandsError, 'number expected') ~= nil
                )
                print(
                    'bounds',
                    endOk,
                    string.find(endError, 'data string too short') ~= nil,
                    beyondOk,
                    string.find(beyondError, 'initial position') ~= nil
                )
                print(
                    'precise-bounds',
                    preciseOk,
                    string.find(preciseError, 'initial position') ~= nil,
                    maxIntegerOk,
                    string.find(maxIntegerError, 'initial position') ~= nil
                )
                return last, first, numericString, hexString,
                    signedHexString, hexFloatString,
                    fullMaskString, negativeFullMaskString, integralFloat,
                    zeroOk, zeroResult,
                    beforeOk, beforeResult,
                    fractionOk, fractionError,
                    infinityOk, infinityError,
                    nanOk, nanError,
                    thousandsOk, thousandsError,
                    endOk, endError,
                    beyondOk, beyondError,
                    preciseOk, preciseError,
                    maxIntegerOk, maxIntegerError
                "
            );

            LuaValue[] tuple = result.Tuple ?? System.Array.Empty<LuaValue>();
            await Assert.That(tuple[0].Number).IsEqualTo(30);
            await Assert.That(tuple[1].Number).IsEqualTo(10);
            await Assert.That(tuple[2].Number).IsEqualTo(20);
            await Assert.That(tuple[3].Number).IsEqualTo(20);
            await Assert.That(tuple[4].Number).IsEqualTo(30);
            await Assert.That(tuple[5].Number).IsEqualTo(10);
            await Assert.That(tuple[6].Number).IsEqualTo(30);
            await Assert.That(tuple[7].Number).IsEqualTo(10);
            await Assert.That(tuple[8].Number).IsEqualTo(10);

            bool clampsToFirst = version >= LuaCompatibilityVersion.Lua54;
            await Assert.That(tuple[9].CastToBool()).IsEqualTo(clampsToFirst);
            await Assert.That(tuple[11].CastToBool()).IsEqualTo(clampsToFirst);
            if (clampsToFirst)
            {
                await Assert.That(tuple[10].Number).IsEqualTo(10);
                await Assert.That(tuple[12].Number).IsEqualTo(10);
            }
            else
            {
                await Assert.That(tuple[10].String).Contains("initial position out of string");
                await Assert.That(tuple[12].String).Contains("initial position out of string");
            }

            for (int index = 13; index <= 17; index += 2)
            {
                await Assert.That(tuple[index].CastToBool()).IsFalse();
                await Assert.That(tuple[index + 1].String).Contains("integer representation");
            }

            await Assert.That(tuple[19].CastToBool()).IsFalse();
            await Assert.That(tuple[20].String).Contains("number expected");
            await Assert.That(tuple[21].CastToBool()).IsFalse();
            await Assert.That(tuple[22].String).Contains("data string too short");
            await Assert.That(tuple[23].CastToBool()).IsFalse();
            await Assert.That(tuple[24].String).Contains("initial position out of string");
            await Assert.That(tuple[25].CastToBool()).IsFalse();
            await Assert.That(tuple[26].String).Contains("initial position out of string");
            await Assert.That(tuple[27].CastToBool()).IsFalse();
            await Assert.That(tuple[28].String).Contains("initial position out of string");
        }

        [Test]
        [LuaVersionsUntil(LuaCompatibilityVersion.Lua52)]
        public async Task PackUnavailableInLua51And52(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.DoString("string.pack('i4', 42)")
            );

            await Assert.That(exception.Message).Contains("requires Lua 5.3");
        }

        [Test]
        [LuaVersionsUntil(LuaCompatibilityVersion.Lua52)]
        public async Task UnpackUnavailableInLua51And52(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.DoString("string.unpack('i4', 'test')")
            );

            await Assert.That(exception.Message).Contains("requires Lua 5.3");
        }

        [Test]
        [LuaVersionsUntil(LuaCompatibilityVersion.Lua52)]
        public async Task PackSizeUnavailableInLua51And52(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.DoString("string.packsize('i4')")
            );

            await Assert.That(exception.Message).Contains("requires Lua 5.3");
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task PackLuaInteger(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local packed = string.pack('j', 9223372036854775807)
                local unpacked = string.unpack('j', packed)
                return unpacked
                "
            );

            await Assert.That(result.Number).IsEqualTo(9223372036854775807);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task PackPaddingByte(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local packed = string.pack('BxB', 1, 2)
                return #packed
                "
            );

            await Assert.That(result.Number).IsEqualTo(3);
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task InvalidFormatOptionThrows(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.DoString("string.pack('Q', 42)")
            );

            await Assert.That(exception.Message).Contains("invalid format option");
        }

        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task ZeroTerminatedStringWithNullThrows(LuaCompatibilityVersion version)
        {
            Script script = CreateScript(version);

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.DoString("string.pack('z', 'hello\\0world')")
            );

            await Assert.That(exception.Message).Contains("contains zeros");
        }

        /// <summary>
        /// Guards issue #308: every integer format must unpack to Lua's integer subtype with
        /// the exact two's-complement payload, including values outside the double-exact range.
        /// </summary>
        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task UnpackIntegerFormatsPreserveIntegerSubtypeAndPayload(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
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
                "
            );

            LuaValue[] tuple = result.Tuple ?? System.Array.Empty<LuaValue>();
            await Assert.That(tuple[0].AsInteger()).IsEqualTo(0);
            await Assert.That(tuple[1].AsInteger()).IsEqualTo(long.MaxValue);
            await Assert.That(tuple[2].AsInteger()).IsEqualTo(long.MinValue);
            await Assert.That(tuple[3].AsInteger()).IsEqualTo(-1L);
            await Assert.That(tuple[4].AsInteger()).IsEqualTo(long.MinValue);
            await Assert.That(tuple[5].AsInteger()).IsEqualTo(long.MaxValue);
            await Assert.That(tuple[6].AsInteger()).IsEqualTo(long.MinValue);
            await Assert.That(tuple[1].LuaNumber.IsInteger).IsTrue();
            await Assert.That(tuple[2].LuaNumber.IsInteger).IsTrue();
        }

        /// <summary>
        /// Guards the pack-side half of issue #308: Lua only range-checks integer fields
        /// narrower than <c>lua_Integer</c>, so full-width unsigned formats accept negative
        /// values and keep their two's-complement bytes.
        /// </summary>
        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task PackFullWidthFormatsAcceptNegativeValuesAndKeepBytes(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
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
                "
            );

            LuaValue[] tuple = result.Tuple ?? System.Array.Empty<LuaValue>();
            string allOnes8 = "ff ff ff ff ff ff ff ff";
            string allOnes16 = string.Join(" ", System.Linq.Enumerable.Repeat("ff", 16));
            string lowOnesHighZeros = "ff ff ff ff ff ff ff ff 00 00 00 00 00 00 00 00";

            await Assert.That(tuple[0].String).IsEqualTo(allOnes8);
            await Assert.That(tuple[1].String).IsEqualTo(allOnes8);
            await Assert.That(tuple[2].String).IsEqualTo(allOnes8);
            await Assert.That(tuple[3].String).IsEqualTo(allOnes8);
            await Assert.That(tuple[4].String).IsEqualTo(allOnes16);
            await Assert.That(tuple[5].String).IsEqualTo(lowOnesHighZeros);
            for (int index = 6; index <= 10; index++)
            {
                await Assert.That(tuple[index].CastToBool()).IsTrue();
            }
        }

        /// <summary>
        /// Guards issue #308's wide-field rules: <c>unpack</c> rejects values wider than
        /// <c>lua_Integer</c> unless every extra octet is the required sign/zero extension.
        /// </summary>
        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task UnpackWideIntegerFieldsEnforceExtensionBytes(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local ff8 = string.rep(string.char(255), 8)
                local z8 = string.rep(string.char(0), 8)

                local function rejected(spec, data)
                    return not pcall(string.unpack, spec, data)
                end

                local results = {
                    string.unpack('<I16', ff8 .. z8),
                    string.unpack('<i16', ff8 .. ff8),
                    tostring(rejected('<i16', ff8 .. z8)),
                    tostring(rejected('<I16', ff8 .. ff8)),
                    tostring(rejected('<I16', ff8 .. z8:sub(2) .. string.char(1))),
                }

                print('wide', table.concat(results, '|'))
                return string.unpack('<I16', ff8 .. z8),
                    string.unpack('<i16', ff8 .. ff8),
                    rejected('<i16', ff8 .. z8),
                    rejected('<I16', ff8 .. ff8),
                    rejected('<I16', ff8 .. z8:sub(2) .. string.char(1))
                "
            );

            LuaValue[] tuple = result.Tuple ?? System.Array.Empty<LuaValue>();
            await Assert.That(tuple[0].AsInteger()).IsEqualTo(-1L);
            await Assert.That(tuple[1].AsInteger()).IsEqualTo(-1L);
            await Assert.That(tuple[2].CastToBool()).IsTrue();
            await Assert.That(tuple[3].CastToBool()).IsTrue();
            await Assert.That(tuple[4].CastToBool()).IsTrue();
        }

        /// <summary>
        /// Guards the <c>s</c> length-prefix path against CLR exceptions from a wrapped
        /// length; reference Lua reports the data string as too short.
        /// </summary>
        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task UnpackLengthPrefixedStringRejectsWrappedLength(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local huge = string.rep(string.char(255), 8) .. 'abc'
                local ok, message = pcall(string.unpack, 's', huge)
                local wide = string.rep(string.char(255), 16) .. 'abc'
                local wideOk, wideMessage = pcall(string.unpack, 's16', wide)
                print('length', ok, message, wideOk, wideMessage)
                return ok, message, wideOk, wideMessage
                "
            );

            LuaValue[] tuple = result.Tuple ?? System.Array.Empty<LuaValue>();
            await Assert.That(tuple[0].CastToBool()).IsFalse();
            // Lua 5.3 turns a wrapped length into a failing allocation attempt; 5.4+
            // reports the data string as too short.
            string expectedLengthError =
                version >= LuaCompatibilityVersion.Lua54
                    ? "data string too short"
                    : "memory allocation error: block too big";
            await Assert.That(tuple[1].String).Contains(expectedLengthError);
            await Assert.That(tuple[2].CastToBool()).IsFalse();
            await Assert
                .That(tuple[3].String)
                .Contains("16-byte integer does not fit into Lua Integer");
        }

        /// <summary>
        /// Lua 5.3 reads an unterminated <c>z</c> string to the end of the data; Lua 5.4+
        /// reports "unfinished string for format 'z'".
        /// </summary>
        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task UnpackZeroTerminatedStringWithoutTerminatorFollowsVersion(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
                local ok, valueOrMessage = pcall(string.unpack, 'z', 'abc')
                print('z-unterminated', tostring(ok), tostring(ok and valueOrMessage or 'error'))
                return ok, valueOrMessage
                "
            );

            LuaValue[] tuple = result.Tuple ?? System.Array.Empty<LuaValue>();
            bool requiresTerminator = version >= LuaCompatibilityVersion.Lua54;
            await Assert.That(tuple[0].CastToBool()).IsEqualTo(!requiresTerminator);
            if (requiresTerminator)
            {
                await Assert.That(tuple[1].String).Contains("unfinished string for format 'z'");
            }
            else
            {
                await Assert.That(tuple[1].String).IsEqualTo("abc");
            }
        }

        /// <summary>
        /// Guards the format-parsing and diagnostic fixes found in review of #310: overflow-safe
        /// numerals, per-argument error indices, and cursor safety for repeated <c>z</c> fields.
        /// </summary>
        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task PackErrorsNameTheFailingArgumentAndRejectOversizedNumerals(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScript(version);
            LuaValue result = script.DoString(
                @"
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
                    z0 == 'true', bb == 'true', bB == 'true',
                    bc1 == 'true', bz == 'true', s1 == 'true'
                "
            );

            LuaValue[] tuple = result.Tuple ?? System.Array.Empty<LuaValue>();
            await Assert.That(tuple[0].CastToBool()).IsFalse();
            await Assert.That(tuple[1].CastToBool()).IsFalse();

            // Lua 5.5 widened the format numeral limit; 5.3 and 5.4 reject it.
            bool wideNumerals = version >= LuaCompatibilityVersion.Lua55;
            await Assert.That(tuple[2].CastToBool()).IsEqualTo(wideNumerals);
            if (wideNumerals)
            {
                await Assert.That(tuple[3].AsInteger()).IsEqualTo(4294967296L);
            }

            for (int index = 4; index < 10; index++)
            {
                await Assert.That(tuple[index].CastToBool()).IsTrue();
            }
        }
    }
}
