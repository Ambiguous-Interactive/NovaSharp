namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.EndToEnd
{
    using System;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    internal sealed class StringLibTUnitTests
    {
        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task StringGMatchConcatenatesWords(LuaCompatibilityVersion version)
        {
            string code =
                @"    
				t = '';

				for word in string.gmatch('Hello Lua user', '%a+') do 
					t = t .. word;
				end

				return (t);
				";

            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(code);
            await Assert.That(result.Type).IsEqualTo(DataType.String);
            await Assert.That(result.String).IsEqualTo("HelloLuauser");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public Task StringFindReturnsMatchStartAndEnd(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString("return string.find('Hello Lua user', 'Lua');");
            return EndToEndDynValueAssert.ExpectAsync(result, 7, 9);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public Task StringFindReturnsNilWhenPatternMissing(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString("return string.find('Hello Lua user', 'banana');");
            return EndToEndDynValueAssert.ExpectAsync(result, null);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public Task StringFindRespectsStartIndex(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString("return string.find('Hello Lua user', 'Lua', 1);");
            return EndToEndDynValueAssert.ExpectAsync(result, 7, 9);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public Task StringFindRespectsStartIndexBeyondMatch(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString("return string.find('Hello Lua user', 'Lua', 8);");
            return EndToEndDynValueAssert.ExpectAsync(result, null);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public Task StringFindSupportsNegativeStartIndices(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString("return string.find('Hello Lua user', 'e', -5);");
            return EndToEndDynValueAssert.ExpectAsync(result, 13, 13);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public Task StringFindMatchesPatternsWithoutStart(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString("return string.find('Hello Lua user', '%su');");
            return EndToEndDynValueAssert.ExpectAsync(result, 10, 11);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public Task StringFindMatchesPatternsWithStart(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString("return string.find('Hello Lua user', '%su', 1);");
            return EndToEndDynValueAssert.ExpectAsync(result, 10, 11);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public Task StringFindHonorsPlainSearchFlag(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                "return string.find('Hello Lua user', '%su', 1, true);"
            );
            return EndToEndDynValueAssert.ExpectAsync(result, null);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public Task StringFindExtractsDateFromMessage(LuaCompatibilityVersion version)
        {
            string code =
                @"
				s = 'Deadline is 30/05/1999, firm'
				date = '%d%d/%d%d/%d%d%d%d';
                return s:sub(s:find(date));
			";

            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(code);
            return EndToEndDynValueAssert.ExpectAsync(result, "30/05/1999");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public Task StringFindSupportsFrontierPatterns(LuaCompatibilityVersion version)
        {
            string code =
                @"
				s = 'Deadline is 30/05/1999, firm'
				date = '%f[%S]%d%d/%d%d/%d%d%d%d';
                return s:sub(s:find(date));
			";

            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(code);
            return EndToEndDynValueAssert.ExpectAsync(result, "30/05/1999");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public Task StringFindFrontierPatternMissesWhitespaceBoundary(
            LuaCompatibilityVersion version
        )
        {
            string code =
                @"
				s = 'Deadline is 30/05/1999, firm'
				date = '%f[%s]%d%d/%d%d/%d%d%d%d';
                return s:find(date);
			";

            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(code);
            return EndToEndDynValueAssert.ExpectAsync(result, null);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public Task StringFormatPadsNumericArguments(LuaCompatibilityVersion version)
        {
            string code =
                @"
				d = 5; m = 11; y = 1990
                return string.format('%02d/%02d/%04d', d, m, y)
			";

            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(code);
            return EndToEndDynValueAssert.ExpectAsync(result, "05/11/1990");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public Task StringGSubDuplicatesWords(LuaCompatibilityVersion version)
        {
            string code =
                @"
				s = string.gsub('hello world', '(%w+)', '%1 %1')
                return s, s == 'hello hello world world'
			";

            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(code);
            return EndToEndDynValueAssert.ExpectAsync(result, "hello hello world world", true);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task PrintSupportsVariadicArguments(LuaCompatibilityVersion version)
        {
            string code =
                @"
				print('ciao', 1);
			";

            string printed = null;
            Script scriptHost = new Script(version, CoreModulePresets.Complete);
            LuaValue chunk = scriptHost.LoadString(code);
            scriptHost.Options.DebugPrint = s => printed = s;
            scriptHost.Call(chunk);

            await Assert.That(printed).IsEqualTo("ciao\t1");
        }

        // print/__tostring CLR boundary detection behaves differently in pre-5.4 versions
        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task PrintInvokesToStringMetamethods(LuaCompatibilityVersion version)
        {
            string code =
                @"
				t = {};
				m = {};

				function m.__tostring()
					return 'ciao';
				end

				setmetatable(t, m);

				print(t, 1);
			";

            string printed = null;
            Script scriptHost = new Script(version, CoreModulePresets.Complete);
            LuaValue chunk = scriptHost.LoadString(code);
            scriptHost.Options.DebugPrint = s => printed = s;
            scriptHost.Call(chunk);

            await Assert.That(printed).IsEqualTo("ciao\t1");
        }

        [global::TUnit.Core.Test]
        [LuaVersionsUntil(LuaCompatibilityVersion.Lua52)]
        public Task ToStringMetamethodReturningNothingGivesNilInLua51To52(
            LuaCompatibilityVersion version
        )
        {
            // Lua 5.1-5.2: __tostring may return anything; tostring adjusts the result to one
            // value, so a metamethod that returns nothing gives nil.
            string code =
                @"
				t = {}
				mt = {}
				a = nil
				function mt.__tostring () a = 'yup' end
				setmetatable(t, mt)
				local s = tostring(t)
				print(s, a)
				return s, a
			";

            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(code);
            return EndToEndDynValueAssert.ExpectAsync(result, DataType.Nil, "yup");
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task ToStringMetamethodMustReturnStringInLua53Plus(
            LuaCompatibilityVersion version
        )
        {
            // Lua 5.3+: __tostring MUST return a string; void/nil errors
            string code =
                @"
				t = {}
				mt = {}
				function mt.__tostring () end
				setmetatable(t, mt)
                return tostring(t)
			";

            Script script = new Script(version, CoreModulePresets.Complete);
            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
            {
                script.DoString(code);
            });

            await Assert.That(exception.Message).Contains("'__tostring' must return a string");
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task ToStringMetamethodConvertsNumberReturnInLua53Plus(
            LuaCompatibilityVersion version
        )
        {
            // Lua 5.3+ converts a numeric __tostring result to a string
            string code =
                @"
				t = {}
				mt = {}
				function mt.__tostring () return 42 end
				setmetatable(t, mt)
                local value = tostring(t)
                print(value)
                return value
			";

            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(code);
            await Assert.That(result.Type).IsEqualTo(DataType.String);
            await Assert.That(result.String).IsEqualTo("42");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        public async Task FormatPercentSUsesNullPrecisionForNonStringTostringResultInLua52(
            LuaCompatibilityVersion version
        )
        {
            string code =
                @"
                local value = setmetatable({}, { __tostring = function() return {} end })
                local short = string.format('%.2s', value)
                local full = string.format('%s', value)
                local wide = string.format('%.10s', value)
                print(short == '', full, wide)
                return short, full, wide
			";

            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(code);
            await EndToEndDynValueAssert
                .ExpectAsync(result, string.Empty, "(null)", "(null)")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task FormatPercentSUsesTostringErrorTextInLua53Plus(
            LuaCompatibilityVersion version
        )
        {
            string code =
                @"
                local value = setmetatable({}, { __tostring = function() return {} end })
                local ok, err = pcall(string.format, '%s', value)
                print(ok, err)
                return ok, err
			";

            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(code);
            await EndToEndDynValueAssert
                .ExpectAsync(result, false, "'__tostring' must return a string")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        public async Task FormatPercentSUsesNullForNonStringTostringResultInLua52(
            LuaCompatibilityVersion version
        )
        {
            string code =
                @"
                local value = setmetatable({}, { __tostring = function() return {} end })
                local ok, err = pcall(string.format, '%s', value)
                print(ok, err)
                return ok, err
			";

            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(code);
            await EndToEndDynValueAssert.ExpectAsync(result, true, "(null)").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsUntil(LuaCompatibilityVersion.Lua52)]
        public async Task ToStringMetamethodAppliesLua51To52NumberReturnRules(
            LuaCompatibilityVersion version
        )
        {
            // Lua 5.1 passes a numeric __tostring result through; Lua 5.2 converts it.
            string code =
                @"
				t = {}
				mt = {}
				function mt.__tostring () return 42 end
				setmetatable(t, mt)
                local value = tostring(t)
                print(value)
                return value
			";

            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(code);

            if (version == LuaCompatibilityVersion.Lua51)
            {
                await Assert.That(result.Type).IsEqualTo(DataType.Number);
                await Assert.That(result.Number).IsEqualTo(42);
                return;
            }

            await Assert.That(result.Type).IsEqualTo(DataType.String);
            await Assert.That(result.String).IsEqualTo("42");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ToStringMetamethodWorksWithValidString(LuaCompatibilityVersion version)
        {
            // All versions: __tostring returning a valid string works
            string code =
                @"
				t = {}
				mt = {}
				function mt.__tostring () return 'custom_tostring' end
				setmetatable(t, mt)
                return tostring(t)
			";

            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(code);
            await Assert.That(result.Type).IsEqualTo(DataType.String);
            await Assert.That(result.String).IsEqualTo("custom_tostring");
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task ToStringMetamethodRejectsNilReturnInLua53Plus(
            LuaCompatibilityVersion version
        )
        {
            // Lua 5.3+: __tostring returning nil explicitly is an error
            string code =
                @"
				t = {}
				mt = {}
				function mt.__tostring () return nil end
				setmetatable(t, mt)
                return tostring(t)
			";

            Script script = new Script(version, CoreModulePresets.Complete);
            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
            {
                script.DoString(code);
            });

            await Assert.That(exception.Message).Contains("'__tostring' must return a string");
        }

        [global::TUnit.Core.Test]
        [LuaVersionsUntil(LuaCompatibilityVersion.Lua52)]
        public async Task ToStringMetamethodAllowsNilReturnInLua51To52(
            LuaCompatibilityVersion version
        )
        {
            // Lua 5.1-5.2: __tostring returning nil is allowed
            string code =
                @"
				t = {}
				mt = {}
				function mt.__tostring () return nil end
				setmetatable(t, mt)
                return tostring(t)
			";

            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(code);
            await Assert.That(result.IsNil).IsTrue();
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task StringGSubRejectsPercentEscapes(LuaCompatibilityVersion version)
        {
            // Lua 5.2+ rejects invalid % escapes in replacement strings; Lua 5.1 treats them as literals
            string code = "string.gsub('hello world', '%w+', '%e')";

            Script script = new Script(version, CoreModulePresets.Complete);
            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
            {
                script.DoString(code);
            });

            await Assert.That(exception.Message).Contains("invalid use of '%'");
        }

        [global::TUnit.Core.Test]
        [LuaVersionsUntil(LuaCompatibilityVersion.Lua51)]
        public async Task StringGSubTreatsUnknownPercentEscapesAsLiteralInLua51(
            LuaCompatibilityVersion version
        )
        {
            // Lua 5.1 treats unknown %escapes (like %e) as literal characters
            // Lua 5.2+ rejects such escapes with "invalid use of '%' in replacement string"
            string code =
                @"
                local result, count = string.gsub('hello world', '%w+', '%e')
                return result, count
            ";

            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(code);

            await Assert.That(result.Tuple.Length).IsEqualTo(2);
            await Assert.That(result.Tuple[0].String).IsEqualTo("e e");
            await Assert.That(result.Tuple[1].Number).IsEqualTo(2);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public Task StringGSubHandlesMultilinePatterns(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            script.Globals["a"] =
                @"                  'C:\temp\test.lua:68: bad argument #1 to 'date' (invalid conversion specifier '%Ja')'
    doesn't match '^[^:]+:%d+: bad argument #1 to 'date' %(invalid conversion specifier '%%Ja'%)'";

            string lua = "return string.gsub(a, '\\n', '\\n #')";
            LuaValue result = script.DoString(lua);

            string original = script.Globals.Get("a").String;
            string expected = original.Replace("\n", "\n #", StringComparison.Ordinal);
            return EndToEndDynValueAssert.ExpectAsync(result, expected, 1);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task StringGSubAppendsCaptureForms(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                """
                local position, positionCount = string.gsub('abc', '()b', '%1')
                local embedded, embeddedCount = string.gsub('a\0bc', '%z', 'Z')
                local ordered, orderedCount = string.gsub('hello', '(h)(e)', '%0%2%1')
                local whole, wholeCount = string.gsub('abc', '%w', '%0%0')
                return position, positionCount, embedded, embeddedCount,
                    ordered, orderedCount, whole, wholeCount
                """
            );

            await Assert.That(result.Tuple.Length).IsEqualTo(8).ConfigureAwait(false);
            await Assert.That(result.Tuple[0].String).IsEqualTo("a2c").ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Number).IsEqualTo(1d).ConfigureAwait(false);
            await Assert.That(result.Tuple[2].String).IsEqualTo("aZbc").ConfigureAwait(false);
            await Assert.That(result.Tuple[3].Number).IsEqualTo(1d).ConfigureAwait(false);
            await Assert.That(result.Tuple[4].String).IsEqualTo("heehllo").ConfigureAwait(false);
            await Assert.That(result.Tuple[5].Number).IsEqualTo(1d).ConfigureAwait(false);
            await Assert.That(result.Tuple[6].String).IsEqualTo("aabbcc").ConfigureAwait(false);
            await Assert.That(result.Tuple[7].Number).IsEqualTo(3d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public Task StringGSubReplacementTablesFollowIndex(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            string code = """
                local log = {}
                local functionReplacement = setmetatable({}, {
                    __index = function(_, key)
                        log[#log + 1] = key
                        return '<' .. key .. '>'
                    end,
                })
                local indexed, indexedCount = string.gsub('abc', 'b', functionReplacement)
                local chained, chainedCount = string.gsub(
                    'abc',
                    'b',
                    setmetatable({}, { __index = { b = 'B!' } })
                )
                print(indexed, indexedCount, chained, chainedCount, table.concat(log, ','))
                return indexed, indexedCount, chained, chainedCount, table.concat(log, ',')
                """;
            LuaValue result = script.DoString(code);

            return EndToEndDynValueAssert.ExpectAsync(result, "a<b>c", 1d, "aB!c", 1d, "b");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task StringGSubReplacementIndexChainFollowsVersionLimit(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            string code = """
                local function chain(depth)
                    local t = { b = 'V' }
                    for i = 1, depth do
                        t = setmetatable({}, { __index = t })
                    end
                    return t
                end
                local shallowOk, shallowValue = pcall(string.gsub, 'b', 'b', chain(99))
                local deepOk, deepValue = pcall(string.gsub, 'b', 'b', chain(100))
                local modernOk, modernValue = pcall(string.gsub, 'b', 'b', chain(2000))
                local pastOk, pastValue = pcall(string.gsub, 'b', 'b', chain(2001))
                print(shallowOk, shallowValue)
                print(deepOk, deepValue)
                print(modernOk, modernValue)
                print(pastOk, pastValue)
                return shallowOk, shallowValue, deepOk, deepValue,
                    modernOk, modernValue, pastOk, pastValue
                """;
            LuaValue result = script.DoString(code);

            bool modernLimit = LuaVersionDefaults.Resolve(version) >= LuaCompatibilityVersion.Lua53;
            string oldLoopError = "loop in gettable";
            string modernLoopError = "'__index' chain too long; possible loop";

            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].String).IsEqualTo("V").ConfigureAwait(false);
            await Assert.That(result.Tuple[2].Boolean).IsEqualTo(modernLimit).ConfigureAwait(false);
            await Assert
                .That(result.Tuple[3].String)
                .IsEqualTo(modernLimit ? "V" : oldLoopError)
                .ConfigureAwait(false);
            await Assert.That(result.Tuple[4].Boolean).IsEqualTo(modernLimit).ConfigureAwait(false);
            await Assert
                .That(result.Tuple[5].String)
                .IsEqualTo(modernLimit ? "V" : oldLoopError)
                .ConfigureAwait(false);
            await Assert.That(result.Tuple[6].Boolean).IsFalse().ConfigureAwait(false);
            await Assert
                .That(result.Tuple[7].String)
                .IsEqualTo(modernLimit ? modernLoopError : oldLoopError)
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task StringGSubReplacementFunctionCannotYield(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            string code = """
                local co = coroutine.create(function()
                    local innerOk, innerErr = pcall(string.gsub, 'a', 'a', function()
                        coroutine.yield('Y')
                        return 'x'
                    end)
                    return innerOk, innerErr
                end)
                local resumed, innerOk, innerErr = coroutine.resume(co)
                local outerOk, outerErr = pcall(string.gsub, 'a', 'a', coroutine.yield)
                print(resumed, innerOk, tostring(innerErr):find('yield') ~= nil,
                    outerOk, tostring(outerErr):find('yield') ~= nil)
                return resumed, innerOk, innerErr, outerOk, outerErr
                """;
            LuaValue result = script.DoString(code);

            await Assert.That(result.Tuple[0].Boolean).IsTrue().ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[2].String).Contains("yield").ConfigureAwait(false);
            await Assert.That(result.Tuple[3].Boolean).IsFalse().ConfigureAwait(false);
            await Assert.That(result.Tuple[4].String).Contains("yield").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public Task StringGSubReplacementFunctionSeesCallingCoroutine(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            string code = """
                local co
                co = coroutine.create(function()
                    local running = coroutine.running()
                    local result = string.gsub('a', 'a', function()
                        return tostring(coroutine.running() == running)
                    end)
                    return result
                end)
                local ok, result = coroutine.resume(co)
                print(ok, result)
                return ok, result
                """;
            LuaValue result = script.DoString(code);

            return EndToEndDynValueAssert.ExpectAsync(result, true, "true");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public Task StringGSubReplacementValuesFollowVersionRules(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            string code = """
                local floatText, floatCount = string.gsub('x', 'x', 1 / 1)
                local multi, multiCount = string.gsub('x', 'x', function() return 'a', 'b' end)
                local falsey, falseyCount = string.gsub('x', 'x', function() return false end)
                local nested = string.gsub('a', 'a', function()
                    return (string.gsub('b', 'b', 'c'))
                end)
                local ok = pcall(string.gsub, 'x', 'x', true)
                print(floatText, floatCount, multi, multiCount, falsey, falseyCount, nested, ok)
                return floatText, floatCount, multi, multiCount, falsey, falseyCount, nested, ok
                """;
            LuaValue result = script.DoString(code);

            bool keepsFloatMarker =
                LuaVersionDefaults.Resolve(version) >= LuaCompatibilityVersion.Lua53;
            return EndToEndDynValueAssert.ExpectAsync(
                result,
                keepsFloatMarker ? "1.0" : "1",
                1d,
                "a",
                1d,
                "x",
                1d,
                "c",
                false
            );
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task StringPatternInitAndEmbeddedNulFollowVersionRules(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                """
                local function s(v)
                    return v == nil and 'nil' or tostring(v)
                end
                local emptyFirst, emptyLast = string.find('', '', 2)
                local lenFirst, lenLast = string.find('ab', '', 3)
                local pastFirst, pastLast = string.find('ab', '', 4)
                local matchPast = string.match('ab', '', 4)
                local plainFirst, plainLast = string.find('a\0b', 'a\0b', 1, true)
                local patternFirst, patternLast = string.find('a\0b', 'a\0b')
                local nulMatch = string.match('a\0b', 'a\0b')
                local graphical = string.find('a', '%g')
                local literalGraphical = string.find('g', '%g')
                local nulDotFirst, nulDotLast = string.find(
                    string.char(0) .. 'a', string.char(0) .. '.')
                local embeddedDotFirst, embeddedDotLast = string.find(
                    'a' .. string.char(0) .. 'b', 'a' .. string.char(0) .. '.')
                local okEsc, escaped = pcall(string.match, string.char(0), '%' .. string.char(0))
                local okBal, balanced = pcall(string.match,
                    string.char(0) .. 'x' .. string.char(1),
                    '%b' .. string.char(0) .. string.char(1))
                local okRange, rangeFirst, rangeLast = pcall(string.find,
                    string.char(1), '[' .. string.char(0) .. '-' .. string.char(5) .. ']')
                local okGsub, gsubbed, gsubCount = pcall(string.gsub,
                    'a' .. string.char(0) .. 'b', '%' .. string.char(0), 'X')
                return table.concat({
                    s(emptyFirst), s(emptyLast), s(lenFirst), s(lenLast),
                    s(pastFirst), s(pastLast), s(matchPast),
                    s(plainFirst), s(plainLast), s(patternFirst), s(patternLast),
                    s(nulMatch), s(graphical), s(literalGraphical),
                    s(nulDotFirst), s(nulDotLast),
                    s(embeddedDotFirst), s(embeddedDotLast),
                    okEsc and string.format('%02x', string.byte(escaped)) or 'ERR',
                    okBal and string.format('%02x%02x%02x',
                        string.byte(balanced, 1), string.byte(balanced, 2),
                        string.byte(balanced, 3)) or 'ERR',
                    okRange and (rangeFirst .. ',' .. rangeLast) or 'ERR',
                    okGsub and (string.format('%02x%02x%02x',
                        string.byte(gsubbed, 1), string.byte(gsubbed, 2),
                        string.byte(gsubbed, 3)) .. ',' .. gsubCount) or 'ERR',
                }, '|')
                """
            );

            string expected =
                LuaVersionDefaults.Resolve(version) == LuaCompatibilityVersion.Lua51
                    ? "1|0|3|2|3|2||1|3|1|3|a|nil|1|nil|nil|nil|nil|ERR|ERR|ERR|ERR"
                    : "nil|nil|3|2|nil|nil|nil|1|3|1|3|a\0b|1|1|1|2|1|3|00|007801|1,1|615862,1";
            await Assert.That(result.String).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task StringPatternCaptureErrorsFollowVersionWording(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                """
                local ok1, e1 = pcall(string.gsub, 'a', 'a', '%9')
                local ok2, e2 = pcall(string.match, 'a', '%1')
                return tostring(e1) .. '|' .. tostring(e2)
                """
            );

            LuaCompatibilityVersion resolved = LuaVersionDefaults.Resolve(version);
            string expected =
                resolved >= LuaCompatibilityVersion.Lua53
                    ? "invalid capture index %9|invalid capture index %1"
                : resolved >= LuaCompatibilityVersion.Lua52
                    ? "invalid capture index|invalid capture index %1"
                : "invalid capture index|invalid capture index";
            await Assert.That(result.String).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task StringGSubRepeatedEmptyMatchFollowsVersionRules(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                """
                local a, ac = string.gsub('a', 'a*', 'X')
                local b, bc = string.gsub('abc', 'a*', 'X')
                local c, cc = string.gsub('aaa', 'a?', 'X')
                return a, ac, b, bc, c, cc
                """
            );

            bool skipsRepeatedEmpty =
                LuaVersionDefaults.Resolve(version) >= LuaCompatibilityVersion.Lua53;
            string[] expected = skipsRepeatedEmpty
                ? new[] { "X", "1", "XbXcX", "3", "XXX", "3" }
                : new[] { "XX", "2", "XXbXcX", "4", "XXXX", "4" };

            for (int i = 0; i < expected.Length; i++)
            {
                await Assert
                    .That(result.Tuple[i].ToPrintString())
                    .IsEqualTo(expected[i])
                    .ConfigureAwait(false);
            }
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task StringGMatchRepeatedEmptyMatchFollowsVersionRules(
            LuaCompatibilityVersion version
        )
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                """
                local function collect(s, p)
                    local count = 0
                    for _ in string.gmatch(s, p) do count = count + 1 end
                    return count
                end
                return collect('a', 'a*'), collect('abc', 'a*'), collect('aaa', 'a?'),
                    collect('ab', '.*'), collect('ab', ''), collect('x1y', '(%d*)')
                """
            );

            bool skipsRepeatedEmpty =
                LuaVersionDefaults.Resolve(version) >= LuaCompatibilityVersion.Lua53;
            int[] expected = skipsRepeatedEmpty
                ? new[] { 1, 3, 3, 1, 3, 3 }
                : new[] { 2, 4, 4, 2, 3, 4 };

            for (int i = 0; i < expected.Length; i++)
            {
                await Assert
                    .That(result.Tuple[i].Number)
                    .IsEqualTo(expected[i])
                    .ConfigureAwait(false);
            }
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task StringGMatchInitPastEndYieldsNoMatches(LuaCompatibilityVersion version)
        {
            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                """
                local pastEnd = 0
                for _ in string.gmatch('ab', '', 4) do pastEnd = pastEnd + 1 end
                local atEnd = 0
                for _ in string.gmatch('ab', '', 3) do atEnd = atEnd + 1 end
                return pastEnd, atEnd
                """
            );

            await Assert.That(result.Tuple[0].Number).IsEqualTo(0d).ConfigureAwait(false);
            await Assert.That(result.Tuple[1].Number).IsEqualTo(1d).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public Task StringMatchMatchesErrorMessage(LuaCompatibilityVersion version)
        {
            string source = "test.lua:185: field 'day' missing in date table";
            string pattern = "^[^:]+:%d+: field 'day' missing in date table";
            return TestMatchAsync(version, source, pattern, expectedMatch: true);
        }

        private static async Task TestMatchAsync(
            LuaCompatibilityVersion version,
            string source,
            string pattern,
            bool expectedMatch
        )
        {
            Script script = new Script(version, CoreModules.StringLib);
            script.Globals["s"] = source;
            script.Globals["p"] = pattern;
            LuaValue result = script.DoString("return string.match(s, p)");

            await Assert.That(!result.IsNil).IsEqualTo(expectedMatch);
        }
    }
}
