namespace WallstopStudios.NovaSharp.Interpreter.CoreLib.StringLib
{
    using System;
    using System.Globalization;
    using System.Runtime.CompilerServices;
    using System.Text;
    using global::NovaSharp;
    using Cysharp.Text;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Utilities;

    /// <summary>
    /// Implements Lua <c>string.format</c> (§6.4). Each conversion is written straight into one
    /// pooled builder by typed C <c>printf</c> rules, without per-directive buffers or boxing.
    /// Numeric conversions and string arguments allocate nothing beyond the result string;
    /// <c>%s</c> of a non-string, and <c>%q</c> of a Lua 5.1/5.2 number, first convert the value
    /// to a temporary string.
    /// </summary>
    /// <remarks>
    /// The directive scanner and argument checks follow each version's <c>lstrlib.c</c>: Lua 5.1–5.3
    /// <c>scanformat</c>, and from Lua 5.4 <c>getformat</c> plus the per-conversion
    /// <c>checkformat</c>. Lua 5.1 and 5.2 convert floats to C integers with x86-64 truncation, and
    /// Lua 5.1 drops a formatted item's bytes from its first NUL, as its <c>strlen</c> does.
    /// </remarks>
    internal static class LuaStringFormat
    {
        private const string FunctionName = "format";

        // Lua 5.1-5.3 accept at most five flags, in any combination.
        private const string Flags = "-+ #0";

        // Lua 5.4 getformat spans the flags, nonzero digits, and '.' before the conversion.
        private const string ModernSpecCharacters = "-+#0 123456789.";
        private const int ModernMaxFormat = 32;

        private const string SignedIntegerFlags = "-+0 ";
        private const string UnsignedDecimalFlags = "-0";
        private const string UnsignedRadixFlags = "-#0";
        private const string FloatFlags = "-+#0 ";
        private const string CharacterFlags = "-";

        // Lua interns strings up to LUAI_MAXSHORTLEN (40) bytes.
        internal const int ShortStringLimit = 40;

        // Holds '%99.99f' of -1e308, the longest finite conversion.
        private const int MaxNumberLength = 512;

        private static readonly ConditionalWeakTable<
            string,
            StringPointerIdentity
        > LongStringIdentities = new();

        /// <summary>
        /// Significant digits that settle a double's decimal exponent: a double's distance from a
        /// power of ten it does not equal is far above one part in 10^40.
        /// </summary>
        private const int ExactExponentDigits = 40;
        private const double TwoPow63 = 9223372036854775808.0;
        private const double TwoPow31 = 2147483648.0;

        private struct FormatSpec
        {
            public bool leftAlign;
            public bool plusSign;
            public bool spaceSign;
            public bool alternate;
            public bool zeroPad;
            public int width;
            public int precision;
            public bool hasModifiers;
        }

