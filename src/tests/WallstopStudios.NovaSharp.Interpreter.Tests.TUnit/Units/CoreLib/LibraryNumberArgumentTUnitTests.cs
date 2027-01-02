namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.CoreLib
{
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    /// <summary>
    /// Pins library number arguments to the version-aware Lua numeral grammar shared by
    /// <c>tonumber</c> and arithmetic coercion.
    /// </summary>
    internal sealed class LibraryNumberArgumentTUnitTests
    {
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task FormatParsesNumericStringsWithLuaNumeralGrammar(
            LuaCompatibilityVersion version
        )
        {
            // Expected text is reference Lua output on every version. Lua 5.1 accepts
            // strtod's nan/infinity spellings; Lua 5.2+ reject them as non-numerals.
            Script script = new(version);
            LuaValue result = script.DoString(
                @"
local function classify(message)
  if message:find('number expected', 1, true) then return 'not-number' end
  if message:find('number has no integer representation', 1, true) then return 'no-int' end
  if message:find('not a number in proper range', 1, true)
    or message:find('not a non-negative number in proper range', 1, true) then return 'range' end
  return 'error'
end
local function describe(value)
  local ok, formatted = pcall(string.format, '%d', value)
  local outOfRange = value == '9223372036854775807' or value == '0xffffffffffffffff'
  if not ok then
    local outcome = classify(tostring(formatted))
    if _VERSION == 'Lua 5.2' and outOfRange and outcome == 'range' then
      return 'out-of-range'
    end
    return outcome
  end
  if value == 'nan' then return 'accepted' end
  -- Casts of out-of-range doubles are CPU-defined before Lua 5.3.
  if _VERSION == 'Lua 5.1' and outOfRange then return 'accepted' end
  if _VERSION == 'Lua 5.2' and outOfRange then return 'out-of-range' end
  return formatted
end
local summary = table.concat({
  describe('0x10'),
  describe(' 0x1p4 '),
  describe(' 1e2 '),
  describe('9223372036854775807'),
  describe('0xffffffffffffffff'),
  describe('nan'),
  describe('1.5'),
  describe('nope'),
  describe('\t0x10\n'),
  describe('\194\16016'),
}, '|')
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
                            "16|16|100|accepted|accepted|accepted|1|not-number|16|not-number",
                        LuaCompatibilityVersion.Lua52 =>
                            "16|16|100|out-of-range|out-of-range|not-number|1|not-number|16|not-number",
                        _ =>
                            "16|16|100|9223372036854775807|-1|not-number|no-int|not-number|16|not-number",
                    }
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task FloorParsesNumericStringsWithLuaNumeralGrammar(
            LuaCompatibilityVersion version
        )
        {
            // math.floor checks lua_isinteger before converting; numeric strings therefore
            // travel through luaL_checknumber and only narrow the result when it fits.
            Script script = new(version);
            LuaValue result = script.DoString(
                @"
local function describe(value)
  local ok, result = pcall(math.floor, value)
  if not ok then return 'error' end
  if value == 'nan' then
    if result ~= result then return 'nan' end
    return 'number'
  end
  local kind = math.type and math.type(result) or 'number'
  local text
  if result == 2 ^ 63 then
    text = '2^63'
  elseif result == 2 ^ 64 then
    text = '2^64'
  else
    text = tostring(result)
  end
  return kind .. ':' .. text
end
local summary = table.concat({
  describe('0x10'),
  describe(' 0x1p4 '),
  describe(' 1e2 '),
  describe('9223372036854775807'),
  describe('0xffffffffffffffff'),
  describe('nan'),
  describe('1.5'),
  describe('nope'),
}, '|')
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
                            "number:16|number:16|number:100|number:2^63|number:2^64|nan|number:1|error",
                        LuaCompatibilityVersion.Lua52 =>
                            "number:16|number:16|number:100|number:2^63|number:2^64|error|number:1|error",
                        _ =>
                            "integer:16|integer:16|integer:100|float:2^63|integer:-1|error|integer:1|error",
                    }
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RepParsesNumericStringsWithLuaNumeralGrammar(
            LuaCompatibilityVersion version
        )
        {
            // Counts follow luaL_checkinteger from Lua 5.3 and truncate in 5.1/5.2.
            Script script = new(version);
            LuaValue result = script.DoString(
                @"
local function describe(value)
  local ok, result = pcall(string.rep, 'a', value)
  if not ok then
    local message = tostring(result)
    if message:find('number expected', 1, true) then return 'not-number' end
    if message:find('number has no integer representation', 1, true) then return 'no-int' end
    return 'error'
  end
  return result
end
local summary = table.concat({
  describe('0x2'),
  describe(' 0x2 '),
  describe('1e1'),
  describe('2.5'),
  describe('nope'),
}, '|')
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
                            "aa|aa|aaaaaaaaaa|aa|not-number",
                        _ => "aa|aa|aaaaaaaaaa|no-int|not-number",
                    }
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task RepPreservesLongHexIntegerWrapForCount(LuaCompatibilityVersion version)
        {
            // 0x10000000000000002 wraps modulo 2^64 to 2 on Lua 5.3+, so the count stays exact.
            Script script = new(version);
            LuaValue result = script.DoString(
                @"
local repeated = string.rep('a', '0x10000000000000002')
print(repeated)
return repeated
"
            );

            await Assert.That(result.String).IsEqualTo("aa").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task SharedNumberCoercionReachesOtherLibraryFunctions(
            LuaCompatibilityVersion version
        )
        {
            // Covers the other shared AsType/CheckType callers: string indices,
            // code points, select, math.tointeger, and os.time/os.date timestamps.
            Script script = new(version);
            LuaValue result = script.DoString(
                @"
local numericTime = os.time({year=2000, month=1, day=1, hour=0, min=0, sec=0})
local stringTime = os.time({year='0x7d0', month='0x1', day='0x1', hour='0x0', min='0x0', sec='0x0'})
local negativeZeroTime = os.time({year=2000, month=1, day=1, hour=-0.0, min=0, sec=0})
local negativeZeroStringTime = os.time({year=2000, month=1, day=1, hour='-0.0', min=0, sec=0})
local toInteger = math.tointeger and math.tointeger('9223372036854775807') or 'n/a'
local function outOfRangeOutcome()
  if _VERSION == 'Lua 5.1' or _VERSION == 'Lua 5.2' then return 'legacy' end
  local ok, err = pcall(os.time, {year='4294969296', month=1, day=1})
  if ok then return 'accepted' end
  return tostring(err):find('out-of-bound', 1, true) and 'out-of-bound' or 'error'
end
local function selectOutcome(index, first, second)
  local ok, result = pcall(function() return table.concat({select(index, first, second)}) end)
  if not ok then return 'error' end
  return result == '' and 'empty' or result
end
local summary = table.concat({
  tostring(string.byte('abc', '0x2')),
  string.sub('abcdef', '0x2', '0x4'),
  string.char('0x41'),
  tostring(select('0x2', 'a', 'b', 'c')),
  tostring(math.tointeger and math.tointeger('0x10') or 'n/a'),
  tostring(toInteger),
  tostring(numericTime == stringTime),
  tostring(os.date('%Y', '0x10') == os.date('%Y', 16)),
  tostring(negativeZeroTime == numericTime),
  tostring(negativeZeroStringTime == numericTime),
  outOfRangeOutcome(),
  selectOutcome('4294967297', 'a', 'b'),
  selectOutcome('4294967296', 'a', 'b'),
  selectOutcome('-4294967295', 'a', 'b'),
}, '|')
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
                            "98|bcd|A|b|n/a|n/a|true|true|true|true|legacy|ab|error|ab",
                        _ =>
                            "98|bcd|A|b|16|9223372036854775807|true|true|true|true|out-of-bound|empty|empty|error",
                    }
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task TracebackValidatesNumericLevelLikeReference(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"
local function outcome(call)
  local ok, value = pcall(call)
  if ok then return 'ok' end
  local message = tostring(value)
  if message:find('number expected', 1, true) then return 'not-number' end
  if message:find('number has no integer representation', 1, true) then return 'no-int' end
  return 'error'
end
local co = coroutine.create(function() end)
local summary = table.concat({
  outcome(function() return debug.traceback('x', 'nope') end),
  outcome(function() return debug.traceback('x', 1.5) end),
  outcome(function() return debug.traceback('x', '0x1') end),
  outcome(function() return debug.traceback(co, 'x', 'nope') end),
  outcome(function() return debug.traceback(co, 'x', 1.5) end),
  outcome(function() return debug.traceback('x', nil) end),
}, '|')
print(summary)
return summary
"
            );

            await Assert
                .That(result.String)
                .IsEqualTo(
                    version switch
                    {
                        LuaCompatibilityVersion.Lua52 => "not-number|ok|ok|not-number|ok|ok",
                        _ => "not-number|no-int|ok|not-number|no-int|ok",
                    }
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ArgumentContainersPreserveNumberGrammarVersion()
        {
            LuaValue[] numeric = { LuaValue.NewString("9007199254740993") };
            CallbackArguments legacy = new(
                numeric,
                isMethodCall: false,
                numberGrammarVersion: LuaCompatibilityVersion.Lua52
            );
            LuaNumber legacyParsed = legacy.AsType(0, "probe", DataType.Number).LuaNumber;

            LuaNumber viewParsed = ParseWithView(numeric, LuaCompatibilityVersion.Lua53);
            LuaNumber wrappedParsed = ParseWrappedLegacy(legacy);

            CallbackArguments methodCall = new(
                LuaValue.NewString("self"),
                LuaValue.NewString("0x10"),
                isMethodCall: true,
                numberGrammarVersion: LuaCompatibilityVersion.Lua51
            );
            LuaNumber skippedParsed = ParseSkippedMethodCall(methodCall);

            await Assert.That(legacyParsed.IsFloat).IsTrue().ConfigureAwait(false);
            await Assert
                .That(legacyParsed.ToDouble)
                .IsEqualTo(9007199254740992d)
                .ConfigureAwait(false);
            await Assert.That(viewParsed.IsInteger).IsTrue().ConfigureAwait(false);
            await Assert
                .That(viewParsed.AsInteger)
                .IsEqualTo(9007199254740993L)
                .ConfigureAwait(false);
            await Assert.That(wrappedParsed.IsFloat).IsTrue().ConfigureAwait(false);
            await Assert.That(skippedParsed.IsFloat).IsTrue().ConfigureAwait(false);
            await Assert.That(skippedParsed.ToDouble).IsEqualTo(16d).ConfigureAwait(false);
        }

        private static LuaNumber ParseWithView(
            LuaValue[] arguments,
            LuaCompatibilityVersion version
        )
        {
            CallbackArgumentsView view = new(
                (IList<LuaValue>)arguments,
                isMethodCall: false,
                numberGrammarVersion: version
            );
            return view.AsType(0, "probe", DataType.Number).LuaNumber;
        }

        private static LuaNumber ParseWrappedLegacy(CallbackArguments legacy)
        {
            CallbackArgumentsView view = new(legacy);
            return view.AsType(0, "probe", DataType.Number).LuaNumber;
        }

        private static LuaNumber ParseSkippedMethodCall(CallbackArguments methodCall)
        {
            CallbackArguments skipped = methodCall.SkipMethodCall();
            return skipped.AsType(0, "probe", DataType.Number).LuaNumber;
        }
    }
}
