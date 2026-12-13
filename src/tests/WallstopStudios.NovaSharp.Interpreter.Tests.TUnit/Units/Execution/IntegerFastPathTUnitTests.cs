namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Execution
{
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using global::TUnit.Core;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    /// <summary>
    /// Pins the integer fast paths used by arithmetic, comparisons, and numeric-for back edges.
    /// The VM reads the raw integer payload when both operands are Lua integers; these tests
    /// prove that the shortcut still applies Lua's wrapping, floor-division, and float-only
    /// profile rules.
    /// </summary>
    internal sealed class IntegerFastPathTUnitTests
    {
        [Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
        public async Task IntegerArithmeticAndLoopsMatchReference(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"local wrapAdd = math.maxinteger + 1
                local wrapSub = math.mininteger - 1
                local wrapMul = math.maxinteger * 2
                local modNegativeDivisor = 7 % -3
                local modNegativeDividend = -7 % 3
                local floorNegative = 7 // -3
                local lessNegative = -7 < 3
                local loopSum = 0
                for i = 10, 1, -2 do loopSum = loopSum + i end
                for i = 1, 10, 3 do loopSum = loopSum + i end
                local summary = tostring(wrapAdd)
                    .. ',' .. tostring(wrapSub)
                    .. ',' .. tostring(wrapMul)
                    .. ',' .. tostring(modNegativeDivisor)
                    .. ',' .. tostring(modNegativeDividend)
                    .. ',' .. tostring(floorNegative)
                    .. ',' .. tostring(lessNegative)
                    .. ',' .. tostring(loopSum)
                print(summary)
                return summary"
            );

            await Assert
                .That(result.String)
                .IsEqualTo("-9223372036854775808,9223372036854775807,-2,-2,2,-3,true,52")
                .ConfigureAwait(false);
        }

        [Test]
        [LuaVersionRange(LuaCompatibilityVersion.Lua51, LuaCompatibilityVersion.Lua52)]
        public async Task FloatOnlyProfilesKeepIntegerOperandsFloating(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue result = script.DoString(
                @"local sum = 7 + 3
                local mod = 7 % -3
                local divided = 7 / 2
                local less = -7 < 3
                local summary = tostring(sum)
                    .. ',' .. tostring(mod)
                    .. ',' .. tostring(divided)
                    .. ',' .. tostring(less)
                print(summary)
                return summary"
            );

            await Assert.That(result.String).IsEqualTo("10,-2,3.5,true").ConfigureAwait(false);
        }
    }
}
