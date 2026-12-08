//
// This part taken from KopiLua - https://github.com/NLua/KopiLua
//
// =========================================================================================================
//
// Kopi Lua License
// ----------------
// MIT License for KopiLua
// Copyright (c) 2012 LoDC
// Permission is hereby granted, free of charge, to any person obtaining a copy of this software and
// associated documentation files (the "Software"), to deal in the Software without restriction,
// including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense,
// and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so,
// subject to the following conditions:
// The above copyright notice and this permission notice shall be included in all copies or substantial
// portions of the Software.
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT
// LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT.
// IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY,
// WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE
// SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
// ===============================================================================
// Lua License
// -----------
// Lua is licensed under the terms of the MIT license reproduced below.
// This means that Lua is free software and can be used for both academic
// and commercial purposes at absolutely no cost.
// For details and rationale, see http://www.lua.org/license.html .
// ===============================================================================
// Copyright (C) 1994-2008 Lua.org, PUC-Rio.
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// The above copyright notice and this permission notice shall be included in
// all copies or substantial portions of the Software.
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
// THE SOFTWARE.

namespace WallstopStudios.NovaSharp.Interpreter.LuaPort.LuaStateInterop
{
    using System;
    using System.Globalization;
    using Cysharp.Text;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;

    internal static class Tools
    {
        /// <summary>
        /// Determines whether the specified value is of numeric type.
        /// </summary>
        /// <param name="o">The object to check.</param>
        /// <returns>
        /// 	<c>true</c> if o is a numeric type; otherwise, <c>false</c>.
        /// </returns>
        private static bool IsNumericZero(object value)
        {
            return value switch
            {
                sbyte v => v == 0,
                short v => v == 0,
                int v => v == 0,
                long v => v == 0,
                byte v => v == 0,
                ushort v => v == 0,
                uint v => v == 0,
                ulong v => v == 0,
                float v => v == 0,
                double v => v == 0,
                decimal v => v == 0,
                _ => false,
            };
        }

        public static bool IsNumericType(object o)
        {
            return (
                o is byte
                || o is sbyte
                || o is short
                || o is ushort
                || o is int
                || o is uint
                || o is long
                || o is ulong
                || o is float
                || o is double
                || o is decimal
            );
        }

        /// <summary>
        /// Determines whether the specified value is positive.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <param name="zeroIsPositive">if set to <c>true</c> treats 0 as positive.</param>
        /// <returns>
        /// 	<c>true</c> if the specified value is positive; otherwise, <c>false</c>.
        /// </returns>
        public static bool IsPositive(object value, bool zeroIsPositive)
        {
            Type t = value.GetType();

            if (t == typeof(sbyte))
            {
                return (zeroIsPositive ? (sbyte)value >= 0 : (sbyte)value > 0);
            }

            if (t == typeof(short))
            {
                return (zeroIsPositive ? (short)value >= 0 : (short)value > 0);
            }

            if (t == typeof(int))
            {
                return (zeroIsPositive ? (int)value >= 0 : (int)value > 0);
            }

            if (t == typeof(long))
            {
                return (zeroIsPositive ? (long)value >= 0 : (long)value > 0);
            }

            if (t == typeof(byte))
            {
                return (zeroIsPositive ? true : (byte)value > 0);
            }

            if (t == typeof(ushort))
            {
                return (zeroIsPositive ? true : (ushort)value > 0);
            }

            if (t == typeof(uint))
            {
                return (zeroIsPositive ? true : (uint)value > 0);
            }

            if (t == typeof(ulong))
            {
                return (zeroIsPositive ? true : (ulong)value > 0);
            }

            if (t == typeof(float))
            {
                return (zeroIsPositive ? (float)value >= 0 : (float)value > 0);
            }

            if (t == typeof(double))
            {
                return (zeroIsPositive ? (double)value >= 0 : (double)value > 0);
            }

            if (t == typeof(decimal))
            {
                return (zeroIsPositive ? (decimal)value >= 0 : (decimal)value > 0);
            }

            if (t == typeof(char))
            {
                return (zeroIsPositive ? true : (char)value != '\0');
            }

            return zeroIsPositive;
        }

        /// <summary>
        /// Converts the specified values boxed type to its corresponding unsigned
        /// type.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>A boxed numeric object whose type is unsigned.</returns>
        public static object ToUnsigned(object value)
        {
            Type t = value.GetType();

