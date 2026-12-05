namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.DataTypes;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using global::NovaSharp;
using global::TUnit.Core;
using WallstopStudios.NovaSharp.Interpreter;
using WallstopStudios.NovaSharp.Interpreter.Compatibility;
using WallstopStudios.NovaSharp.Interpreter.DataTypes;
using WallstopStudios.NovaSharp.Interpreter.Modules;

/// <summary>
/// Regression coverage for the compact <see cref="LuaValue"/> numeric payload representation.
/// The value keeps the raw 64-bit number payload and its integer/float subtype in the value
/// itself so the struct stays at 24 bytes on 64-bit targets.
/// </summary>
internal sealed class LuaValueTUnitTests
{
    /// <summary>
    /// Representative integer and IEEE 754 payloads that must survive the compact storage
    /// round trip without changing subtype or any bit of the number.
    /// </summary>
    [Test]
    [MethodDataSource(nameof(GetNumericPayloadCases))]
    public async Task NumericPayloadRoundTripsWithoutLosingBitsOrSubtype(
        bool isInteger,
        long integerValue,
        long floatBits
    )
    {
        LuaNumber original = isInteger
            ? LuaNumber.FromInteger(integerValue)
            : LuaNumber.FromFloat(BitConverter.Int64BitsToDouble(floatBits));
        LuaValue value = LuaValue.NewNumber(original);

        LuaNumber roundTripped = value.LuaNumber;

        await Assert.That(roundTripped.IsInteger).IsEqualTo(isInteger).ConfigureAwait(false);
        if (isInteger)
        {
            await Assert.That(roundTripped.RawBits).IsEqualTo(integerValue).ConfigureAwait(false);
            await Assert.That(value.AsInteger()).IsEqualTo(integerValue).ConfigureAwait(false);
        }
        else
        {
            await Assert
                .That(BitConverter.DoubleToInt64Bits(roundTripped.AsFloat))
                .IsEqualTo(floatBits)
                .ConfigureAwait(false);
            await Assert.That(roundTripped.RawBits).IsEqualTo(floatBits).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Guards the A1d layout budget. A 32-bit runtime stores references in four bytes and
    /// naturally reports a smaller value, so the assertion is an upper bound.
    /// </summary>
    [Test]
    public async Task CompactValueStaysWithinTwentyFourBytesOnSixtyFourBitTargets()
    {
        await Assert.That(Unsafe.SizeOf<LuaValue>()).IsLessThanOrEqualTo(24).ConfigureAwait(false);
    }

    /// <summary>
    /// Proves integer/float subtypes and IEEE payloads survive Lua-level function and table
    /// round trips on the profiles that distinguish numeric subtypes.
    /// </summary>
    [Test]
    [LuaVersionsFrom(LuaCompatibilityVersion.Lua53)]
    public async Task LuaNumericPayloadsSurviveFunctionAndTableRoundTrips(
        LuaCompatibilityVersion version
    )
    {
        Script script = new(version, CoreModulePresets.Complete);

        LuaValue result = script.DoString(
            @"
            local values = {
                math.maxinteger,
                math.mininteger,
                0,
                -1,
                1.5,
                -0.0,
                math.huge,
                -math.huge,
            }

            local function identity(value)
                return value
            end

            for index = 1, #values do
                local original = values[index]
                local copied = identity(original)
                assert(copied == original, ""identity changed value at "" .. index)
                assert(math.type(copied) == math.type(original), ""identity changed subtype at "" .. index)

                local stored = { copied }
                assert(stored[1] == copied, ""table changed value at "" .. index)
                assert(math.type(stored[1]) == math.type(copied), ""table changed subtype at "" .. index)
            end

            assert(1 / -0.0 == -math.huge, ""negative zero"")
            local nan = 0 / 0
            assert(nan ~= nan, ""nan"")

            local function add(a, b)
                return a + b
            end

            assert(math.type(add(math.maxinteger, 0)) == ""integer"")
            assert(math.type(add(math.maxinteger, 0.0)) == ""float"")
            assert(add(math.maxinteger, -math.maxinteger) == 0)
            return ""ok""
            "
        );

        await Assert.That(result.String).IsEqualTo("ok").ConfigureAwait(false);
    }

    /// <summary>
    /// Builds a mix of integers, signed zero, infinities, NaN payloads, and extreme doubles.
    /// </summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1024:UsePropertiesWhereAppropriate",
        Justification = "TUnit MethodDataSource requires method"
    )]
    public static IEnumerable<(bool, long, long)> GetNumericPayloadCases()
    {
        foreach (
            long integer in new[]
            {
                0L,
                1L,
                -1L,
                42L,
                9_007_199_254_740_993L,
                -9_007_199_254_740_993L,
                long.MinValue,
                long.MaxValue,
            }
        )
        {
            yield return (true, integer, 0L);
        }

        foreach (
            double value in new[]
            {
                0.0,
                -0.0,
                1.5,
                -2.25,
                double.Epsilon,
                double.MaxValue,
                double.MinValue,
                double.PositiveInfinity,
                double.NegativeInfinity,
                double.NaN,
            }
        )
        {
            yield return (false, 0L, BitConverter.DoubleToInt64Bits(value));
        }

        // Explicit payloads cover NaN sign/payload preservation that ordinary NaN literals hide.
        yield return (false, 0L, 0x7FF8000000000001L);
        yield return (false, 0L, unchecked((long)0xFFF8000000000001UL));
    }
}