        /// <summary>
        /// Formats the arguments of a <c>string.format</c> call.
        /// </summary>
        internal static LuaValue Format(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args
        )
        {
            string format = ReadFormatArgument(in executionContext, in args);
            LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                executionContext.Script.CompatibilityVersion
            );
            int top = args.Count;
            int argIndex = 0;
            Utf16ValueStringBuilder output = ZStringBuilder.Create();
            try
            {
                int position = 0;
                int length = format.Length;
                while (position < length)
                {
                    int escape = format.IndexOf('%', position);
                    if (escape < 0)
                    {
                        output.Append(format.AsSpan(position));
                        break;
                    }

                    output.Append(format.AsSpan(position, escape - position));
                    position = escape + 1;
                    if (position < length && format[position] == '%')
                    {
                        output.Append('%');
                        position++;
                        continue;
                    }

                    argIndex++;
                    if (argIndex >= top)
                    {
                        throw ScriptRuntimeException.BadArgument(
                            argIndex,
                            FunctionName,
                            "no value"
                        );
                    }

                    position = AppendConversion(
                        executionContext,
                        args,
                        argIndex,
                        format,
                        position,
                        version,
                        ref output
                    );
                }

                return LuaValue.NewString(output.ToString());
            }
            finally
            {
                output.Dispose();
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string ReadFormatArgument(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args
        )
        {
            return args.AsType(executionContext, 0, FunctionName, DataType.String).String;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int AppendConversion(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args,
            int argIndex,
            string format,
            int start,
            LuaCompatibilityVersion version,
            ref Utf16ValueStringBuilder output
        )
        {
            bool modern = version >= LuaCompatibilityVersion.Lua54;
            int conversionIndex = modern
                ? ScanModernSpec(format, start)
                : ScanLegacySpec(format, start);
            char conversion = CharAt(format, conversionIndex);
            FormatSpec spec = ParseSpec(format, start, conversionIndex);
            int next = Math.Min(conversionIndex + 1, format.Length);

            if (conversion == 's')
            {
                AppendStringConversion(
                    executionContext,
                    args,
                    argIndex,
                    format,
                    start,
                    conversionIndex,
                    spec,
                    version,
                    ref output
                );
                return next;
            }

            AppendNonStringConversion(
                in executionContext,
                in args,
                argIndex,
                format,
                start,
                conversionIndex,
                conversion,
                version,
                in spec,
                ref output
            );
            return next;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AppendNonStringConversion(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args,
            int argIndex,
            string format,
            int start,
            int conversionIndex,
            char conversion,
            LuaCompatibilityVersion version,
            in FormatSpec spec,
            ref Utf16ValueStringBuilder output
        )
        {
            bool modern = version >= LuaCompatibilityVersion.Lua54;
            switch (conversion)
            {
                case 'c':
                {
                    CheckModernSpec(modern, format, start, conversionIndex, CharacterFlags, false);
                    // Lua 5.1 casts the number to int; Lua 5.2 converts it to a 64-bit
                    // lua_Integer first, so the int keeps that integer's low 32 bits.
                    long code = version switch
                    {
                        LuaCompatibilityVersion.Lua51 => TruncateToInt32(
                            CheckNumber(executionContext, args, argIndex)
                        ),
                        LuaCompatibilityVersion.Lua52 => TruncateToInt64(
                            CheckNumber(executionContext, args, argIndex)
                        ),
                        _ => CheckInteger(executionContext, args, argIndex),
                    };
                    AppendCharacter(ref output, (char)unchecked((byte)code), spec, version);
                    return;
                }
                case 'd':
                case 'i':
                {
                    long value = CheckSignedInteger(executionContext, args, argIndex, version);
                    CheckModernSpec(
                        modern,
                        format,
                        start,
                        conversionIndex,
                        SignedIntegerFlags,
                        true
                    );
                    AppendSignedInteger(ref output, value, spec);
                    return;
                }
                case 'u':
                case 'o':
                case 'x':
                case 'X':
                {
                    ulong value = CheckUnsignedInteger(executionContext, args, argIndex, version);
                    CheckModernSpec(
                        modern,
                        format,
                        start,
                        conversionIndex,
                        conversion == 'u' ? UnsignedDecimalFlags : UnsignedRadixFlags,
                        true
                    );
                    AppendUnsignedInteger(ref output, value, conversion, spec);
                    return;
                }
                case 'a':
                case 'A':
                {
                    if (version < LuaCompatibilityVersion.Lua52)
                    {
                        throw InvalidConversion(format, start, conversionIndex, version);
                    }

                    CheckModernSpec(modern, format, start, conversionIndex, FloatFlags, true);
                    AppendFloat(
                        ref output,
                        CheckNumber(executionContext, args, argIndex),
                        conversion,
                        spec
                    );
                    return;
                }
                case 'e':
                case 'E':
                case 'f':
                case 'g':
                case 'G':
                {
                    double value = CheckNumber(executionContext, args, argIndex);
                    CheckModernSpec(modern, format, start, conversionIndex, FloatFlags, true);
                    AppendFloat(ref output, value, conversion, spec);
                    return;
                }
                case 'q':
                {
                    if (modern && spec.hasModifiers)
                    {
                        throw new ScriptRuntimeException("specifier '%q' cannot have modifiers");
                    }

                    AppendLiteral(executionContext, args, argIndex, version, ref output);
                    return;
                }
                case 'p':
                {
                    if (version < LuaCompatibilityVersion.Lua54)
                    {
                        throw InvalidConversion(format, start, conversionIndex, version);
                    }

                    CheckModernSpec(modern, format, start, conversionIndex, CharacterFlags, false);
                    AppendPointer(ref output, args[argIndex], in spec);
                    return;
                }
                default:
                {
                    throw InvalidConversion(format, start, conversionIndex, version);
                }
            }
        }

        private static char CharAt(string format, int index)
        {
            return index < format.Length ? format[index] : '\0';
        }

        private static bool IsDigit(char c)
        {
            return c is >= '0' and <= '9';
        }

        /// <summary>
        /// Mirrors Lua 5.1-5.3 <c>scanformat</c>: flags, then at most two width and two precision
        /// digits.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int ScanLegacySpec(string format, int start)
        {
            int position = start;
            while (
                position < format.Length
                && Flags.Contains(format[position], StringComparison.Ordinal)
            )
            {
                position++;
            }

            if (position - start > Flags.Length)
            {
                throw new ScriptRuntimeException("invalid format (repeated flags)");
            }

            position = SkipTwoDigits(format, position);
            if (CharAt(format, position) == '.')
            {
                position = SkipTwoDigits(format, position + 1);
            }

            if (IsDigit(CharAt(format, position)))
            {
                throw new ScriptRuntimeException("invalid format (width or precision too long)");
            }

            return position;
        }

        /// <summary>
        /// Mirrors Lua 5.4 <c>getformat</c>: the conversion follows the longest run of flags,
        /// nonzero digits, and periods. Each conversion then validates the run.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int ScanModernSpec(string format, int start)
        {
            int position = start;
            while (
                position < format.Length
                && ModernSpecCharacters.Contains(format[position], StringComparison.Ordinal)
            )
            {
                position++;
            }

            if (position - start + 1 >= ModernMaxFormat - 10)
            {
                throw new ScriptRuntimeException("invalid format (too long)");
            }

            return position;
        }

        private static int SkipTwoDigits(string format, int position)
        {
            if (IsDigit(CharAt(format, position)))
            {
                position++;
                if (IsDigit(CharAt(format, position)))
                {
                    position++;
                }
            }

            return position;
        }

        /// <summary>
        /// Mirrors Lua 5.4 <c>checkformat</c>: only the conversion's flags, a width that does not
        /// start with '0', and a precision where the conversion takes one.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void CheckModernSpec(
            bool modern,
            string format,
            int start,
            int conversionIndex,
            string allowedFlags,
            bool allowsPrecision
        )
        {
            if (!modern)
            {
                return;
            }

            int position = start;
            while (
                position < conversionIndex
                && allowedFlags.Contains(format[position], StringComparison.Ordinal)
            )
            {
                position++;
            }

            if (CharAt(format, position) != '0')
            {
                position = SkipTwoDigits(format, position);
                if (allowsPrecision && CharAt(format, position) == '.')
                {
                    position = SkipTwoDigits(format, position + 1);
                }
            }

            if (position != conversionIndex)
            {
                throw new ScriptRuntimeException(
                    ZString.Concat(
                        "invalid conversion specification: '%",
                        format.AsSpan(start, conversionIndex - start + 1).ToString(),
                        "'"
                    )
                );
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static ScriptRuntimeException InvalidConversion(
            string format,
            int start,
            int conversionIndex,
            LuaCompatibilityVersion version
        )
        {
            char conversion = CharAt(format, conversionIndex);
            if (version >= LuaCompatibilityVersion.Lua54)
            {
                // The form prints as a C string, so it ends before a NUL conversion.
                int end = conversion == '\0' ? conversionIndex : conversionIndex + 1;
                return new ScriptRuntimeException(
                    ZString.Concat(
                        "invalid conversion '%",
                        format.AsSpan(start, end - start).ToString(),
                        "' to 'format'"
                    )
                );
            }

            // The messages format the conversion with lua_pushfstring's '%c': Lua 5.1 drops a
            // NUL, 5.2 keeps every byte, and 5.3 writes a nonprintable byte as "<\code>".
            if (version == LuaCompatibilityVersion.Lua51 && conversion == '\0')
            {
                return new ScriptRuntimeException("invalid option '%' to 'format'");
            }

            if (version == LuaCompatibilityVersion.Lua53 && (conversion < ' ' || conversion > '~'))
            {
                return new ScriptRuntimeException(
                    ZString.Concat("invalid option '%<\\", (int)conversion, ">' to 'format'")
                );
            }

            return new ScriptRuntimeException(
                ZString.Concat("invalid option '%", conversion, "' to 'format'")
            );
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static FormatSpec ParseSpec(string format, int start, int conversionIndex)
        {
            FormatSpec spec = new() { precision = -1, hasModifiers = conversionIndex > start };
            int position = start;
            while (position < conversionIndex)
            {
                char c = format[position];
                if (c == '-')
                {
                    spec.leftAlign = true;
                }
                else if (c == '+')
                {
                    spec.plusSign = true;
                }
                else if (c == ' ')
                {
                    spec.spaceSign = true;
                }
                else if (c == '#')
                {
                    spec.alternate = true;
                }
                else if (c == '0')
                {
                    spec.zeroPad = true;
                }
                else
                {
                    break;
                }

                position++;
            }

            while (position < conversionIndex && IsDigit(format[position]))
            {
                spec.width = (spec.width * 10) + (format[position] - '0');
                position++;
            }

            if (position < conversionIndex && format[position] == '.')
            {
                position++;
                spec.precision = 0;
                while (position < conversionIndex && IsDigit(format[position]))
                {
                    spec.precision = (spec.precision * 10) + (format[position] - '0');
                    position++;
                }
            }

            return spec;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static double CheckNumber(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args,
            int argIndex
        )
        {
            return args.AsType(executionContext, argIndex, FunctionName, DataType.Number).Number;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static long CheckInteger(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args,
            int argIndex
        )
        {
            LuaNumber number = args.AsType(
                executionContext,
                argIndex,
                FunctionName,
                DataType.Number
            ).LuaNumber;
            LuaNumberHelpers.RequireIntegerRepresentation(number, FunctionName, argIndex + 1);
            return number.IsInteger ? number.AsInteger : (long)number.ToDouble;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static long CheckSignedInteger(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args,
            int argIndex,
            LuaCompatibilityVersion version
        )
        {
            if (version >= LuaCompatibilityVersion.Lua53)
            {
                return CheckInteger(executionContext, args, argIndex);
            }

            double number = CheckNumber(executionContext, args, argIndex);
            long value = TruncateToInt64(number);
            if (version == LuaCompatibilityVersion.Lua52)
            {
                double difference = number - value;
                if (!(difference > -1 && difference < 1))
                {
                    throw ScriptRuntimeException.BadArgument(
                        argIndex,
                        FunctionName,
                        "not a number in proper range"
                    );
                }
            }

            return value;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static ulong CheckUnsignedInteger(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args,
            int argIndex,
            LuaCompatibilityVersion version
        )
        {
            if (version >= LuaCompatibilityVersion.Lua53)
            {
                return unchecked((ulong)CheckInteger(executionContext, args, argIndex));
            }

            double number = CheckNumber(executionContext, args, argIndex);
            ulong value = TruncateToUInt64(number);
            if (version == LuaCompatibilityVersion.Lua52)
            {
                double difference = number - value;
                if (!(difference > -1 && difference < 1))
                {
                    throw ScriptRuntimeException.BadArgument(
                        argIndex,
                        FunctionName,
                        "not a non-negative number in proper range"
                    );
                }
            }

            return value;
        }

        /// <summary>
        /// Converts like x86-64 <c>cvttsd2si</c>: NaN and out-of-range values become the
        /// integer indefinite value.
        /// </summary>
        private static int TruncateToInt32(double value)
        {
            return value > -TwoPow31 - 1 && value < TwoPow31 ? (int)value : int.MinValue;
        }

        /// <summary>
        /// Converts like x86-64 <c>cvttsd2si</c>: NaN and out-of-range values become the
        /// integer indefinite value.
        /// </summary>
        private static long TruncateToInt64(double value)
        {
            return value >= -TwoPow63 && value < TwoPow63 ? (long)value : long.MinValue;
        }

        /// <summary>
        /// Converts like the x86-64 C conversion to <c>unsigned long</c>: values from 2^63 are
        /// shifted into the signed range and their top bit restored.
        /// </summary>
        private static ulong TruncateToUInt64(double value)
        {
            if (!(value >= TwoPow63))
            {
                return unchecked((ulong)TruncateToInt64(value));
            }

            return unchecked((ulong)TruncateToInt64(value - TwoPow63) ^ 0x8000000000000000UL);
        }

        private static void AppendRepeated(ref Utf16ValueStringBuilder output, char c, int count)
        {
            if (count > 0)
            {
                output.GetSpan(count).Slice(0, count).Fill(c);
                output.Advance(count);
            }
        }

        /// <summary>
        /// Appends a sign or prefix and a body, padded to the field width. Zero padding goes
        /// between the prefix and the body.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AppendField(
            ref Utf16ValueStringBuilder output,
            ReadOnlySpan<char> prefix,
            int leadingZeros,
            ReadOnlySpan<char> body,
            int width,
            bool leftAlign,
            bool zeroPad
        )
        {
            int padding = width - (prefix.Length + leadingZeros + body.Length);
            if (leftAlign)
            {
                output.Append(prefix);
                AppendRepeated(ref output, '0', leadingZeros);
                output.Append(body);
                AppendRepeated(ref output, ' ', padding);
            }
            else if (zeroPad)
            {
                output.Append(prefix);
                AppendRepeated(ref output, '0', leadingZeros + Math.Max(padding, 0));
                output.Append(body);
            }
            else
            {
                AppendRepeated(ref output, ' ', padding);
                output.Append(prefix);
                AppendRepeated(ref output, '0', leadingZeros);
                output.Append(body);
            }
        }

        private static ReadOnlySpan<char> SignPrefix(bool negative, in FormatSpec spec)
        {
            if (negative)
            {
                return "-".AsSpan();
            }

            if (spec.plusSign)
            {
                return "+".AsSpan();
            }

            return spec.spaceSign ? " ".AsSpan() : ReadOnlySpan<char>.Empty;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AppendCharacter(
            ref Utf16ValueStringBuilder output,
            char value,
            in FormatSpec spec,
            LuaCompatibilityVersion version
        )
        {
            Span<char> body = stackalloc char[1];
            body[0] = value;

            // Lua 5.1 appends each item up to its first NUL, so a NUL ends the field there.
            if (value == '\0' && version == LuaCompatibilityVersion.Lua51)
            {
                if (!spec.leftAlign)
                {
                    AppendRepeated(ref output, ' ', spec.width - 1);
                }

                return;
            }

            AppendField(
                ref output,
                ReadOnlySpan<char>.Empty,
                0,
                body,
                spec.width,
                spec.leftAlign,
                false
            );
        }

        private static int WriteDigits(ulong value, int radix, bool uppercase, Span<char> buffer)
        {
            string alphabet = uppercase ? "0123456789ABCDEF" : "0123456789abcdef";
            int position = buffer.Length;
            do
            {
                buffer[--position] = alphabet[(int)(value % (ulong)radix)];
                value /= (ulong)radix;
            } while (value != 0);

            return position;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AppendSignedInteger(
            ref Utf16ValueStringBuilder output,
            long value,
            in FormatSpec spec
        )
        {
            bool negative = value < 0;
            ulong magnitude = negative ? unchecked(0UL - (ulong)value) : (ulong)value;
            Span<char> buffer = stackalloc char[24];
            ReadOnlySpan<char> digits =
                spec.precision == 0 && magnitude == 0
                    ? ReadOnlySpan<char>.Empty
                    : buffer.Slice(WriteDigits(magnitude, 10, false, buffer));
            AppendField(
                ref output,
                SignPrefix(negative, spec),
                Math.Max(spec.precision - digits.Length, 0),
                digits,
                spec.width,
                spec.leftAlign,
                spec.zeroPad && spec.precision < 0
            );
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AppendUnsignedInteger(
            ref Utf16ValueStringBuilder output,
            ulong value,
            char conversion,
            in FormatSpec spec
        )
        {
            int radix = conversion switch
            {
                'o' => 8,
                'u' => 10,
                _ => 16,
            };
            Span<char> buffer = stackalloc char[24];
            ReadOnlySpan<char> digits =
                spec.precision == 0 && value == 0
                    ? ReadOnlySpan<char>.Empty
                    : buffer.Slice(WriteDigits(value, radix, conversion == 'X', buffer));
            int leadingZeros = Math.Max(spec.precision - digits.Length, 0);
            ReadOnlySpan<char> prefix = ReadOnlySpan<char>.Empty;
            if (spec.alternate)
            {
                if (conversion == 'o')
                {
                    // '#' raises the precision just enough to start the octal digits with 0.
                    if (leadingZeros == 0 && (digits.Length == 0 || digits[0] != '0'))
                    {
                        leadingZeros = 1;
                    }
                }
                else if (conversion != 'u' && value != 0)
                {
                    prefix = conversion == 'X' ? "0X".AsSpan() : "0x".AsSpan();
                }
            }

            AppendField(
                ref output,
                prefix,
                leadingZeros,
                digits,
                spec.width,
                spec.leftAlign,
                spec.zeroPad && spec.precision < 0
            );
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AppendFloat(
            ref Utf16ValueStringBuilder output,
            double value,
            char conversion,
            in FormatSpec spec
        )
        {
            bool uppercase = conversion is 'E' or 'G' or 'A';
            ReadOnlySpan<char> sign = SignPrefix(double.IsNegative(value), spec);
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                // C pads non-finite values with spaces even under the '0' flag.
                ReadOnlySpan<char> text = double.IsNaN(value)
                    ? (uppercase ? "NAN" : "nan").AsSpan()
                    : (uppercase ? "INF" : "inf").AsSpan();
                AppendField(ref output, sign, 0, text, spec.width, spec.leftAlign, false);
                return;
            }

            double magnitude = Math.Abs(value);
            Span<char> body = stackalloc char[MaxNumberLength];
            int length;
            switch (conversion)
            {
                case 'f':
                    length = WriteFixed(magnitude, spec, body);
                    break;
                case 'e':
                case 'E':
                    length = WriteExponential(magnitude, spec, uppercase, body);
                    break;
                case 'g':
                case 'G':
                    length = WriteGeneral(magnitude, spec, uppercase, body);
                    break;
                default:
                    length = WriteHexFloat(magnitude, spec, uppercase, body);
                    break;
            }

            ReadOnlySpan<char> written = body.Slice(0, length);
            if (conversion is 'a' or 'A' && spec.zeroPad && !spec.leftAlign)
            {
                // The '0' flag pads after the "0x" prefix.
                Span<char> prefix = stackalloc char[sign.Length + 2];
                sign.CopyTo(prefix);
                written.Slice(0, 2).CopyTo(prefix.Slice(sign.Length));
                AppendField(ref output, prefix, 0, written.Slice(2), spec.width, false, true);
                return;
            }

            AppendField(ref output, sign, 0, written, spec.width, spec.leftAlign, spec.zeroPad);
        }

        private static int WriteFixed(double magnitude, in FormatSpec spec, Span<char> body)
        {
            int precision = spec.precision < 0 ? 6 : spec.precision;
            Span<char> format = stackalloc char[3];
            int formatLength = WriteFormat('F', precision, format);
            magnitude.TryFormat(
                body,
                out int length,
                format.Slice(0, formatLength),
                CultureInfo.InvariantCulture
            );
            if (precision == 0 && spec.alternate)
            {
                body[length++] = '.';
            }

            return length;
        }

        /// <summary>
        /// Returns the decimal exponent of <paramref name="magnitude"/> before any rounding, from
        /// enough exact digits that no double can carry into the next power of ten.
        /// </summary>
        private static int UnroundedExponent(double magnitude)
        {
            Span<char> digits = stackalloc char[ExactExponentDigits];
            WriteSignificantDigits(magnitude, ExactExponentDigits - 1, digits, out int exponent);
            return exponent;
        }

        /// <summary>
        /// Writes <paramref name="magnitude"/> rounded to <paramref name="precision"/> + 1
        /// significant digits and returns the digit count and the decimal exponent.
        /// </summary>
        private static int WriteSignificantDigits(
            double magnitude,
            int precision,
            Span<char> digits,
            out int exponent
        )
        {
            Span<char> format = stackalloc char[3];
            int formatLength = WriteFormat('E', precision, format);
            Span<char> scratch = stackalloc char[MaxNumberLength];
            magnitude.TryFormat(
                scratch,
                out int length,
                format.Slice(0, formatLength),
                CultureInfo.InvariantCulture
            );

            int count = 0;
            int position = 0;
            while (scratch[position] != 'E')
            {
                if (scratch[position] != '.')
                {
                    digits[count++] = scratch[position];
                }

                position++;
            }

            bool negativeExponent = scratch[position + 1] == '-';
            int value = 0;
            for (position += 2; position < length; position++)
            {
                value = (value * 10) + (scratch[position] - '0');
            }

            exponent = negativeExponent ? -value : value;
            return count;
        }

        private static int WriteFormat(char kind, int precision, Span<char> format)
        {
            format[0] = kind;
            if (precision < 10)
            {
                format[1] = (char)('0' + precision);
                return 2;
            }

            format[1] = (char)('0' + (precision / 10));
            format[2] = (char)('0' + (precision % 10));
            return 3;
        }

        private static int WriteExponent(int exponent, bool uppercase, Span<char> body, int length)
        {
            body[length++] = uppercase ? 'E' : 'e';
            body[length++] = exponent < 0 ? '-' : '+';
            int magnitude = Math.Abs(exponent);
            if (magnitude >= 100)
            {
                body[length++] = (char)('0' + (magnitude / 100));
                magnitude %= 100;
            }

            body[length++] = (char)('0' + (magnitude / 10));
            body[length++] = (char)('0' + (magnitude % 10));
            return length;
        }

        private static int WriteExponential(
            double magnitude,
            in FormatSpec spec,
            bool uppercase,
            Span<char> body
        )
        {
            int precision = spec.precision < 0 ? 6 : spec.precision;
            Span<char> digits = stackalloc char[precision + 1];
            int count = WriteSignificantDigits(magnitude, precision, digits, out int exponent);
            int length = 0;
            body[length++] = digits[0];
            if (count > 1 || spec.alternate)
            {
                body[length++] = '.';
            }

            digits.Slice(1, count - 1).CopyTo(body.Slice(length));
            length += count - 1;
            return WriteExponent(exponent, uppercase, body, length);
        }

        /// <summary>
        /// C <c>%g</c>: precision P significant digits (6 by default, at least 1), exponential
        /// when the exponent X is below -4 or at least P, otherwise fixed with P - 1 - X
        /// decimals; trailing zeros are removed unless the '#' flag is set.
        /// </summary>
        private static int WriteGeneral(
            double magnitude,
            in FormatSpec spec,
            bool uppercase,
            Span<char> body
        )
        {
            int significant = spec.precision < 0 ? 6 : Math.Max(spec.precision, 1);
            Span<char> digits = stackalloc char[significant];
            int count = WriteSignificantDigits(
                magnitude,
                significant - 1,
                digits,
                out int exponent
            );
            if (!spec.alternate)
            {
                while (count > 1 && digits[count - 1] == '0')
                {
                    count--;
                }
            }

            int length = 0;
            if (exponent < -4 || exponent >= significant)
            {
                // Under '#', glibc keeps no fraction digits when rounding alone carries a
                // fixed-style value up to exponent P, so %#.3g of 999.9 is 1.e+03 while 1000 is
                // 1.00e+03. The C standard would keep P - 1 digits; reference Lua on Linux does not.
                if (
                    spec.alternate
                    && exponent == significant
                    && UnroundedExponent(magnitude) < exponent
                )
                {
                    count = 1;
                }

                body[length++] = digits[0];
                if (count > 1 || spec.alternate)
                {
                    body[length++] = '.';
                }

                digits.Slice(1, count - 1).CopyTo(body.Slice(length));
                length += count - 1;
                return WriteExponent(exponent, uppercase, body, length);
            }

            if (exponent < 0)
            {
                body[length++] = '0';
                body[length++] = '.';
                for (int i = -1; i > exponent; i--)
                {
                    body[length++] = '0';
                }

                digits.Slice(0, count).CopyTo(body.Slice(length));
                return length + count;
            }

            int integerDigits = exponent + 1;
            for (int i = 0; i < integerDigits; i++)
            {
                body[length++] = i < count ? digits[i] : '0';
            }

            if (count > integerDigits || spec.alternate)
            {
                body[length++] = '.';
            }

            if (count > integerDigits)
            {
                digits.Slice(integerDigits, count - integerDigits).CopyTo(body.Slice(length));
                length += count - integerDigits;
            }

            return length;
        }

        /// <summary>
        /// C <c>%a</c> as glibc writes it: normal numbers as <c>0x1.hhhp±d</c>, subnormals as
        /// <c>0x0.hhhp-1022</c>, and a precision rounds half to even, so a carry can make the
        /// leading digit 2.
        /// </summary>
        private static int WriteHexFloat(
            double magnitude,
            in FormatSpec spec,
            bool uppercase,
            Span<char> body
        )
        {
            const int FractionNibbles = 13;
            long bits = BitConverter.DoubleToInt64Bits(magnitude);
            int rawExponent = (int)((bits >> 52) & 0x7FF);
            ulong fraction = (ulong)bits & 0xFFFFFFFFFFFFFUL;
            int leading = rawExponent == 0 ? 0 : 1;
            int exponent = rawExponent != 0 ? rawExponent - 1023 : (fraction == 0 ? 0 : -1022);
            int precision = spec.precision;
            int digitCount;
            if (precision < 0)
            {
                digitCount = FractionNibbles;
                while (digitCount > 0 && ((fraction >> (52 - (4 * digitCount))) & 0xF) == 0)
                {
                    digitCount--;
                }
            }
            else if (precision < FractionNibbles)
            {
                int dropped = 52 - (4 * precision);
                ulong kept = fraction >> dropped;
                ulong remainder = fraction & ((1UL << dropped) - 1);
                ulong half = 1UL << (dropped - 1);
                ulong lastDigit = precision == 0 ? (ulong)leading : kept;
                if (remainder > half || (remainder == half && (lastDigit & 1) != 0))
                {
                    kept++;
                }

                ulong mask = (1UL << (4 * precision)) - 1;
                if (kept > mask)
                {
                    leading++;
                    kept &= mask;
                }

                fraction = kept << dropped;
                digitCount = precision;
            }
            else
            {
                digitCount = precision;
            }

            string alphabet = uppercase ? "0123456789ABCDEF" : "0123456789abcdef";
            int length = 0;
            body[length++] = '0';
            body[length++] = uppercase ? 'X' : 'x';
            body[length++] = alphabet[leading];
            if (digitCount > 0 || spec.alternate)
            {
                body[length++] = '.';
            }

            for (int i = 0; i < digitCount; i++)
            {
                body[length++] =
                    i < FractionNibbles ? alphabet[(int)((fraction >> (48 - (4 * i))) & 0xF)] : '0';
            }

            body[length++] = uppercase ? 'P' : 'p';
            body[length++] = exponent < 0 ? '-' : '+';
            Span<char> exponentDigits = stackalloc char[8];
            int first = WriteDigits((ulong)Math.Abs(exponent), 10, false, exponentDigits);
            exponentDigits.Slice(first).CopyTo(body.Slice(length));
            return length + exponentDigits.Length - first;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AppendPointer(
            ref Utf16ValueStringBuilder output,
            LuaValue value,
            in FormatSpec spec
        )
        {
            if (value.Type == DataType.String)
            {
                string stringValue = value.String;
                if (stringValue != null)
                {
                    if (Encoding.UTF8.GetByteCount(stringValue) <= ShortStringLimit)
                    {
                        AppendShortStringPointer(ref output, stringValue, in spec);
                    }
                    else
                    {
                        ulong stringId = (ulong)
                            LongStringIdentities
                                .GetValue(stringValue, static key => new StringPointerIdentity())
                                .ReferenceId;
                        AppendNumericPointer(ref output, stringId, in spec);
                    }

                    return;
                }
            }

            if (!TryGetPointerValue(value, out ulong pointer))
            {
                AppendPointerField(ref output, "(null)".AsSpan(), in spec);
                return;
            }

            AppendNumericPointer(ref output, pointer, in spec);
        }

        private static void AppendNumericPointer(
            ref Utf16ValueStringBuilder output,
            ulong pointer,
            in FormatSpec spec
        )
        {
            Span<char> digits = stackalloc char[16];
            int digitStart = WriteDigits(pointer, 16, false, digits);
            Span<char> text = stackalloc char[18];
            text[0] = '0';
            text[1] = 'x';
            digits.Slice(digitStart).CopyTo(text.Slice(2));
            AppendPointerField(ref output, text.Slice(0, digits.Length - digitStart + 2), in spec);
        }

        /// <summary>
        /// Encodes short strings injectively as lowercase hex after <c>0x0</c>, mirroring
        /// Lua's interned short-string identity without retaining the strings.
        /// </summary>
        private static void AppendShortStringPointer(
            ref Utf16ValueStringBuilder output,
            string text,
            in FormatSpec spec
        )
        {
            Span<byte> encoded = stackalloc byte[ShortStringLimit];
            int encodedLength = EncodeShortString(text, encoded);
            Span<char> pointerText = stackalloc char[3 + (ShortStringLimit * 2)];
            pointerText[0] = '0';
            pointerText[1] = 'x';
            pointerText[2] = '0';
            int length;
            if (encodedLength == 0)
            {
                // RefIdObject ids never start with '0', so the leading zero keeps
                // short-string identities disjoint from them.
                pointerText[3] = '1';
                length = 4;
            }
            else
            {
                const string HexDigits = "0123456789abcdef";
                length = 3;
                for (int i = 0; i < encodedLength; i++)
                {
                    byte value = encoded[i];
                    pointerText[length++] = HexDigits[value >> 4];
                    pointerText[length++] = HexDigits[value & 0xF];
                }
            }

            AppendPointerField(ref output, pointerText.Slice(0, length), in spec);
        }

        private static int EncodeShortString(string text, Span<byte> destination)
        {
            int position = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c < 0x80)
                {
                    destination[position++] = (byte)c;
                }
                else if (c < 0x800)
                {
                    destination[position++] = (byte)(0xC0 | (c >> 6));
                    destination[position++] = (byte)(0x80 | (c & 0x3F));
                }
                else if (
                    char.IsHighSurrogate(c)
                    && i + 1 < text.Length
                    && char.IsLowSurrogate(text[i + 1])
                )
                {
                    int codePoint = char.ConvertToUtf32(c, text[++i]);
                    destination[position++] = (byte)(0xF0 | (codePoint >> 18));
                    destination[position++] = (byte)(0x80 | ((codePoint >> 12) & 0x3F));
                    destination[position++] = (byte)(0x80 | ((codePoint >> 6) & 0x3F));
                    destination[position++] = (byte)(0x80 | (codePoint & 0x3F));
                }
                else
                {
                    // BMP scalar or lone surrogate (WTF-8), which keeps the encoding injective.
                    destination[position++] = (byte)(0xE0 | (c >> 12));
                    destination[position++] = (byte)(0x80 | ((c >> 6) & 0x3F));
                    destination[position++] = (byte)(0x80 | (c & 0x3F));
                }
            }

            return position;
        }

        private static void AppendPointerField(
            ref Utf16ValueStringBuilder output,
            ReadOnlySpan<char> text,
            in FormatSpec spec
        )
        {
            AppendField(
                ref output,
                ReadOnlySpan<char>.Empty,
                0,
                text,
                spec.width,
                spec.leftAlign,
                false
            );
        }

        /// <summary>
        /// Mirrors Lua 5.4 <c>lua_topointer</c>: only collectable values have an identity,
        /// while nil, booleans, and numbers use the null pointer path.
        /// </summary>
        private static bool TryGetPointerValue(LuaValue value, out ulong pointer)
        {
            switch (value.Type)
            {
                case DataType.Function:
                case DataType.ClrFunction:
                case DataType.Table:
                case DataType.UserData:
                case DataType.Thread:
                {
                    if (value.ReferencePayload is RefIdObject refId)
                    {
                        pointer = (ulong)refId.ReferenceId;
                        return true;
                    }

                    break;
                }
            }

            pointer = 0;
            return false;
        }

        private sealed class StringPointerIdentity : RefIdObject { }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void AppendStringConversion(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args,
            int argIndex,
            string format,
            int start,
            int conversionIndex,
            in FormatSpec spec,
            LuaCompatibilityVersion version,
            ref Utf16ValueStringBuilder output
        )
        {
            string text = ToFormatString(executionContext, args, argIndex, spec, version);
            if (version >= LuaCompatibilityVersion.Lua53)
            {
                if (!spec.hasModifiers)
                {
                    output.Append(text);
                    return;
                }

                if (text.Contains('\0', StringComparison.Ordinal))
                {
                    throw ScriptRuntimeException.BadArgument(
                        argIndex,
                        FunctionName,
                        "string contains zeros"
                    );
                }

                CheckModernSpec(
                    version >= LuaCompatibilityVersion.Lua54,
                    format,
                    start,
                    conversionIndex,
                    CharacterFlags,
                    true
                );
            }

            if (spec.precision < 0 && text.Length >= 100)
            {
                // No precision and too long to format: reference Lua keeps the whole string.
                output.Append(text);
                return;
            }

            // Lua 5.1 and 5.2 pass the string to sprintf, which stops at its first NUL.
            ReadOnlySpan<char> value = text.AsSpan();
            int nul = value.IndexOf('\0');
            if (nul >= 0)
            {
                value = value.Slice(0, nul);
            }

            if (spec.precision >= 0 && spec.precision < value.Length)
            {
                value = value.Slice(0, spec.precision);
            }

            AppendField(
                ref output,
                ReadOnlySpan<char>.Empty,
                0,
                value,
                spec.width,
                spec.leftAlign,
                false
            );
        }

        private static string ToFormatString(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args,
            int argIndex,
            in FormatSpec spec,
            LuaCompatibilityVersion version
        )
        {
            if (version < LuaCompatibilityVersion.Lua52)
            {
                return ToLegacyFormatString(in executionContext, args, argIndex, version);
            }

            LuaValue argument = LuaValue.Void;
            args.TryRawGet(argIndex, translateVoids: true, out argument);
            // Lua 5.2+ converts through luaL_tolstring, which honors __tostring. Plain strings
            // skip it unless the string metatable defines one; AsStringUsingMetaLibrary applies
            // that same check before converting.
            string converted = CallbackArguments.AsStringUsingMetaLibrary(
                executionContext,
                argument,
                FunctionName,
                out bool nullConversion
            );

            // Reference Lua 5.2 truncates its "(null)" conversion to nothing when the precision
            // is shorter than "(null)".
            if (nullConversion && spec.precision >= 0 && spec.precision < "(null)".Length)
            {
                return string.Empty;
            }

            return converted;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static string ToLegacyFormatString(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args,
            int argIndex,
            LuaCompatibilityVersion version
        )
        {
            LuaValue argument = args[argIndex];
            // Lua 5.1 takes strings and numbers only (luaL_checklstring).
            if (argument.Type == DataType.String)
            {
                return argument.String;
            }

            if (argument.Type == DataType.Number)
            {
                return argument.ToPrintString(version);
            }

            return args.AsType(executionContext, argIndex, FunctionName, DataType.String).String;
        }

        /// <summary>
        /// Appends the <c>%q</c> form: a quoted string on every version, and from Lua 5.3 also
        /// number, nil, and boolean literals (<c>addliteral</c>).
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AppendLiteral(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args,
            int argIndex,
            LuaCompatibilityVersion version,
            ref Utf16ValueStringBuilder output
        )
        {
            LuaValue argument = args[argIndex];
            if (version >= LuaCompatibilityVersion.Lua53)
            {
                switch (argument.Type)
                {
                    case DataType.String:
                        break;
                    case DataType.Number:
                        AppendNumberLiteral(argument.LuaNumber, version, ref output);
                        return;
                    case DataType.Nil:
                        output.Append("nil");
                        return;
                    case DataType.Boolean:
                        output.Append(argument.Boolean ? "true" : "false");
                        return;
                    default:
                        throw ScriptRuntimeException.BadArgument(
                            argIndex,
                            FunctionName,
                            "value has no literal form"
                        );
                }
            }

            string text = args.AsType(
                executionContext,
                argIndex,
                FunctionName,
                DataType.String
            ).String;
            AppendQuoted(text, version, ref output);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AppendNumberLiteral(
            LuaNumber number,
            LuaCompatibilityVersion version,
            ref Utf16ValueStringBuilder output
        )
        {
            if (number.IsInteger)
            {
                long value = number.AsInteger;
                if (value == long.MinValue)
                {
                    output.Append("0x8000000000000000");
                }
                else
                {
                    output.Append(value);
                }

                return;
            }

            double floatValue = number.ToDouble;
            if (version >= LuaCompatibilityVersion.Lua54)
            {
                if (double.IsPositiveInfinity(floatValue))
                {
                    output.Append("1e9999");
                    return;
                }

                if (double.IsNegativeInfinity(floatValue))
                {
                    output.Append("-1e9999");
                    return;
                }

                if (double.IsNaN(floatValue))
                {
                    output.Append("(0/0)");
                    return;
                }
            }

            FormatSpec spec = new() { precision = -1 };
            AppendFloat(ref output, floatValue, 'a', spec);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AppendQuoted(
            string text,
            LuaCompatibilityVersion version,
            ref Utf16ValueStringBuilder output
        )
        {
            bool legacy = version < LuaCompatibilityVersion.Lua52;
            output.Append('"');
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c is '"' or '\\' or '\n')
                {
                    output.Append('\\');
                    output.Append(c);
                }
                else if (legacy)
                {
                    // Lua 5.1 escapes only CR and NUL among control characters.
                    if (c == '\r')
                    {
                        output.Append("\\r");
                    }
                    else if (c == '\0')
                    {
                        output.Append("\\000");
                    }
                    else
                    {
                        output.Append(c);
                    }
                }
                else if (c < ' ' || c == '\x7f')
                {
                    // Lua 5.2+ escapes iscntrl bytes in decimal, padded to three digits when a
                    // digit follows so the escape stays unambiguous.
                    output.Append('\\');
                    bool padded = i + 1 < text.Length && IsDigit(text[i + 1]);
                    int code = c;
                    if (padded || code >= 100)
                    {
                        output.Append((char)('0' + (code / 100)));
                    }

                    if (padded || code >= 10)
                    {
                        output.Append((char)('0' + (code / 10 % 10)));
                    }

                    output.Append((char)('0' + (code % 10)));
                }
                else
                {
                    output.Append(c);
                }
            }

            output.Append('"');
        }
    }
}