            if (t == typeof(sbyte))
            {
                return (byte)((sbyte)value);
            }

            if (t == typeof(short))
            {
                return (ushort)((short)value);
            }

            if (t == typeof(int))
            {
                return (uint)((int)value);
            }

            if (t == typeof(long))
            {
                return (ulong)((long)value);
            }

            if (t == typeof(byte))
            {
                return value;
            }

            if (t == typeof(ushort))
            {
                return value;
            }

            if (t == typeof(uint))
            {
                return value;
            }

            if (t == typeof(ulong))
            {
                return value;
            }

            if (t == typeof(float))
            {
                return (uint)((float)value);
            }

            if (t == typeof(double))
            {
                return (ulong)((double)value);
            }

            if (t == typeof(decimal))
            {
                return (ulong)((decimal)value);
            }

            return null;
        }

        /// <summary>
        /// Converts the specified values boxed type to its corresponding integer
        /// type.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <param name="round">if set to <c>true</c> [round].</param>
        /// <returns>
        /// A boxed numeric object whose type is an integer type.
        /// </returns>
        public static object ToInteger(object value, bool round)
        {
            Type t = value.GetType();

            if (t == typeof(sbyte))
            {
                return value;
            }

            if (t == typeof(short))
            {
                return value;
            }

            if (t == typeof(int))
            {
                return value;
            }

            if (t == typeof(long))
            {
                return value;
            }

            if (t == typeof(byte))
            {
                return value;
            }

            if (t == typeof(ushort))
            {
                return value;
            }

            if (t == typeof(uint))
            {
                return value;
            }

            if (t == typeof(ulong))
            {
                return value;
            }

            if (t == typeof(float))
            {
                return (round ? (int)Math.Round((float)value) : (int)((float)value));
            }

            if (t == typeof(double))
            {
                return (round ? (long)Math.Round((double)value) : (long)((double)value));
            }

            if (t == typeof(decimal))
            {
                return (round ? Math.Round((decimal)value) : (decimal)value);
            }

            return null;
        }

        public static long UnboxToLong(object value, bool round)
        {
            Type t = value.GetType();

            if (t == typeof(sbyte))
            {
                return (long)((sbyte)value);
            }

            if (t == typeof(short))
            {
                return (long)((short)value);
            }

            if (t == typeof(int))
            {
                return (long)((int)value);
            }

            if (t == typeof(long))
            {
                return (long)value;
            }

            if (t == typeof(byte))
            {
                return (long)((byte)value);
            }

            if (t == typeof(ushort))
            {
                return (long)((ushort)value);
            }

            if (t == typeof(uint))
            {
                return (long)((uint)value);
            }

            if (t == typeof(ulong))
            {
                return (long)((ulong)value);
            }

            if (t == typeof(float))
            {
                return (round ? (long)Math.Round((float)value) : (long)((float)value));
            }

            if (t == typeof(double))
            {
                return (round ? (long)Math.Round((double)value) : (long)((double)value));
            }

            if (t == typeof(decimal))
            {
                return (round ? (long)Math.Round((decimal)value) : (long)((decimal)value));
            }

            return 0;
        }

        /// <summary>
        /// One printf directive, <c>%[n$][flags][width][.precision][h|l]specifier</c>, located
        /// in a format string by <see cref="TryScanFormatDirective"/>.
        /// </summary>
        private readonly struct FormatDirective
        {
            internal FormatDirective(
                int index,
                int length,
                int positionalStart,
                int positionalLength,
                int flagsStart,
                int flagsLength,
                int widthStart,
                int widthLength,
                int precisionStart,
                int precisionLength,
                char lengthIndicator,
                char specifier
            )
            {
                Index = index;
                Length = length;
                PositionalStart = positionalStart;
                PositionalLength = positionalLength;
                FlagsStart = flagsStart;
                FlagsLength = flagsLength;
                WidthStart = widthStart;
                WidthLength = widthLength;
                PrecisionStart = precisionStart;
                PrecisionLength = precisionLength;
                LengthIndicator = lengthIndicator;
                Specifier = specifier;
            }

            internal int Index { get; }

            internal int Length { get; }

            /// <summary>Gets where the <c>n$</c> digits start, or -1 without a positional prefix.</summary>
            internal int PositionalStart { get; }

            internal int PositionalLength { get; }

            internal int FlagsStart { get; }

            internal int FlagsLength { get; }

            internal int WidthStart { get; }

            internal int WidthLength { get; }

            /// <summary>Gets where the precision digits start, or -1 without a <c>.</c>.</summary>
            internal int PrecisionStart { get; }

            internal int PrecisionLength { get; }

            internal char LengthIndicator { get; }

            internal char Specifier { get; }
        }

