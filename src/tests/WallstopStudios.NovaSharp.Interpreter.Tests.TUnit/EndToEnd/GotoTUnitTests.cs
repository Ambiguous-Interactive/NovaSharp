namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.EndToEnd
{
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.LuaFixtures;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    /// <summary>
    /// Tests for the goto statement, which was introduced in Lua 5.2.
    /// All tests target Lua 5.2+ only.
    /// </summary>
    internal sealed class GotoTUnitTests
    {
        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task GotoSimpleForwardJump(LuaCompatibilityVersion version)
        {
            string code =
                @"
                function test()
                    x = 3
                    goto skip
                    x = x + 2
                    ::skip::
                    return x
                end
                return test()
                ";

            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(code);
            await EndToEndDynValueAssert.ExpectAsync(result, 3).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task GotoSimpleBackwardJump(LuaCompatibilityVersion version)
        {
            string code =
                @"
                function test()
                    x = 5
                    ::jump::
                    if (x == 3) then return x end
                    x = 3
                    goto jump
                end
                return test()
                ";

            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(code);
            await EndToEndDynValueAssert.ExpectAsync(result, 3).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task GotoUndefinedLabelThrows(LuaCompatibilityVersion version)
        {
            string code = "goto there";
            Script script = new Script(version, CoreModulePresets.Complete);
            SyntaxErrorException exception = Assert.Throws<SyntaxErrorException>(() =>
            {
                script.DoString(code);
            });

            await Assert
                .That(exception.DecoratedMessage)
                .Contains("no visible label")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task GotoDoubleDefinedLabelThrows(LuaCompatibilityVersion version)
        {
            string code =
                @"
                ::label::
                ::label::
                ";
            Script script = new Script(version, CoreModulePresets.Complete);
            _ = Assert.Throws<SyntaxErrorException>(() => script.DoString(code));
            await Task.CompletedTask.ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionRange(LuaCompatibilityVersion.Lua52, LuaCompatibilityVersion.Lua53)]
        public async Task GotoSupportsRedeclaringInsideBlock(LuaCompatibilityVersion version)
        {
            // In Lua 5.2/5.3, labels can be shadowed in nested blocks
            string code =
                @"
                ::label::
                do
                    ::label::
                end
                ";

            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(code);
            await Task.CompletedTask.ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task GotoLabelShadowingProhibitedInLua54Plus(LuaCompatibilityVersion version)
        {
            // In Lua 5.4+, labels cannot shadow visible labels (even in nested blocks)
            // See: https://www.lua.org/manual/5.4/manual.html#8 ("Goto labels cannot shadow visible labels")
            string code =
                @"
                ::label::
                do
                    ::label::
                end
                ";

            Script script = new Script(version, CoreModulePresets.Complete);
            _ = Assert.Throws<SyntaxErrorException>(() => script.DoString(code));
            await Task.CompletedTask.ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionRange(LuaCompatibilityVersion.Lua52, LuaCompatibilityVersion.Lua53)]
        public async Task GotoRedeclaredLabelAllowsJump(LuaCompatibilityVersion version)
        {
            // In Lua 5.2/5.3, goto jumps to the innermost label when shadowed
            string code =
                @"
                ::label::
                do
                    goto label
                    do return 5 end
                    ::label::
                    return 3
                end
                ";

            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(code);
            await EndToEndDynValueAssert.ExpectAsync(result, 3).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task GotoRedeclaredLabelThrowsInLua54Plus(LuaCompatibilityVersion version)
        {
            // In Lua 5.4+, label redeclaration in inner scope is a syntax error
            string code =
                @"
                ::label::
                do
                    goto label
                    do return 5 end
                    ::label::
                    return 3
                end
                ";

            Script script = new Script(version, CoreModulePresets.Complete);
            _ = Assert.Throws<SyntaxErrorException>(() => script.DoString(code));
            await Task.CompletedTask.ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task GotoUndefinedInnerLabelThrows(LuaCompatibilityVersion version)
        {
            string code =
                @"
                goto label
                do
                    do return 5 end
                    ::label::
                    return 3
                end
                ";

            Script script = new Script(version, CoreModulePresets.Complete);
            _ = Assert.Throws<SyntaxErrorException>(() => script.DoString(code));
            await Task.CompletedTask.ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task GotoCanJumpOverLocalWhenLabelAtEndOfBlock(LuaCompatibilityVersion version)
        {
            // Per Lua 5.4 §3.5: "The scope of a local variable begins at the first statement
            // after its declaration and lasts until the last non-void statement of the
            // innermost block that includes the declaration. Void statements are labels
            // and empty statements."
            //
            // This means when a label is at the end of a block (followed only by void
            // statements), locals declared before the label are NOT in scope at the label,
            // so the goto does NOT "jump into scope".
            string code =
                @"
                goto f
                local x = 1
                ::f::
                ";

            Script script = new Script(version, CoreModulePresets.Complete);
            script.DoString(code); // Should not throw
            await Task.CompletedTask.ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task GotoCannotJumpOverLocalDeclarations(LuaCompatibilityVersion version)
        {
            // Note: Per Lua 5.4 §3.5, if the label is at the end of a block (followed only by
            // void statements like other labels or semicolons), then locals declared before
            // the label are NOT in scope at the label. This code adds a statement after the
            // label to ensure the label is NOT at the end of the block.
            string code =
                @"
                goto f
                local x
                ::f::
                print(x)
                ";

            Script script = new Script(version, CoreModulePresets.Complete);
            _ = Assert.Throws<SyntaxErrorException>(() => script.DoString(code));
            await Task.CompletedTask.ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task GotoJumpOutOfBlocksReturnsValue(LuaCompatibilityVersion version)
        {
            string code =
                @"
                local u = 4
                do
                    local x = 5
                    do
                        local y = 6
                        do
                            local z = 7
                        end
                        goto out
                    end
                end
                do return 5 end
                ::out::
                return 3
                ";

            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(code);
            await EndToEndDynValueAssert.ExpectAsync(result, 3).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task GotoJumpOutOfScopesPreservesVariables(LuaCompatibilityVersion version)
        {
            string code =
                @"
                local u = 4
                do
                    local x = 5
                    do
                        local y = 6
                        do
                            goto out
                            local z = 7
                        end
                    end
                end
                ::out::
                do
                    local a
                    local b = 55
                    if (a == nil) then
                        b = b + 12
                    end
                    return b
                end
                ";

            Script script = new Script(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(code);
            await EndToEndDynValueAssert.ExpectAsync(result, 67).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task LabelsAtTheEndOfABlockAreOutsideItsLocals(LuaCompatibilityVersion version)
        {
            // A label followed only by void statements up to `end`, `else`, `elseif`, or the end
            // of the chunk is outside the scope of the block's locals (Lua 5.4 §3.5), so the
            // `goto continue` idiom may jump past them. The expected summary is reference output.
            Script script = new(version, CoreModulePresets.Complete);
            string summary = script
                .DoString(
                    @"
local out = {}
local i = 0
while i < 2 do
  i = i + 1
  if i == 1 then goto continue end
  local x = i
  out[#out + 1] = 'while' .. x
  ::continue::
end
for j = 1, 3 do
  if j == 2 then goto skip end
  local y = j * 10
  out[#out + 1] = 'for' .. y
  ::skip::
end
for _, k in ipairs({ 'p', 'q' }) do
  if k == 'p' then goto next_item end
  local z = k
  out[#out + 1] = 'in' .. z
  ::next_item::
end
local n = 0
repeat
  n = n + 1
  do
    if n == 1 then goto inner end
    local w = n
    out[#out + 1] = 'do' .. w
    ::inner::
  end
until n >= 2
if n > 0 then
  if n > 1 then goto then_end end
  local t = n
  out[#out + 1] = 'then' .. t
  ::then_end::
else
  out[#out + 1] = 'else'
end
do
  if n > 1 then goto voids end
  local v = n
  out[#out + 1] = 'void' .. v
  ::voids:: ;
  ::more:: ; ;
end
local function body(flag)
  if flag then goto done end
  local b = 'body'
  out[#out + 1] = b
  ::done::
end
body(true)
body(false)
local chunk = load('goto fin local m = 1 print(m) ::fin::')
out[#out + 1] = 'chunk' .. tostring(chunk ~= nil)
local summary = table.concat(out, ' ')
print(summary)
return summary
"
                )
                .String;

            await Assert
                .That(summary)
                .IsEqualTo("while2 for10 for30 inq do2 body chunktrue")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task JumpsIntoALocalScopeNameTheFirstLocalEntered(
            LuaCompatibilityVersion version
        )
        {
            // A label before `until`, or followed by a statement, stays in the scope of earlier
            // locals even when a later label ends the block. Lua 5.5 drops "local" from the
            // message. The script compares only the message, because #334 tracks NovaSharp's
            // error positions.
            Script script = new(version, CoreModulePresets.Complete);
            string summary = script
                .DoString(
                    @"
local function compile(source)
  local chunk, err = load(source)
  if chunk then return 'ok' end
  return string.match(err, [[<goto .-'[^']*']])
end
local out = {
  compile('local i = 0 repeat i = i + 1 if i == 1 then goto cont end local x = i ::cont:: until i >= 2'),
  compile('do goto a local x = 1 ::a:: print(x) ::b:: end'),
  compile('do goto a local first = 1 local second = 2 ::a:: print(first, second) end'),
  compile('do do goto a end local x = 1 ::a:: print(x) end'),
  compile('do goto a local c = 1 ::a:: ; ::b:: return c end'),
}
local summary = table.concat(out, ' | ')
print(summary)
return summary
"
                )
                .String;

            string scope =
                LuaVersionDefaults.Resolve(version) >= LuaCompatibilityVersion.Lua55
                    ? "scope of"
                    : "scope of local";
            string expected =
                $"<goto cont> at line 1 jumps into the {scope} 'x'"
                + $" | <goto a> at line 1 jumps into the {scope} 'x'"
                + $" | <goto a> at line 1 jumps into the {scope} 'first'"
                + $" | <goto a> at line 1 jumps into the {scope} 'x'"
                + $" | <goto a> at line 1 jumps into the {scope} 'c'";
            await Assert.That(summary).IsEqualTo(expected).ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public async Task JumpsToAnEndLabelCloseOnlyTheLocalsTheyPassed(
            LuaCompatibilityVersion version
        )
        {
            // A to-be-closed local the jump skips is never initialized, so the block's exit must
            // not close it, nor a stale value left in its slot by an earlier iteration or block.
            Script script = new(version, CoreModulePresets.Complete);
            string summary = script
                .DoString(
                    @"
local log = {}
local function closer(name)
  return setmetatable({}, { __close = function() log[#log + 1] = name end })
end
for i = 1, 3 do
  if i == 2 then goto continue end
  local c <close> = closer('loop' .. i)
  log[#log + 1] = 'body' .. i
  ::continue::
end
do local a <close> = closer('a') end
do
  if #log > 0 then goto skip end
  local b <close> = closer('b')
  log[#log + 1] = 'unreached'
  ::skip::
end
do
  local outer <close> = closer('outer')
  do
    local inner <close> = closer('inner')
    if inner then goto finish end
  end
  local after <close> = closer('after')
  log[#log + 1] = 'unreached'
  ::finish::
end
local summary = table.concat(log, ' ')
print(summary)
return summary
"
                )
                .String;

            await Assert
                .That(summary)
                .IsEqualTo("body1 loop1 body3 loop3 a inner outer")
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public void LabelInBlockWithoutLocalsKeepsEnclosingLocals(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaFixtureHelper.ForCallingTest<GotoTUnitTests>().RunFixture(script);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public void BackwardGotoCreatesFreshLocals(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaFixtureHelper.ForCallingTest<GotoTUnitTests>().RunFixture(script);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua54)]
        public void BackwardGotoClosesToBeClosedLocals(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaFixtureHelper.ForCallingTest<GotoTUnitTests>().RunFixture(script);
        }
    }
}
