namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.CoreLib
{
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    /// <summary>
    /// Pins <c>string.format</c> conversions to reference Lua 5.1-5.5 output where C
    /// <c>printf</c> rules and version differences decide the text.
    /// </summary>
    internal sealed class StringFormatConversionTUnitTests
    {
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task FormatCharacterConversionWrapsToAByte(LuaCompatibilityVersion version)
        {
            // Reference Lua casts the code to a byte; Lua 5.1 appends each item only up to its first NUL.
            // The expected text is reference Lua output on x86-64 Linux.
            Script script = new(version);
            LuaValue result = script.DoString(
                @"
local function bytes(s)
  local out = {}
  for i = 1, #s do out[i] = s:byte(i) end
  return table.concat(out, ',')
end
local function convert(codes)
  local out = {}
  for _, code in ipairs(codes) do
    local ok, value = pcall(string.format, '%c', code)
    out[#out + 1] = ok and bytes(value) or (value:gsub(""'string%.format'"", ""'format'""):gsub(""'%?'"", ""'format'""))
  end
  return table.concat(out, ';')
end
local summary = bytes(string.format('%c%c%c|%3c|%-3c|', -1, 321, 0, 0, 0)) .. ' ' .. convert({ 255, 256, 65.5 })
print(summary)
-- Codes outside the C int range convert by the CPU's rules before Lua 5.3, so they are returned, not printed.
return summary .. ' ' .. convert({ 2 ^ 31 + 65, 2 ^ 32 + 65, -2 ^ 31 - 1, math.huge })
"
            );

            await Assert
                .That(result.String)
                .IsEqualTo(
                    version switch
                    {
                        LuaCompatibilityVersion.Lua51 => "255,65,124,32,32,124,124 255;;65 ;;;",
                        LuaCompatibilityVersion.Lua52 =>
                            "255,65,0,124,32,32,0,124,0,32,32,124 255;0;65 65;65;255;0",
                        _ =>
                            "255,65,0,124,32,32,0,124,0,32,32,124 255;0;bad argument #2 to 'format' (number has no integer representation) 65;65;255;bad argument #2 to 'format' (number has no integer representation)",
                    }
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task FormatAlternateFlagKeepsTheDecimalPoint(LuaCompatibilityVersion version)
        {
            // The # flag keeps the decimal point and %g trailing zeros (#383).
            // The expected text is reference Lua output on x86-64 Linux.
            Script script = new(version);
            LuaValue result = script.DoString(
                @"
local summary = string.format('%#g|%#.0f|%#.0e|%#.3g|%#x|%#o|%#.0g|%#10.3G|%-#8.0f|%#.3g|',
  1, 1, 5, 100, 255, 8, 0, 1e-10, 2, 1000)
print(summary)
-- When rounding alone carries a fixed-style %#g value into exponent form, glibc keeps no fraction digits where the C standard keeps them, so these are returned, not printed.
return summary .. ' ' .. string.format('%#.3g|%#g|%#10.2G', 999.9, 999999.5, -99.97)
"
            );

            await Assert
                .That(result.String)
                .IsEqualTo(
                    "1.00000|1.|5.e+00|100.|0xff|010|0.|  1.00E-10|2.      |1.00e+03| 1.e+03|1.e+06|   -1.E+02"
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task FormatNonFiniteValuesUseCSpelling(LuaCompatibilityVersion version)
        {
            // Infinity and NaN print as C printf spells them, padded with spaces even under the 0 flag.
            // The expected text is reference Lua output on x86-64 Linux.
            Script script = new(version);
            LuaValue result = script.DoString(
                @"
local nan = 0 / 0
local summary = string.format('[%f|%5.1e|%-6g|%+G|% E]', math.huge, -math.huge, math.huge,
  math.huge, math.huge) .. ' ' .. string.format('%f|%e|%g|%G', nan, nan, nan, nan):gsub('%-', '')
print(summary)
-- The sign of 0/0 and the spelling of NaN depend on the platform, so padded NaN and the 0 flag are returned, not printed.
local padded = { string.format('%5.1e|%-6g|%+G|% f|%05f', nan, nan, nan, nan, nan),
  string.format('%5.1e|%-6g|%+G|% f|%05f', -nan, -nan, -nan, -nan, -nan) }
table.sort(padded)
return summary .. ' ' .. table.concat(padded, ' ') .. ' ' .. string.format('%010f', -math.huge)
"
            );

            await Assert
                .That(result.String)
                .IsEqualTo(
                    "[inf| -inf|inf   |+INF| INF] nan|nan|nan|NAN   nan|nan   |+NAN| nan|  nan  -nan|-nan  |-NAN|-nan| -nan       -inf"
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task FormatStringConversionHandlesEmbeddedNul(LuaCompatibilityVersion version)
        {
            // Lua 5.1 and 5.2 pass %s through sprintf, which stops at a NUL; Lua 5.3+ keep a bare %s whole and reject NUL under modifiers.
            // The expected text is reference Lua output on x86-64 Linux.
            Script script = new(version);
            LuaValue result = script.DoString(
                @"
local function bytes(s)
  local out = {}
  for i = 1, #s do out[i] = s:byte(i) end
  return table.concat(out, ',')
end
local plain = bytes(string.format('%s', 'a\0b'))
local ok, padded = pcall(string.format, '%5s', 'a\0b')
local long = #string.format('%s', string.rep('x', 120) .. '\0y')
local summary = plain .. ' ' .. tostring(ok) .. ' ' .. (ok and bytes(padded) or (padded:gsub(""'string%.format'"", ""'format'""))) .. ' ' .. long
print(summary)
return summary
"
            );

            await Assert
                .That(result.String)
                .IsEqualTo(
                    version switch
                    {
                        LuaCompatibilityVersion.Lua51 or LuaCompatibilityVersion.Lua52 =>
                            "97 true 32,32,32,32,97 122",
                        _ =>
                            "97,0,98 false bad argument #2 to 'format' (string contains zeros) 122",
                    }
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task FormatIntegerConversionsConvertFloatsLikeReferenceLua(
            LuaCompatibilityVersion version
        )
        {
            // Lua 5.1 converts like x86-64 C casts, Lua 5.2 range-checks the cast, and Lua 5.3+ require an integer representation.
            // The expected text is reference Lua output on x86-64 Linux.
            Script script = new(version);
            LuaValue result = script.DoString(
                @"
local function convert(cases)
  local out = {}
  for _, case in ipairs(cases) do
    local ok, value = pcall(string.format, case[1], case[2])
    out[#out + 1] = ok and value or (value:gsub(""'string%.format'"", ""'format'""):gsub(""'%?'"", ""'format'""))
  end
  return table.concat(out, ' | ')
end
local summary = convert({ { '%d', -3.7 }, { '%u', 3.7 }, { '%x', 255.9 }, { '%5.3o', 8 } })
print(summary)
-- Before Lua 5.3 these are C casts whose result depends on the CPU and the width of long, so they are returned, not printed.
return summary .. ' || ' .. convert({ { '%d', 2 ^ 63 }, { '%d', -2 ^ 63 }, { '%x', 2 ^ 63 }, { '%x', 2 ^ 64 }, { '%x', -3.7 },
  { '%o', 0 / 0 } })
"
            );

            await Assert
                .That(result.String)
                .IsEqualTo(
                    version switch
                    {
                        LuaCompatibilityVersion.Lua51 =>
                            "-3 | 3 | ff |   010 || -9223372036854775808 | -9223372036854775808 | 8000000000000000 | 0 | fffffffffffffffd | 1000000000000000000000",
                        LuaCompatibilityVersion.Lua52 =>
                            "-3 | 3 | ff |   010 || bad argument #2 to 'format' (not a number in proper range) | -9223372036854775808 | 8000000000000000 | bad argument #2 to 'format' (not a non-negative number in proper range) | bad argument #2 to 'format' (not a non-negative number in proper range) | bad argument #2 to 'format' (not a non-negative number in proper range)",
                        _ =>
                            "bad argument #2 to 'format' (number has no integer representation) | bad argument #2 to 'format' (number has no integer representation) | bad argument #2 to 'format' (number has no integer representation) |   010 || bad argument #2 to 'format' (number has no integer representation) | -9223372036854775808 | bad argument #2 to 'format' (number has no integer representation) | bad argument #2 to 'format' (number has no integer representation) | bad argument #2 to 'format' (number has no integer representation) | bad argument #2 to 'format' (number has no integer representation)",
                    }
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task FormatQuotedLiteralFollowsTheVersion(LuaCompatibilityVersion version)
        {
            // Lua 5.1 escapes only CR and NUL, Lua 5.2 escapes control bytes, and Lua 5.3+ also write number, nil, and boolean literals.
            // The expected text is reference Lua output on x86-64 Linux.
            Script script = new(version);
            LuaValue result = script.DoString(
                @"
local function show(s)
  return (s:gsub('[^ -~]', function(c) return '<' .. c:byte() .. '>' end))
end
local out = {}
for _, value in ipairs({ 1 / 3, 42, 1.0, -0.5, 1e300, math.huge, -math.huge }) do
  out[#out + 1] = string.format('%q', value)
end
out[#out + 1] = show(string.format('%q', 'a\r\0001\127""\\'))
local ok, message = pcall(string.format, '%q', {})
out[#out + 1] = ok and 'accepted' or (message:gsub(""'string%.format'"", ""'format'""):gsub(""'%?'"", ""'format'""))
local summary = table.concat(out, ' ')
print(summary)
return summary
"
            );

            await Assert
                .That(result.String)
                .IsEqualTo(
                    version switch
                    {
                        LuaCompatibilityVersion.Lua51 =>
                            "\"0.33333333333333\" \"42\" \"1\" \"-0.5\" \"1e+300\" \"inf\" \"-inf\" \"a\\r\\0001<127>\\\"\\\\\" bad argument #2 to 'format' (string expected, got table)",
                        LuaCompatibilityVersion.Lua52 =>
                            "\"0.33333333333333\" \"42\" \"1\" \"-0.5\" \"1e+300\" \"inf\" \"-inf\" \"a\\13\\0001\\127\\\"\\\\\" bad argument #2 to 'format' (string expected, got table)",
                        LuaCompatibilityVersion.Lua53 =>
                            "0x1.5555555555555p-2 42 0x1p+0 -0x1p-1 0x1.7e43c8800759cp+996 inf -inf \"a\\13\\0001\\127\\\"\\\\\" bad argument #2 to 'format' (value has no literal form)",
                        _ =>
                            "0x1.5555555555555p-2 42 0x1p+0 -0x1p-1 0x1.7e43c8800759cp+996 1e9999 -1e9999 \"a\\13\\0001\\127\\\"\\\\\" bad argument #2 to 'format' (value has no literal form)",
                    }
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task FormatHexFloatRoundsHalfToEvenAndKeepsSubnormals(
            LuaCompatibilityVersion version
        )
        {
            // %a rounds half to even, lets a carry reach the leading digit, and writes subnormals as 0x0.hhhp-1022.
            // The expected text is reference Lua output on x86-64 Linux.
            Script script = new(version);
            LuaValue result = script.DoString(
                @"
-- C leaves the %a leading digit and subnormal form to the library, so the text is returned, not printed.
-- Lua built as C89, like the Windows reference, rejects %a modifiers, so the call is protected.
local ok, text = pcall(string.format, '%.0a|%.1a|%.1a|%.1a|%a|%.2a|%010a|%-+10A|%#.0a|%.3a',
  1.5, 1.03125, 1.09375, 1.99, 4.9e-324, 2 ^ -1074, 1.5, 0.5, 1, -1 / math.huge)
return text
"
            );

            await Assert
                .That(result.String)
                .IsEqualTo(
                    "0x2p+0|0x1.0p+0|0x1.2p+0|0x2.0p+0|0x0.0000000000001p-1022|0x0.00p-1022|0x001.8p+0|+0X1P-1   |0x1.p+0|-0x0.000p+0"
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task FormatPointerConversionMatchesLua54(LuaCompatibilityVersion version)
        {
            // %p formats lua_topointer with the - flag and width; non-pointer values become (null).
            Script script = new(version);
            LuaValue result = script.DoString(
                @"
local function shape(s)
  return (s:gsub('^0x%x+$', 'ADDR'):gsub('^%x%x%x%x%x%x%x%x%x*$', 'ADDR'))
end
local function pointer(v) return string.format('%p', v) end
local t = {}
local t2 = {}
local f = function() end
local co = coroutine.create(function() end)
local s = 'abc'
local u = io.stdout
local rawT = pointer(t)
local rawT2 = pointer(t2)
local paddedLeft = string.format('%99p', t2)
local paddedRight = string.format('%-99p', t2)
local padOk = #paddedLeft == 99 and #paddedRight == 99
  and paddedLeft:sub(-#rawT2) == rawT2
  and paddedRight:sub(1, #rawT2) == rawT2
  and paddedLeft:sub(1, 1) == ' '
  and paddedRight:sub(-1) == ' '
local tight = string.format('%1p', t2) == rawT2
local shortA = string.sub('abcdef', 1, 3)
local shortB = string.sub('abcdef', 1, 3)
local longA = string.rep('x', 41)
local longB = string.rep('x', 41)
local shortMbA = string.rep('é', 20)
local shortMbB = string.rep('é', 20)
local longMbA = string.rep('é', 21)
local longMbB = string.rep('é', 21)
local keep = string.sub('abcdef', 1, 3)
local drop = string.sub('abcdef', 1, 3)
local keepPointer = pointer(keep)
local dropPointer = pointer(drop)
drop = nil
assert(drop == nil)
collectgarbage()
local unobservedKeep = string.sub('abcdef', 1, 3)
local observedTemp = pointer(string.sub('abcdef', 1, 3))
collectgarbage()
local weakStability = pointer(keep) == keepPointer
  and keepPointer == dropPointer
  and pointer(unobservedKeep) == observedTemp
local longSub = string.sub(longA, 1, #longA)
local lowerSame = string.lower(longA)
local upperSame = string.upper(longA)
local gsubSame, gsubSameCount = string.gsub(longA, 'y', 'z')
local gsubChanged, gsubCount = string.gsub(longA, 'x', 'x')
local gsubFnNil, fnNilCount = string.gsub(longA, 'x', function() return nil end)
local gsubFnFalse, fnFalseCount = string.gsub(longA, 'x', function() return false end)
local gsubFnString, fnStringCount = string.gsub(longA, 'x', function() return 'y' end)
local gsubTableNil, tableNilCount = string.gsub(longA, 'x', {})
local gsubTableFalse, tableFalseCount = string.gsub(longA, 'x', { x = false })
local gsubTableString, tableStringCount = string.gsub(longA, 'x', { x = 'y' })
local gsubShortSame = string.gsub(shortA, 'z', 'q')
local gsubShortChanged = string.gsub(shortA, 'a', 'x')
local matchedLong = string.match(longA, '^(x+)$')
local matchedShort = string.match(shortA, '^(abc)$')
local identityRules = pointer(shortA) == pointer(shortB)
  and pointer(shortA) == pointer('abc')
  and pointer('') == pointer(string.sub('abc', 1, 0))
  and pointer('') ~= '(null)'
  and pointer(string.sub(shortA, 1, #shortA)) == pointer(shortA)
  and pointer(longA) == pointer(longA)
  and pointer(longA) ~= pointer(longB)
  and pointer(longSub) ~= pointer(longA)
  and pointer(lowerSame) ~= pointer(longA)
  and pointer(upperSame) ~= pointer(longA)
  and pointer(lowerSame) ~= pointer(upperSame)
  and gsubSameCount == 0
  and pointer(gsubSame) == pointer(longA)
  and gsubCount == #longA
  and pointer(gsubChanged) ~= pointer(longA)
  and fnNilCount == #longA
  and pointer(gsubFnNil) == pointer(longA)
  and fnFalseCount == #longA
  and pointer(gsubFnFalse) == pointer(longA)
  and fnStringCount == #longA
  and pointer(gsubFnString) ~= pointer(longA)
  and tableNilCount == #longA
  and pointer(gsubTableNil) == pointer(longA)
  and tableFalseCount == #longA
  and pointer(gsubTableFalse) == pointer(longA)
  and tableStringCount == #longA
  and pointer(gsubTableString) ~= pointer(longA)
  and pointer(gsubShortSame) == pointer(shortA)
  and pointer(gsubShortChanged) == pointer('xbc')
  and pointer(matchedLong) ~= pointer(longA)
  and pointer(matchedShort) == pointer(shortA)
  and pointer(shortMbA) == pointer(shortMbB)
  and pointer(longMbA) ~= pointer(longMbB)
  and weakStability
  and #string.format('%20p', string.rep('x', 40)) == 20
local stable = pointer(t) == rawT and pointer(f) == pointer(f)
  and pointer(co) == pointer(co) and pointer(s) == pointer(s)
  and pointer(u) == pointer(u)
local distinct = rawT ~= rawT2
local tostringMatches = rawT == tostring(t):match('^table: (.+)$')
  and pointer(f) == tostring(f):match('^function: (.+)$')
  and pointer(co) == tostring(co):match('^thread: (.+)$')
local protected = setmetatable({}, { __tostring = function() error('called') end })
local ignoresTostring = pointer(protected) == pointer(protected)
local nulls = string.format('%p|%p|%p|%p|%p', nil, true, false, 1, 1.5)
local paddedNull = string.format('[%8p][%-8p]', nil, nil)
local invalid = {}
for _, spec in ipairs({ '%.3p', '%010p', '%+p', '% p', '%#p', '%5.2p', '%100p' }) do
  local ok, message = pcall(string.format, spec, 1)
  invalid[#invalid + 1] = ok and 'accepted' or message
end
local summary = table.concat({
  nulls,
  paddedNull,
  shape(rawT),
  shape(pointer(f)),
  shape(pointer(co)),
  shape(pointer(s)),
  shape(pointer(u)),
  tostring(stable),
  tostring(distinct),
  tostring(tostringMatches),
  tostring(ignoresTostring),
  tostring(padOk),
  tostring(tight),
  tostring(identityRules),
}, ';') .. ';' .. table.concat(invalid, '|')
print(summary)
return summary, rawT
"
            );

            const string expected =
                "(null)|(null)|(null)|(null)|(null);[  (null)][(null)  ]"
                + ";ADDR;ADDR;ADDR;ADDR;ADDR;true;true;true;true;true;true;true"
                + ";invalid conversion specification: '%.3p'"
                + "|invalid conversion specification: '%010p'"
                + "|invalid conversion specification: '%+p'"
                + "|invalid conversion specification: '% p'"
                + "|invalid conversion specification: '%#p'"
                + "|invalid conversion specification: '%5.2p'"
                + "|invalid conversion specification: '%100p'";
            await Assert.That(result.Tuple[0].String).IsEqualTo(expected).ConfigureAwait(false);
            await Assert
                .That(result.Tuple[1].String)
                .Matches("^0x[0-9a-f]+$")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsUntil(LuaCompatibilityVersion.Lua53)]
        public async Task FormatPointerConversionStaysInvalidBeforeLua54(
            LuaCompatibilityVersion version
        )
        {
            // %p is a Lua 5.4 conversion; earlier versions report their legacy option error.
            Script script = new(version);
            LuaValue result = script.DoString(
                @"
local cases = { '%p', '%5p', '%-5p', '%.3p', '%010p', '%p%p' }
local out = {}
for _, spec in ipairs(cases) do
  local ok, message = pcall(string.format, spec, 1, 2)
  out[#out + 1] = ok and ('ok:' .. message)
    or (message:gsub(""'string%.format'"", ""'format'""):gsub(""'%?'"", ""'format'""))
end
local summary = table.concat(out, '|')
print(summary)
return summary
"
            );

            const string expected =
                "invalid option '%p' to 'format'"
                + "|invalid option '%p' to 'format'"
                + "|invalid option '%p' to 'format'"
                + "|invalid option '%p' to 'format'"
                + "|invalid option '%p' to 'format'"
                + "|invalid option '%p' to 'format'";
            await Assert.That(result.String).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task FormatRejectsMalformedDirectivesWithVersionMessages(
            LuaCompatibilityVersion version
        )
        {
            // Lua 5.1-5.3 scan flags, width, and precision; Lua 5.4+ validate each conversion's flags and name the whole directive.
            // The expected text is reference Lua output on x86-64 Linux.
            Script script = new(version);
            LuaValue result = script.DoString(
                @"
local function show(s)
  return (s:gsub('[^ -~]', function(c) return '<' .. c:byte() .. '>' end))
end
local function run(formats)
  local out = {}
  for _, format in ipairs(formats) do
    local ok, message = pcall(string.format, format, 1)
    local text = ok and ('ok:' .. message) or message:gsub(""'string%.format'"", ""'format'"")
    out[#out + 1] = show(text)
  end
  return table.concat(out, ' | ')
end
local summary = run({ '%y', '%5y', '%-y', '%', '%5.c', '%#c', '%1-d', '%123d', '%------d',
  '%--------------------9f', '%#q', '%ld' })
print(summary)
-- C leaves the 0 flag undefined for %s, so before Lua 5.4 its padding depends on the C library: returned, not printed.
return summary .. ' || ' .. run({ '%05s' })
"
            );

            await Assert
                .That(result.String)
                .IsEqualTo(
                    version switch
                    {
                        LuaCompatibilityVersion.Lua51 =>
                            "invalid option '%y' to 'format' | invalid option '%y' to 'format' | invalid option '%y' to 'format' | invalid option '%' to 'format' | ok:    <1> | ok:<1> | invalid option '%-' to 'format' | invalid format (width or precision too long) | invalid format (repeated flags) | invalid format (repeated flags) | ok:\"1\" | invalid option '%l' to 'format' || ok:    1",
                        LuaCompatibilityVersion.Lua52 =>
                            "invalid option '%y' to 'format' | invalid option '%y' to 'format' | invalid option '%y' to 'format' | invalid option '%<0>' to 'format' | ok:    <1> | ok:<1> | invalid option '%-' to 'format' | invalid format (width or precision too long) | invalid format (repeated flags) | invalid format (repeated flags) | ok:\"1\" | invalid option '%l' to 'format' || ok:    1",
                        LuaCompatibilityVersion.Lua53 =>
                            "invalid option '%y' to 'format' | invalid option '%y' to 'format' | invalid option '%y' to 'format' | invalid option '%<\\0>' to 'format' | ok:    <1> | ok:<1> | invalid option '%-' to 'format' | invalid format (width or precision too long) | invalid format (repeated flags) | invalid format (repeated flags) | ok:1 | invalid option '%l' to 'format' || ok:    1",
                        _ =>
                            "invalid conversion '%y' to 'format' | invalid conversion '%5y' to 'format' | invalid conversion '%-y' to 'format' | invalid conversion '%' to 'format' | invalid conversion specification: '%5.c' | invalid conversion specification: '%#c' | invalid conversion specification: '%1-d' | invalid conversion specification: '%123d' | ok:1 | invalid format (too long) | specifier '%q' cannot have modifiers | invalid conversion '%l' to 'format' || invalid conversion specification: '%05s'",
                    }
                )
                .ConfigureAwait(false);
        }
    }
}