        /// <summary>
        /// Finds the first directive at or after <paramref name="start"/>. Every part before the
        /// specifier is optional and greedy, and none can contain a specifier character, so the
        /// first <c>%</c> that a specifier completes is the match.
        /// </summary>
        private static bool TryScanFormatDirective(
            string format,
            int start,
            out FormatDirective directive
        )
        {
            for (int index = format.IndexOf('%', start); index >= 0; )
            {
                int pos = index + 1;

                int positionalStart = -1;
                int positionalLength = 0;
                int digitsEnd = SkipDigits(format, pos);
                if (digitsEnd < format.Length && format[digitsEnd] == '$')
                {
                    positionalStart = pos;
                    positionalLength = digitsEnd - pos;
                    pos = digitsEnd + 1;
                }

                int flagsStart = pos;
                while (pos < format.Length && IsFormatFlag(format[pos]))
                {
                    pos++;
                }

                int flagsLength = pos - flagsStart;
                int widthStart = pos;
                pos = SkipDigits(format, pos);
                int widthLength = pos - widthStart;

                int precisionStart = -1;
                int precisionLength = 0;
                if (pos < format.Length && format[pos] == '.')
                {
                    precisionStart = pos + 1;
                    pos = SkipDigits(format, precisionStart);
                    precisionLength = pos - precisionStart;
                }

                char lengthIndicator = '\0';
                if (pos < format.Length && (format[pos] == 'h' || format[pos] == 'l'))
                {
                    lengthIndicator = format[pos];
                    pos++;
                }

                if (pos < format.Length && IsFormatSpecifier(format[pos]))
                {
                    directive = new FormatDirective(
                        index,
                        pos + 1 - index,
                        positionalStart,
                        positionalLength,
                        flagsStart,
                        flagsLength,
                        widthStart,
                        widthLength,
                        precisionStart,
                        precisionLength,
                        lengthIndicator,
                        format[pos]
                    );
                    return true;
                }

                index = index + 1 < format.Length ? format.IndexOf('%', index + 1) : -1;
            }

            directive = default;
            return false;
        }

        private static bool IsFormatFlag(char c)
        {
            return c is '\'' or '#' or '0' or '-' or '+' or ' ';
        }

        private static bool IsFormatSpecifier(char c)
        {
            return c
                is 'd'
                    or 'i'
                    or 'o'
                    or 'x'
                    or 'X'
                    or 'u'
                    or 'c'
                    or 's'
                    or 'f'
                    or 'e'
                    or 'E'
                    or 'g'
                    or 'G'
                    or 'p'
                    or 'n'
                    or '%';
        }

        private static int SkipDigits(string text, int pos)
        {
            while (pos < text.Length && text[pos] >= '0' && text[pos] <= '9')
            {
                pos++;
            }

            return pos;
        }

        public static string StringFormat(string format, object parameter)
        {
            return StringFormatCore(format, parameter, null, true);
        }

        public static string StringFormat(string format, params object[] parameters)
        {
            return StringFormatCore(format, null, parameters, false);
        }

