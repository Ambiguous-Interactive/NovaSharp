namespace WallstopStudios.NovaSharp.Interpreter.Execution
{
    using System;
    using System.Runtime.CompilerServices;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;

    /// <summary>
    /// Helper methods that replicate Lua's integer conversion and shift semantics.
    /// </summary>
    internal static class LuaIntegerHelper
    {
        private const int IntegerBitCount = 64;

        /// <summary>
        /// Attempts to coerce a double into a Lua integer (verifying range and fractional part).
        /// </summary>
        /// <remarks>
        /// The upper bound check uses >= because (double)long.MaxValue loses precision and rounds up
        /// to 2^63, which is actually out of range. Without this, values like 2^63 would pass the
        /// range check but produce undefined behavior when cast to long.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool TryGetInteger(double number, out long value)
        {
            if (double.IsNaN(number) || double.IsInfinity(number))
            {
                value = 0;
                return false;
            }

            // Note: (double)long.MaxValue rounds up to 2^63 due to IEEE 754 precision loss.
            // We use >= for the upper bound to reject values that would overflow when cast.
            // The lower bound uses > because (double)long.MinValue is exactly representable.
            if (number < long.MinValue || number >= MaxDoubleIntegerValue)
            {
                value = 0;
                return false;
            }

            double truncated = System.Math.Truncate(number);
            if (truncated != number)
            {
                value = 0;
                return false;
            }

            value = (long)truncated;
            return true;
        }

        // 2^63 as a double - the smallest double value that cannot be represented as a long.
        // (double)long.MaxValue rounds up to this value, so we reject anything >= this threshold.
        private const double MaxDoubleIntegerValue = 9223372036854775808.0; // 2^63

        /// <summary>
        /// Coerces a LuaValue to an integer for Lua 5.3+ integer operations.
        /// </summary>
        public static bool TryGetInteger(LuaValue value, out long integer)
        {
            return TryGetInteger(value, LuaVersionDefaults.CurrentDefault, out integer);
        }

        /// <summary>
        /// Coerces a LuaValue to an integer using the supplied Lua numeral grammar for strings.
        /// </summary>
        public static bool TryGetInteger(
            LuaValue value,
            LuaCompatibilityVersion version,
            out long integer
        )
        {
            LuaValue scalar = value.ToScalar();

            if (scalar.Type == DataType.Number)
            {
                return TryGetInteger(scalar.LuaNumber, out integer);
            }

            if (
                scalar.Type == DataType.String
                && LuaNumber.TryParse(scalar.String, version, out LuaNumber parsed)
                && TryGetInteger(parsed, out integer)
            )
            {
                return true;
            }

            integer = 0;
            return false;
        }

        /// <summary>
        /// Converts a number to an integer for bitwise operations, allowing either signed zero.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool TryGetInteger(LuaNumber number, out long integer)
        {
            if (number.IsInteger)
            {
                integer = number.AsInteger;
                return true;
            }

            return TryGetInteger(number.ToDouble, out integer);
        }

        /// <summary>
        /// Creates the Lua 5.3+ integer modulo-by-zero error.
        /// </summary>
        internal static Errors.ScriptRuntimeException ModuloByZero()
        {
            return new Errors.ScriptRuntimeException("attempt to perform 'n%0'");
        }

        /// <summary>
        /// Creates the Lua 5.3+ integer floor-division-by-zero error.
        /// </summary>
        internal static Errors.ScriptRuntimeException FloorDivideByZero()
        {
            return new Errors.ScriptRuntimeException("attempt to divide by zero");
        }

        /// <summary>
        /// Computes Lua's integer modulo, including the sign adjustment toward the divisor and
        /// the <c>mininteger % -1</c> special case. The VM fast paths and
        /// <see cref="LuaNumber.Modulo(LuaNumber, LuaNumber, Compatibility.LuaCompatibilityVersion)"/>
        /// share this kernel so a reference-Lua quirk fix cannot diverge between them.
        /// </summary>
        /// <exception cref="Errors.ScriptRuntimeException">
        /// The divisor is zero, matching Lua 5.3+ integer arithmetic.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long Modulo(long dividend, long divisor)
        {
            if (divisor == 0)
            {
                throw ModuloByZero();
            }

            if (divisor == -1)
            {
                // The minimum integer divided by -1 overflows, but its remainder is zero.
                return 0;
            }

            long remainder = dividend % divisor;
            if (remainder != 0 && (remainder < 0) != (divisor < 0))
            {
                remainder += divisor;
            }

            return remainder;
        }

        /// <summary>
        /// Computes Lua's integer floor division, including the <c>mininteger // -1</c>
        /// two's-complement wrap and the adjust-toward-negative-infinity step.
        /// </summary>
        /// <exception cref="Errors.ScriptRuntimeException">
        /// The divisor is zero, matching Lua 5.3+ integer arithmetic.
        /// </exception>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long FloorDivide(long dividend, long divisor)
        {
            if (divisor == 0)
            {
                throw FloorDivideByZero();
            }

            if (dividend == long.MinValue && divisor == -1)
            {
                return long.MinValue;
            }

            long quotient = dividend / divisor;
            long remainder = dividend % divisor;
            if (remainder != 0 && (dividend < 0) != (divisor < 0))
            {
                quotient--;
            }

            return quotient;
        }

        /// <summary>
        /// Performs a Lua-style left shift, clamping large shifts to zero.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long ShiftLeft(long value, long shift)
        {
            if (shift <= -IntegerBitCount || shift >= IntegerBitCount)
            {
                return 0;
            }

            if (shift < 0)
            {
                return ShiftRight(value, -shift);
            }

            return value << (int)shift;
        }

        /// <summary>
        /// Performs a Lua-style logical right shift, clamping large shifts to zero.
        /// </summary>
        /// <remarks>
        /// Per Lua 5.3/5.4 specification (§3.4.2), right shifts are logical (unsigned),
        /// not arithmetic. Shifts by >= 64 bits always return 0.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static long ShiftRight(long value, long shift)
        {
            if (shift <= -IntegerBitCount || shift >= IntegerBitCount)
            {
                return 0;
            }

            if (shift < 0)
            {
                return ShiftLeft(value, -shift);
            }

            // Logical (unsigned) right shift per Lua spec
            return (long)((ulong)value >> (int)shift);
        }
    }
}
