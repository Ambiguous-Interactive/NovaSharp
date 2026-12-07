namespace WallstopStudios.NovaSharp.Interpreter.CoreLib.IO
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Security;
    using System.Text;
    using global::NovaSharp;
    using Cysharp.Text;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Tree.Lexer;
    using WallstopStudios.NovaSharp.Interpreter.Utilities;

    /// <summary>
    /// Abstract class implementing a file Lua userdata. Methods are meant to be called by Lua code.
    /// </summary>
    internal abstract class FileUserDataBase : RefIdObject
    {
        /// <summary>
        /// The number of characters a count format reads per chunk, so a large count does not
        /// allocate its whole size before the stream ends.
        /// </summary>
        private const int ReadChunkSize = 4096;

        /// <summary>
        /// Implements Lua's <c>file:read</c> and <c>io.read</c> (§6.8) as reference Lua's
        /// <c>g_read</c> does: each format reads one value, and reading stops at the first
        /// format that fails, whose result is <c>nil</c>.
        /// </summary>
        /// <param name="executionContext">Execution context owning the current script.</param>
        /// <param name="args">The call's arguments: byte counts or format specifiers.</param>
        /// <param name="first">
        /// Index of the first format in <paramref name="args"/>: 1 for a file method, whose
        /// receiver is argument 1, and 0 for an <c>io</c> function.
        /// </param>
        /// <returns>One value per format read, or one line when there are no formats.</returns>
        internal LuaValue Read(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args,
            int first
        )
        {
            return ReadFormats(
                executionContext.Script,
                args,
                first,
                first > 0 && args.IsMethodCall ? -1 : 0,
                "read"
            );
        }

        /// <summary>
        /// Reads the formats <paramref name="args"/> holds from index <paramref name="first"/>,
        /// as reference Lua's <c>g_read</c>.
        /// </summary>
        /// <param name="script">The script whose Lua version selects the format rules.</param>
        /// <param name="args">The values that hold the formats.</param>
        /// <param name="first">Index of the first format in <paramref name="args"/>.</param>
        /// <param name="argumentShift">
        /// Added to a format's index in <paramref name="args"/> to give the 0-based argument
        /// number its errors report.
        /// </param>
        /// <param name="functionName">The function name its errors report.</param>
        /// <returns>One value per format read, or one line when there are no formats.</returns>
        internal LuaValue ReadFormats(
            Script script,
            CallbackArgumentsView args,
            int first,
            int argumentShift,
            string functionName
        )
        {
            if (args.Count <= first)
            {
                string line = ReadLine(false);
                return line == null ? LuaValue.Nil : LuaValue.NewString(line);
            }

            LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                script.CompatibilityVersion
            );
            if (args.Count == first + 1)
            {
                LuaValue value = ReadFormat(
                    version,
                    args[first],
                    first + argumentShift,
                    functionName,
                    out bool read
                );
                return read ? value : LuaValue.Nil;
            }

            using PooledResource<List<LuaValue>> pooled = ListPool<LuaValue>.Get(
                args.Count - first,
                out List<LuaValue> results
            );
            bool success = true;
            for (int i = first; i < args.Count && success; i++)
            {
                LuaValue value = ReadFormat(
                    version,
                    args[i],
                    i + argumentShift,
                    functionName,
                    out success
                );
                results.Add(success ? value : LuaValue.Nil);
            }

            return results.Count == 1
                ? results[0]
                : LuaValue.NewTuple(ListPool<LuaValue>.ToExactArray(results));
        }

        /// <summary>
        /// Reads one value for a <c>read</c> format.
        /// </summary>
        /// <param name="version">The script's resolved Lua version.</param>
        /// <param name="format">A character count or a format string.</param>
        /// <param name="argumentIndex">The 0-based argument number errors report.</param>
        /// <param name="functionName">The function name errors report.</param>
        /// <param name="success">Whether the format read a value; Lua reports <c>nil</c> if not.</param>
        private LuaValue ReadFormat(
            LuaCompatibilityVersion version,
            LuaValue format,
            int argumentIndex,
            string functionName,
            out bool success
        )
        {
            if (format.Type == DataType.Number)
            {
                long count = LuaNumberHelpers.ToLongWithValidation(
                    version,
                    format,
                    functionName,
                    argumentIndex + 1
                );
                if (count == 0)
                {
                    success = !Eof();
                    return LuaValue.EmptyString;
                }

                // Reference Lua converts a negative count to size_t, so it reads to the end.
                string chars = ReadChars(
                    count < 0 || count > int.MaxValue ? int.MaxValue : (int)count
                );
                success = chars.Length > 0;
                return LuaValue.NewString(chars);
            }

            string option = format
                .CheckType(
                    functionName,
                    DataType.String,
                    argumentIndex,
                    TypeValidationOptions.AutoConvert
                )
                .String;
            char kind = GetReadFormat(version, option, argumentIndex, functionName);
            switch (kind)
            {
                case 'n':
                    LuaNumber? number = ReadNumber(version);
                    success = number.HasValue;
                    return number.HasValue ? LuaValue.NewNumber(number.Value) : LuaValue.Nil;
                case 'l':
                case 'L':
                    string line = ReadLine(kind == 'L');
                    success = line != null;
                    return success ? LuaValue.NewString(line) : LuaValue.Nil;
                default:
                    success = true;
                    return LuaValue.NewString(ReadToEnd());
            }
        }

        /// <summary>
        /// Returns the kind of a <c>read</c> format string: <c>'n'</c>, <c>'l'</c>,
        /// <c>'L'</c>, or <c>'a'</c>.
        /// </summary>
        /// <remarks>
        /// Lua 5.1 and 5.2 require the leading <c>*</c> ("invalid option" without it), and only
        /// 5.2 and later have <c>L</c>. From 5.3 the <c>*</c> is optional. Every version reads
        /// only the first character after it, so <c>"*line"</c> is <c>"*l"</c>.
        /// </remarks>
        private static char GetReadFormat(
            LuaCompatibilityVersion version,
            string option,
            int argumentIndex,
            string functionName
        )
        {
            int start = 0;
            if (option.Length > 0 && option[0] == '*')
            {
                start = 1;
            }
            else if (version < LuaCompatibilityVersion.Lua53)
            {
                throw ScriptRuntimeException.BadArgument(
                    argumentIndex,
                    functionName,
                    "invalid option"
                );
            }

            char kind = start < option.Length ? option[start] : '\0';
            switch (kind)
            {
                case 'n':
                case 'l':
                case 'a':
                    return kind;
                case 'L' when version >= LuaCompatibilityVersion.Lua52:
                    return kind;
                default:
                    throw ScriptRuntimeException.BadArgument(
                        argumentIndex,
                        functionName,
                        "invalid format"
                    );
            }
        }

        /// <summary>
        /// Reads up to <paramref name="count"/> characters, in chunks when the count is large.
        /// </summary>
        private string ReadChars(int count)
        {
            if (count <= ReadChunkSize)
            {
                return ReadBuffer(count);
            }

            using Utf16ValueStringBuilder chars = ZStringBuilder.Create();
            while (count > 0)
            {
                string chunk = ReadBuffer(Math.Min(count, ReadChunkSize));
                if (chunk.Length == 0)
                {
                    break;
                }

                chars.Append(chunk);
                count -= chunk.Length;
            }

            return chars.ToString();
        }

        /// <summary>
        /// Converts an index into a callback's arguments to the 0-based argument number Lua
        /// reports. Like <c>luaL_argerror</c>, a method call does not count its receiver.
        /// </summary>
        internal static int GetArgumentIndex(CallbackArgumentsView args, int first, int index)
        {
            return first > 0 && args.IsMethodCall ? index - 1 : index;
        }

        /// <summary>
        /// Implements Lua's <c>file:write</c> (§6.8) by writing each provided argument to the
        /// underlying stream using the current encoding.
        /// </summary>
        /// <param name="executionContext">Execution context owning the current script.</param>
        /// <param name="args">The call's arguments.</param>
        /// <param name="first">
        /// Index of the first value to write in <paramref name="args"/>: 1 for a file method,
        /// whose receiver is argument 1, and 0 for an <c>io</c> function.
        /// </param>
        /// <param name="handle">The Lua value of this file, which Lua 5.2 and later return.</param>
        /// <returns>
        /// Boolean <c>true</c> for Lua 5.1, or <paramref name="handle"/> for Lua 5.2 and later so
        /// callers can chain additional writes.
        /// </returns>
        internal LuaValue Write(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args,
            int first,
            LuaValue handle
        )
        {
            try
            {
                LuaCompatibilityVersion version = executionContext.Script.CompatibilityVersion;
                for (int i = first; i < args.Count; i++)
                {
                    // io.write formats numbers itself: Lua 5.1-5.4 use plain %.14g (no
                    // ".0" suffix) while 5.5 uses the tostring format; other values
                    // coerce like luaL_checklstring
                    LuaValue argument = args[i];
                    string str =
                        argument.Type == DataType.Number
                            ? argument.LuaNumber.ToIoWriteString(version)
                            : argument
                                .CheckType(
                                    "write",
                                    DataType.String,
                                    GetArgumentIndex(args, first, i),
                                    TypeValidationOptions.AutoConvert
                                )
                                .String;
                    Write(str);
                }

                if (LuaVersionDefaults.Resolve(version) == LuaCompatibilityVersion.Lua51)
                {
                    return LuaValue.True;
                }

                return handle;
            }
            catch (ScriptRuntimeException)
            {
                throw;
            }
            catch (Exception ex) when (IsRecoverableIoException(ex))
            {
                return CreateIoFailure(ex);
            }
        }

        /// <summary>
        /// Implements Lua's <c>file:close</c> (§6.8), returning <c>true</c> on success or the
        /// <c>(nil, message, code)</c> tuple when closing fails with a recoverable IO error.
        /// </summary>
        /// <returns>A <see cref="LuaValue"/> conveying <c>true</c> or the Lua error tuple.</returns>
        public LuaValue Close()
        {
            try
            {
                string msg = CloseCore();
                if (msg == null)
                {
                    return LuaValue.True;
                }
                else
                {
                    return LuaValue.NewTuple(
                        LuaValue.Nil,
                        LuaValue.NewString(msg),
                        LuaValue.NewNumber(-1)
                    );
                }
            }
            catch (ScriptRuntimeException)
            {
                throw;
            }
            catch (Exception ex) when (IsRecoverableIoException(ex))
            {
                return CreateIoFailure(ex);
            }
        }

        private LuaNumber? ReadNumber(LuaCompatibilityVersion version)
        {
            bool canRewind = SupportsRewind;
            long lastConsumedPosition = canRewind ? GetCurrentPosition() : 0;

            ConsumeLeadingWhitespace(canRewind, ref lastConsumedPosition);

            StringBuilder literal = new();
            bool hasDigits = false;
            bool hasDecimalPoint = false;
            bool exponentSeen = false;
            bool exponentHasDigits = false;

            bool isHex = false;
            bool hexDigitsSeen = false;
            bool hexExponentSeen = false;
            bool hexExponentHasDigits = false;
            int hexFractionDigitCount = 0;

            while (true)
            {
                int peekValue = PeekRaw();
                if (peekValue == -1)
                {
                    break;
                }

                char current = (char)peekValue;

                if (
                    IsSignAllowed(
                        literal,
                        isHex,
                        exponentSeen,
                        exponentHasDigits,
                        hexExponentSeen,
                        hexExponentHasDigits,
                        current
                    )
                )
                {
                    if (!TryConsumeChar(ref lastConsumedPosition, canRewind, literal))
                    {
                        break;
                    }

                    continue;
                }

                if (isHex)
                {
                    if (LexerUtils.CharIsHexDigit(current))
                    {
                        if (!TryConsumeChar(ref lastConsumedPosition, canRewind, literal))
                        {
                            break;
                        }

                        hexDigitsSeen = true;

                        if (hasDecimalPoint && !hexExponentSeen)
                        {
                            hexFractionDigitCount++;
                        }

                        if (hexExponentSeen)
                        {
                            hexExponentHasDigits = true;
                        }

                        continue;
                    }

                    if (current == '.' && !hasDecimalPoint && !hexExponentSeen)
                    {
                        if (!TryConsumeChar(ref lastConsumedPosition, canRewind, literal))
                        {
                            break;
                        }

                        hasDecimalPoint = true;
                        continue;
                    }

                    if ((current == 'p' || current == 'P') && !hexExponentSeen && hexDigitsSeen)
                    {
                        if (!TryConsumeChar(ref lastConsumedPosition, canRewind, literal))
                        {
                            break;
                        }

                        hexExponentSeen = true;
                        hexExponentHasDigits = false;
                        continue;
                    }

                    break;
                }
                else
                {
                    if (char.IsDigit(current))
                    {
                        if (!TryConsumeChar(ref lastConsumedPosition, canRewind, literal))
                        {
                            break;
                        }

                        hasDigits = true;

                        if (exponentSeen)
                        {
                            exponentHasDigits = true;
                        }

                        continue;
                    }

                    if ((current == 'x' || current == 'X') && IsValidHexPrefix(literal))
                    {
                        if (!TryConsumeChar(ref lastConsumedPosition, canRewind, literal))
                        {
                            break;
                        }

                        isHex = true;
                        hexDigitsSeen = false;
                        hasDecimalPoint = false;
                        hexFractionDigitCount = 0;
                        continue;
                    }

                    if (current == '.' && !hasDecimalPoint && !exponentSeen)
                    {
                        if (!TryConsumeChar(ref lastConsumedPosition, canRewind, literal))
                        {
                            break;
                        }

                        hasDecimalPoint = true;
                        continue;
                    }

                    if ((current == 'e' || current == 'E') && !exponentSeen && hasDigits)
                    {
                        if (!TryConsumeChar(ref lastConsumedPosition, canRewind, literal))
                        {
                            break;
                        }

                        exponentSeen = true;
                        exponentHasDigits = false;
                        continue;
                    }
                }

                break;
            }

            string numericText = literal.ToString();

            bool parsedSuccessfully = false;
            LuaNumber parsedValue = LuaNumber.Zero;

            if (isHex)
            {
                bool hasValidDigits =
                    hexDigitsSeen || (hasDecimalPoint && hexFractionDigitCount > 0);
                bool isValidLiteral = numericText.Length > 0 && hasValidDigits;

                if (hexExponentSeen && !hexExponentHasDigits)
                {
                    isValidLiteral = false;
                }

                if (
                    isValidLiteral && TryParseHexFloatLiteral(numericText, version, out parsedValue)
                )
                {
                    parsedSuccessfully = true;
                }
            }
            else
            {
                bool isValidLiteral =
                    numericText.Length > 0
                    && !IsStandaloneSignOrDot(numericText)
                    && hasDigits
                    && !(exponentSeen && !exponentHasDigits);

                if (isValidLiteral && LuaNumber.TryParse(numericText, version, out parsedValue))
                {
                    parsedSuccessfully = true;
                }
            }

            // Like reference Lua's read_number, a failed read keeps what it consumed: the
            // leading whitespace and the partial numeral. Only the look-ahead is unread.
            if (canRewind)
            {
                ResetToPosition(lastConsumedPosition);
            }

            return parsedSuccessfully ? parsedValue : null;
        }

        private void ConsumeLeadingWhitespace(bool canRewind, ref long lastConsumedPosition)
        {
            while (true)
            {
                int peekValue = PeekRaw();
                if (peekValue == -1)
                {
                    break;
                }

                char peekChar = (char)peekValue;
                if (!char.IsWhiteSpace(peekChar))
                {
                    break;
                }

                string chunk = ReadBuffer(1);
                if (chunk.Length == 0)
                {
                    if (Eof())
                    {
                        break;
                    }

                    continue;
                }

                if (canRewind)
                {
                    lastConsumedPosition = GetCurrentPosition();
                }
            }
        }

        private bool TryConsumeChar(
            ref long lastConsumedPosition,
            bool canRewind,
            StringBuilder numberBuilder
        )
        {
            string chunk = ReadBuffer(1);
            if (chunk.Length == 0)
            {
                return false;
            }

            numberBuilder.Append(chunk);

            if (canRewind)
            {
                lastConsumedPosition = GetCurrentPosition();
            }

            return true;
        }

        /// <summary>
        /// Determines whether the provided character can legally act as a sign while parsing a Lua
        /// decimal or hexadecimal literal (§3.4.3 in the Lua 5.4 manual).
        /// </summary>
        /// <param name="literal">Characters consumed so far.</param>
        /// <param name="isHex">Indicates whether the literal currently represents a hexadecimal number.</param>
        /// <param name="exponentSeen">Whether a decimal exponent marker (<c>e/E</c>) has been processed.</param>
        /// <param name="exponentHasDigits">Whether digits have been seen after the decimal exponent marker.</param>
        /// <param name="hexExponentSeen">Whether a hexadecimal exponent marker (<c>p/P</c>) has been processed.</param>
        /// <param name="hexExponentHasDigits">Whether digits have been seen after the hexadecimal exponent.</param>
        /// <param name="candidate">The character being evaluated.</param>
        /// <returns><c>true</c> when the candidate can serve as a sign, otherwise <c>false</c>.</returns>
        internal static bool IsSignAllowed(
            StringBuilder literal,
            bool isHex,
            bool exponentSeen,
            bool exponentHasDigits,
            bool hexExponentSeen,
            bool hexExponentHasDigits,
            char candidate
        )
        {
            if (candidate != '+' && candidate != '-')
            {
                return false;
            }

            if (literal.Length == 0)
            {
                return true;
            }

            if (!isHex)
            {
                if (
                    exponentSeen
                    && !exponentHasDigits
                    && literal.Length > 0
                    && (literal[^1] == 'e' || literal[^1] == 'E')
                )
                {
                    return true;
                }
            }
            else if (
                hexExponentSeen
                && !hexExponentHasDigits
                && literal.Length > 0
                && (literal[^1] == 'p' || literal[^1] == 'P')
            )
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// Determines whether the provided text is a solitary sign or decimal point, which Lua treats
        /// as an incomplete numeric literal.
        /// </summary>
        /// <param name="numericText">Candidate text extracted from the stream.</param>
        /// <returns><c>true</c> when the text is a lone <c>'+'</c>, <c>'-'</c>, or <c>'.'</c>.</returns>
        internal static bool IsStandaloneSignOrDot(string numericText)
        {
            if (numericText.Length != 1)
            {
                return false;
            }

            char single = numericText[0];
            return single == '+' || single == '-' || single == '.';
        }

        /// <summary>
        /// Determines whether the characters collected so far constitute a valid hexadecimal prefix
        /// (<c>0x</c> or <c>-0x</c>) per Lua's numeric literal grammar (§3.4.3).
        /// </summary>
        /// <param name="literal">Characters consumed while reading the literal.</param>
        /// <returns><c>true</c> when the literal can legally continue as a hexadecimal value.</returns>
        internal static bool IsValidHexPrefix(StringBuilder literal)
        {
            if (literal.Length == 0)
            {
                return false;
            }

            if (literal.Length == 1 && literal[0] == '0')
            {
                return true;
            }

            if (
                literal.Length == 2
                && (literal[0] == '+' || literal[0] == '-')
                && literal[1] == '0'
            )
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// Parses the supplied hexadecimal floating-point literal according to Lua 5.4 §3.4.3 rules.
        /// </summary>
        /// <param name="literal">Text that should represent a complete hexadecimal literal.</param>
        /// <param name="value">Outputs the computed IEEE 754 double on success.</param>
        /// <returns><c>true</c> when the literal is valid and <paramref name="value"/> contains the parsed number.</returns>
        internal static bool TryParseHexFloatLiteral(string literal, out double value)
        {
            bool parsed = TryParseHexFloatLiteral(
                literal,
                LuaVersionDefaults.CurrentDefault,
                out LuaNumber parsedNumber
            );
            value = parsedNumber.ToDouble;
            return parsed;
        }

        private static bool TryParseHexFloatLiteral(
            string literal,
            LuaCompatibilityVersion version,
            out LuaNumber value
        )
        {
            value = LuaNumber.Zero;

            if (string.IsNullOrEmpty(literal))
            {
                return false;
            }

            int index = 0;

            if (literal[index] == '+' || literal[index] == '-')
            {
                index++;

                if (index >= literal.Length)
                {
                    return false;
                }
            }

            if (
                index + 1 >= literal.Length
                || literal[index] != '0'
                || (literal[index + 1] != 'x' && literal[index + 1] != 'X')
            )
            {
                return false;
            }

            LuaCompatibilityVersion resolved = LuaVersionDefaults.Resolve(version);
            LuaCompatibilityVersion numericVersion =
                resolved < LuaCompatibilityVersion.Lua53 ? LuaCompatibilityVersion.Lua52 : resolved;
            return LuaNumber.TryParse(literal, numericVersion, out value);
        }

        private static LuaValue CreateIoFailure(Exception exception)
        {
            return LuaValue.NewTuple(
                LuaValue.Nil,
                LuaValue.NewString(exception.Message),
                LuaValue.NewNumber(-1)
            );
        }

        private static bool IsRecoverableIoException(Exception exception)
        {
            return exception switch
            {
                IOException => true,
                UnauthorizedAccessException => true,
                ObjectDisposedException => true,
                SecurityException => true,
                NotSupportedException => true,
                InvalidOperationException => true,
                _ => false,
            };
        }

        protected abstract bool Eof();

        /// <summary>
        /// Reads the next line, or returns <c>null</c> at the end of the stream.
        /// </summary>
        /// <param name="keepNewline">
        /// Whether to end the line with <c>"\n"</c> when a line ending was read, as the
        /// <c>L</c> format does.
        /// </param>
        protected abstract string ReadLine(bool keepNewline);
        protected abstract string ReadBuffer(int p);
        protected abstract string ReadToEnd();
        protected abstract char Peek();
        protected abstract int PeekRaw();
        protected abstract void Write(string value);

        protected abstract bool SupportsRewind { get; }
        protected abstract long GetCurrentPosition();
        protected abstract void ResetToPosition(long position);

        protected internal abstract bool IsOpen();
        protected abstract string CloseCore();

        /// <summary>
        /// Flushes buffered content to the underlying stream, mirroring Lua's <c>file:flush</c>.
        /// </summary>
        /// <returns><c>true</c> when the flush succeeds.</returns>
        public abstract bool Flush();

        /// <summary>
        /// Implements Lua's <c>file:seek</c> control, repositioning the file pointer relative to the specified origin.
        /// </summary>
        /// <param name="whence">Lua-style origin indicator (<c>"set"</c>, <c>"cur"</c>, or <c>"end"</c>).</param>
        /// <param name="offset">Byte offset relative to <paramref name="whence"/>.</param>
        /// <returns>The new absolute file position.</returns>
        public abstract long Seek(string whence, long offset = 0);

        /// <summary>
        /// Implements Lua's <c>file:setvbuf</c>, switching between <c>"no"</c>, <c>"full"</c>, or <c>"line"</c> buffering.
        /// </summary>
        /// <param name="mode">Desired Lua buffering mode.</param>
        /// <returns><c>true</c> when the buffer mode is applied successfully.</returns>
        public abstract bool Setvbuf(string mode);

        /// <summary>
        /// Returns the Lua-facing identifier for the userdata so diagnostics match <c>tostring(file)</c>.
        /// </summary>
        /// <returns><c>"file (closed)"</c> when the handle is closed; otherwise the reference id.</returns>
        public override string ToString()
        {
            if (IsOpen())
            {
                using Utf16ValueStringBuilder sb = ZStringBuilder.Create();
                sb.Append("file (0x");
                sb.Append(ReferenceId.ToString("x", CultureInfo.InvariantCulture));
                sb.Append(')');
                return sb.ToString();
            }
            else
            {
                return "file (closed)";
            }
        }
    }
}