        private static string StringFormatCore(
            string format,
            object singleParameter,
            object[] parameters,
            bool useSingleParameter
        )
        {
            using Utf16ValueStringBuilder f = ZStringBuilder.Create();
            int scanned = 0;
            string w = String.Empty;
            int defaultParamIx = 0;
            int paramIx;
            object o = null;

            bool flagLeft2Right = false;
            bool flagAlternate = false;
            bool flagPositiveSign = false;
            bool flagPositiveSpace = false;
            bool flagZeroPadding = false;
            bool flagGroupThousands = false;

            int fieldLength = 0;
            int fieldPrecision = 0;
            char shortLongIndicator = '\0';
            char formatSpecifier = '\0';
            char paddingCharacter = ' ';

            // Copy the text between directives and append each directive's replacement; the
            // scan resumes after the directive, so a replacement is never rescanned.
            while (TryScanFormatDirective(format, scanned, out FormatDirective m))
            {
                f.Append(format.AsSpan(scanned, m.Index - scanned));
                int outputIndex = f.Length;

                paramIx = defaultParamIx;
                if (m.PositionalStart >= 0)
                {
                    paramIx =
                        int.Parse(
                            format.AsSpan(m.PositionalStart, m.PositionalLength),
                            NumberStyles.Integer,
                            CultureInfo.InvariantCulture
                        ) - 1;
                }

                // extract format flags
                flagAlternate = false;
                flagLeft2Right = false;
                flagPositiveSign = false;
                flagPositiveSpace = false;
                flagZeroPadding = false;
                flagGroupThousands = false;
                if (m.FlagsLength > 0)
                {
                    ReadOnlySpan<char> flags = format.AsSpan(m.FlagsStart, m.FlagsLength);

                    flagAlternate = ContainsCharOrdinal(flags, '#');
                    flagLeft2Right = ContainsCharOrdinal(flags, '-');
                    flagPositiveSign = ContainsCharOrdinal(flags, '+');
                    flagPositiveSpace = ContainsCharOrdinal(flags, ' ');
                    flagGroupThousands = ContainsCharOrdinal(flags, '\'');
                    flagZeroPadding = ContainsCharOrdinal(flags, '0');

                    // positive + indicator overrides a
                    // positive space character
                    if (flagPositiveSign && flagPositiveSpace)
                    {
                        flagPositiveSpace = false;
                    }
                }

                // extract field length and
                // padding character
                paddingCharacter = ' ';
                fieldLength = int.MinValue;
                if (m.WidthLength > 0)
                {
                    fieldLength = int.Parse(
                        format.AsSpan(m.WidthStart, m.WidthLength),
                        NumberStyles.Integer,
                        CultureInfo.InvariantCulture
                    );
                    flagZeroPadding |= format[m.WidthStart] == '0';
                }

                if (flagZeroPadding)
                {
                    paddingCharacter = '0';
                }

                // left2right alignment overrides zero padding
                if (flagLeft2Right && flagZeroPadding)
                {
                    flagZeroPadding = false;
                    paddingCharacter = ' ';
                }

                // extract field precision ('%.g' means precision zero)
                bool hasExplicitPrecision = m.PrecisionStart >= 0;
                fieldPrecision = int.MinValue;
                if (hasExplicitPrecision)
                {
                    fieldPrecision =
                        m.PrecisionLength > 0
                            ? int.Parse(
                                format.AsSpan(m.PrecisionStart, m.PrecisionLength),
                                NumberStyles.Integer,
                                CultureInfo.InvariantCulture
                            )
                            : 0;
                }

                int integerPrecision = hasExplicitPrecision ? fieldPrecision : int.MinValue;

                // extract short / long indicator
                shortLongIndicator = m.LengthIndicator;

                // extract format
                formatSpecifier = m.Specifier;

                // default precision is 6 digits if none is specified except
                if (
                    fieldPrecision == int.MinValue
                    && formatSpecifier != 's'
                    && formatSpecifier != 'c'
                    && char.ToUpperInvariant(formatSpecifier) != 'X'
                    && formatSpecifier != 'o'
                )
                {
                    fieldPrecision = 6;
                }

                // C treats a zero precision as one significant digit for %g/%G.
                if (fieldPrecision == 0 && formatSpecifier is 'g' or 'G')
                {
                    fieldPrecision = 1;
                }

                // get next value parameter and convert value parameter depending on short / long indicator
                if (useSingleParameter)
                {
                    o = paramIx == 0 ? singleParameter : null;
                }
                else if (parameters == null || paramIx >= parameters.Length)
                {
                    o = null;
                }
                else
                {
                    o = parameters[paramIx];
                }

                if (o != null)
                {
                    if (shortLongIndicator == 'h')
                    {
                        if (o is int i)
                        {
                            o = (short)i;
                        }
                        else if (o is long l)
                        {
                            o = (short)l;
                        }
                        else if (o is uint u)
                        {
                            o = (ushort)u;
                        }
                        else if (o is ulong @ulong)
                        {
                            o = (ushort)@ulong;
                        }
                    }
                    else if (shortLongIndicator == 'l')
                    {
                        if (o is short s)
                        {
                            o = (long)s;
                        }
                        else if (o is int i)
                        {
                            o = (long)i;
                        }
                        else if (o is ushort @ushort)
                        {
                            o = (ulong)@ushort;
                        }
                        else if (o is uint u)
                        {
                            o = (ulong)u;
                        }
                    }
                }

                // convert value parameters to a string depending on the formatSpecifier
                w = String.Empty;
                // An explicit integer precision disables zero padding in C printf.
                char integerPadding = integerPrecision != int.MinValue ? ' ' : paddingCharacter;
                switch (formatSpecifier)
                {
                    case '%': // % character
                        w = "%";
                        break;
                    case 'd': // integer
                        w = FormatNumber(
                            (flagGroupThousands ? "n" : "d"),
                            flagAlternate,
                            fieldLength,
                            integerPrecision,
                            flagLeft2Right,
                            flagPositiveSign,
                            flagPositiveSpace,
                            integerPadding,
                            o
                        );
                        defaultParamIx++;
                        break;
                    case 'i': // integer
                        goto case 'd';
                    case 'o': // octal integer - no leading zero
                        w = FormatOct(
                            "o",
                            flagAlternate,
                            fieldLength,
                            integerPrecision,
                            flagLeft2Right,
                            integerPadding,
                            o
                        );
                        defaultParamIx++;
                        break;
                    case 'x': // hex integer - no leading zero
                        w = FormatHex(
                            "x",
                            flagAlternate,
                            fieldLength,
                            integerPrecision,
                            flagLeft2Right,
                            integerPadding,
                            o
                        );
                        defaultParamIx++;
                        break;
                    case 'X': // same as x but with capital hex characters
                        w = FormatHex(
                            "X",
                            flagAlternate,
                            fieldLength,
                            integerPrecision,
                            flagLeft2Right,
                            integerPadding,
                            o
                        );
                        defaultParamIx++;
                        break;
                    case 'u': // unsigned integer
                        w = FormatNumber(
                            (flagGroupThousands ? "n" : "d"),
                            flagAlternate,
                            fieldLength,
                            integerPrecision,
                            flagLeft2Right,
                            false,
                            false,
                            integerPadding,
                            ToUnsigned(o)
                        );
                        defaultParamIx++;
                        break;
                    case 'c': // character
                        if (IsNumericType(o))
                        {
                            w = Convert.ToChar(o, CultureInfo.InvariantCulture).ToString();
                        }
                        else if (o is char c)
                        {
                            w = c.ToString();
                        }
                        else if (o is string s && s.Length > 0)
                        {
                            w = s[0].ToString();
                        }

                        if (fieldLength != int.MinValue)
                        {
                            w = flagLeft2Right
                                ? w.PadRight(fieldLength, ' ')
                                : w.PadLeft(fieldLength, ' ');
                        }

                        defaultParamIx++;
                        break;
                    case 's': // string
                        //string t = "{0" + ( fieldLength != int.MinValue ? "," + ( flagLeft2Right ? "-" : String.Empty ) + fieldLength.ToString() : String.Empty ) + ":s}";
                        w = o.ToString();
                        if (fieldPrecision >= 0 && fieldPrecision < w.Length)
                        {
                            w = w.Substring(0, fieldPrecision);
                        }

                        if (fieldLength != int.MinValue)
                        {
                            if (flagLeft2Right)
                            {
                                w = w.PadRight(fieldLength, paddingCharacter);
                            }
                            else
                            {
                                w = w.PadLeft(fieldLength, paddingCharacter);
                            }
                        }

                        defaultParamIx++;
                        break;
                    case 'f': // double
                        w = FormatNumber(
                            (flagGroupThousands ? "n" : "f"),
                            flagAlternate,
                            fieldLength,
                            fieldPrecision,
                            flagLeft2Right,
                            flagPositiveSign,
                            flagPositiveSpace,
                            paddingCharacter,
                            o
                        );
                        defaultParamIx++;
                        break;
                    case 'e': // double / exponent
                        w = FormatNumber(
                            "e",
                            flagAlternate,
                            fieldLength,
                            fieldPrecision,
                            flagLeft2Right,
                            flagPositiveSign,
                            flagPositiveSpace,
                            paddingCharacter,
                            o
                        );
                        defaultParamIx++;
                        break;
                    case 'E': // double / exponent
                        w = FormatNumber(
                            "E",
                            flagAlternate,
                            fieldLength,
                            fieldPrecision,
                            flagLeft2Right,
                            flagPositiveSign,
                            flagPositiveSpace,
                            paddingCharacter,
                            o
                        );
                        defaultParamIx++;
                        break;
                    case 'g': // double / exponent
                        w = FormatNumber(
                            "g",
                            flagAlternate,
                            fieldLength,
                            fieldPrecision,
                            flagLeft2Right,
                            flagPositiveSign,
                            flagPositiveSpace,
                            paddingCharacter,
                            o
                        );
                        defaultParamIx++;
                        break;
                    case 'G': // double / exponent
                        w = FormatNumber(
                            "G",
                            flagAlternate,
                            fieldLength,
                            fieldPrecision,
                            flagLeft2Right,
                            flagPositiveSign,
                            flagPositiveSpace,
                            paddingCharacter,
                            o
                        );
                        defaultParamIx++;
                        break;
                    case 'p': // pointer
                        if (o is IntPtr nint)
#if PCL || ENABLE_DOTNET
                            w = ((IntPtr)o).ToString();
#else
                        {
                            w = "0x" + ((IntPtr)o).ToString("x");
                        }
#endif
                        defaultParamIx++;
                        break;
                    case 'n': // number of characters so far
                        w = FormatNumber(
                            "d",
                            flagAlternate,
                            fieldLength,
                            int.MinValue,
                            flagLeft2Right,
                            flagPositiveSign,
                            flagPositiveSpace,
                            paddingCharacter,
                            outputIndex
                        );
                        break;
                    default:
                        w = String.Empty;
                        defaultParamIx++;
                        break;
                }

                f.Append(w);
                scanned = m.Index + m.Length;
            }

            f.Append(format.AsSpan(scanned));
            return f.ToString();
        }

        private static bool ContainsCharOrdinal(ReadOnlySpan<char> text, char value)
        {
            return text.IndexOf(value) >= 0;
        }

        private static string FormatOct(
            string nativeFormat,
            bool alternate,
            int fieldLength,
            int fieldPrecision,
            bool left2Right,
            char padding,
            object value
        )
        {
            string w = String.Empty;
            string lengthFormat =
                "{0"
                + (
                    fieldLength != int.MinValue
                        ? ","
                            + (left2Right ? "-" : String.Empty)
                            + fieldLength.ToString(CultureInfo.InvariantCulture)
                        : String.Empty
                )
                + "}";

            if (IsNumericType(value))
            {
                w = Convert.ToString(UnboxToLong(value, true), 8);
                if (fieldPrecision != int.MinValue)
                {
                    if (fieldPrecision == 0 && w == "0")
                    {
                        w = String.Empty;
                    }
                    else if (w.Length < fieldPrecision)
                    {
                        w = w.PadLeft(fieldPrecision, '0');
                    }
                }

                bool needsOctalPrefix = alternate && (w.Length == 0 || w[0] != '0');
                if (left2Right || padding == ' ')
                {
                    if (needsOctalPrefix)
                    {
                        w = "0" + w;
                    }

                    w = string.Format(CultureInfo.InvariantCulture, lengthFormat, w);
                }
                else
                {
                    if (fieldLength != int.MinValue)
                    {
                        int padWidth = fieldLength - (needsOctalPrefix ? 1 : 0);
                        if (padWidth > 0)
                        {
                            w = w.PadLeft(padWidth, padding);
                        }
                    }

                    if (needsOctalPrefix)
                    {
                        w = "0" + w;
                    }
                }
            }

            return w;
        }

        private static string FormatHex(
            string nativeFormat,
            bool alternate,
            int fieldLength,
            int fieldPrecision,
            bool left2Right,
            char padding,
            object value
        )
        {
            string w = String.Empty;
            string lengthFormat =
                "{0"
                + (
                    fieldLength != int.MinValue
                        ? ","
                            + (left2Right ? "-" : String.Empty)
                            + fieldLength.ToString(CultureInfo.InvariantCulture)
                        : String.Empty
                )
                + "}";
            string numberFormat =
                "{0:"
                + nativeFormat
                + (
                    fieldPrecision != int.MinValue
                        ? fieldPrecision.ToString(CultureInfo.InvariantCulture)
                        : String.Empty
                )
                + "}";

            if (IsNumericType(value))
            {
                w = string.Format(CultureInfo.InvariantCulture, numberFormat, value);
                if (fieldPrecision == 0 && IsNumericZero(value))
                {
                    w = String.Empty;
                }

                bool prefix = alternate && !IsNumericZero(value);
                if (left2Right || padding == ' ')
                {
                    if (prefix)
                    {
                        w = (nativeFormat == "x" ? "0x" : "0X") + w;
                    }

                    w = string.Format(CultureInfo.InvariantCulture, lengthFormat, w);
                }
                else
                {
                    if (fieldLength != int.MinValue)
                    {
                        int padWidth = fieldLength - (prefix ? 2 : 0);
                        if (padWidth > 0)
                        {
                            w = w.PadLeft(padWidth, padding);
                        }
                    }

                    if (prefix)
                    {
                        w = (nativeFormat == "x" ? "0x" : "0X") + w;
                    }
                }
            }

            return w;
        }

        /// <summary>
        /// Trims the CLR's three-digit exponent to C printf's minimum of two digits.
        /// </summary>
        private static string NormalizeExponentDigits(string value)
        {
            ReadOnlySpan<char> span = value.AsSpan();
            int exponent = span.IndexOf('e');
            if (exponent < 0)
            {
                exponent = span.IndexOf('E');
                if (exponent < 0)
                {
                    return value;
                }
            }

            int digitsStart = exponent + 1;
            if (
                digitsStart < value.Length
                && (value[digitsStart] == '+' || value[digitsStart] == '-')
            )
            {
                digitsStart++;
            }

            int end = digitsStart;
            while (end < value.Length && value[end] >= '0' && value[end] <= '9')
            {
                end++;
            }

            int leadingZeros = 0;
            while (digitsStart + leadingZeros < end - 2 && value[digitsStart + leadingZeros] == '0')
            {
                leadingZeros++;
            }

            return leadingZeros == 0 ? value : value.Remove(digitsStart, leadingZeros);
        }

        private static string FormatNumber(
            string nativeFormat,
            bool alternate,
            int fieldLength,
            int fieldPrecision,
            bool left2Right,
            bool positiveSign,
            bool positiveSpace,
            char padding,
            object value
        )
        {
            string w = String.Empty;
            string lengthFormat =
                "{0"
                + (
                    fieldLength != int.MinValue
                        ? ","
                            + (left2Right ? "-" : String.Empty)
                            + fieldLength.ToString(CultureInfo.InvariantCulture)
                        : String.Empty
                )
                + "}";
            string numberFormat =
                "{0:"
                + nativeFormat
                + (
                    fieldPrecision != int.MinValue
                        ? fieldPrecision.ToString(CultureInfo.InvariantCulture)
                        : "0"
                )
                + "}";

            if (IsNumericType(value))
            {
                w = String.Format(CultureInfo.InvariantCulture, numberFormat, value);
                if (
                    fieldPrecision == 0
                    && (nativeFormat == "d" || nativeFormat == "n")
                    && IsNumericZero(value)
                )
                {
                    w = String.Empty;
                }

                if (nativeFormat is "e" or "E" or "g" or "G")
                {
                    w = NormalizeExponentDigits(w);
                }

                if (left2Right || padding == ' ')
                {
                    if (IsPositive(value, true))
                    {
                        w = (positiveSign ? "+" : (positiveSpace ? " " : String.Empty)) + w;
                    }

                    w = string.Format(CultureInfo.InvariantCulture, lengthFormat, w);
                }
                else
                {
                    bool positive = IsPositive(value, true);
                    string sign = positive
                        ? (positiveSign ? "+" : (positiveSpace ? " " : String.Empty))
                        : "-";
                    if (w.Length > 0 && w[0] == '-')
                    {
                        w = w.Substring(1);
                    }

                    if (fieldLength != int.MinValue)
                    {
                        int padWidth = fieldLength - sign.Length;
                        w =
                            padding == '0'
                                ? sign + (padWidth > 0 ? w.PadLeft(padWidth, '0') : w)
                                : (sign + w).PadLeft(fieldLength, ' ');
                    }
                    else
                    {
                        w = sign + w;
                    }
                }
            }

            return w;
        }
    }
}
