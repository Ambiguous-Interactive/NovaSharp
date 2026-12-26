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
        /// The longest numeral Lua 5.3 and later read for the <c>n</c> format
        /// (<c>L_MAXLENNUM</c>); a longer one fails.
        /// </summary>
        private const int MaxNumeralLength = 200;

        /// <summary>
        /// The message and error number reference Lua reports when a file was not opened for the
        /// read or write it is asked for (<c>EBADF</c>).
        /// </summary>
        private const string BadFileDescriptorMessage = "Bad file descriptor";

        private const int BadFileDescriptorErrno = 9;

        private readonly object _closeSync = new();
        private Script _openFileScript;

        /// <summary>
        /// Gets or sets the index of this handle in its script's weak open-file list.
        /// </summary>
        internal int OpenFileIndex { get; set; } = -1;

        /// <summary>
        /// Adds this script-owned file to the list closed when the engine is disposed.
        /// </summary>
        /// <param name="script">Script that owns the file handle.</param>
        internal void TrackOpenFile(Script script)
        {
            _openFileScript = script;
            script.RegisterOpenFile(this);
        }

        /// <summary>
        /// Removes this handle from the script's open-file list, if it is tracked.
        /// </summary>
        internal void UntrackOpenFile()
        {
            Script script = _openFileScript;
            if (script == null)
            {
                return;
            }

            _openFileScript = null;
            script.UnregisterOpenFile(this);
        }

        /// <summary>
        /// Clears tracking state before engine disposal closes this handle.
        /// </summary>
        internal void DetachOpenFileTracking()
        {
            _openFileScript = null;
            OpenFileIndex = -1;
        }

        /// <summary>
        /// Closes this handle and releases its tracking state. Stream failures are ignored.
        /// </summary>
        public void Dispose()
        {
            lock (_closeSync)
            {
                try
                {
                    if (IsOpen())
                    {
                        CloseCore();
                    }
                }
#pragma warning disable CA1031 // Engine disposal must not propagate arbitrary host stream failures.
                catch (Exception)
#pragma warning restore CA1031
                {
                    // Reference Lua ignores file close failures while closing the state.
                }
                finally
                {
#pragma warning disable CA1816 // Lua file handles close through Lua's lifecycle rather than IDisposable.
                    GC.SuppressFinalize(this);
#pragma warning restore CA1816
                    UntrackOpenFile();
                }
            }
        }

        /// <summary>
        /// Closes this handle during engine disposal, ignoring stream failures like reference Lua
        /// ignores errors when it closes its state.
        /// </summary>
        internal void CloseForEngineDisposal()
        {
            Dispose();
        }

        /// <summary>
        /// Flushes and closes an abandoned script-owned handle during finalization without
        /// touching the script's tracking list from the finalizer thread.
        /// </summary>
        internal void CloseForFinalizer()
        {
            lock (_closeSync)
            {
                DetachOpenFileTracking();
                try
                {
                    if (IsOpen())
                    {
                        CloseCore();
                    }
                }
#pragma warning disable CA1031 // Finalizers must never let arbitrary host stream failures escape.
                catch (Exception)
#pragma warning restore CA1031
                {
                    // Finalization ignores stream failures; the host is shutting down the handle.
                }
            }
        }

        /// <summary>
        /// Reads one line for <c>debug.debug</c>, returning <c>null</c> at end of input or on a
        /// stream failure.
        /// </summary>
        /// <returns>The next line without its terminator, or <c>null</c>.</returns>
        internal string ReadLineForDebug()
        {
            if (!IsOpen())
            {
                return null;
            }

            try
            {
                return ReadLine(false);
            }
            catch (ScriptRuntimeException)
            {
                return null;
            }
#pragma warning disable CA1031 // Debug input must degrade to EOF when the host stream fails.
            catch (Exception)
#pragma warning restore CA1031
            {
                return null;
            }
        }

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
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args,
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
        /// <returns>
        /// One value per format read, or one line when there are no formats. A file that is not
        /// open for reading returns <c>nil</c>, a message, and an error number, as reference Lua
        /// does when a read sets the C error flag. On Lua 5.1 and 5.2 a number read leaves the
        /// flag clear, as glibc's <c>fscanf</c> does, so it returns only <c>nil</c>.
        /// </returns>
        internal LuaValue ReadFormats(
            Script script,
            in CallbackArgumentsView args,
            int first,
            int argumentShift,
            string functionName
        )
        {
            // A stream that fails mid-read sets the C error flag in reference Lua, which then
            // discards what it read and returns the error, as write and close do here.
            try
            {
                return ReadFormatsCore(script, args, first, argumentShift, functionName);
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

        private LuaValue ReadFormatsCore(
            Script script,
            in CallbackArgumentsView args,
            int first,
            int argumentShift,
            string functionName
        )
        {
            if (args.Count <= first)
            {
                if (!CanRead)
                {
                    return CreateBadFileDescriptorResult();
                }

                string line = ReadLine(false);
                return line == null ? LuaValue.Nil : LuaValue.NewString(line);
            }

            LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                script.CompatibilityVersion
            );
            bool readError = false;
            if (args.Count == first + 1)
            {
                LuaValue value = ReadFormat(
                    version,
                    args[first],
                    first + argumentShift,
                    functionName,
                    ref readError,
                    out bool read
                );
                if (readError)
                {
                    return CreateBadFileDescriptorResult();
                }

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
                    ref readError,
                    out success
                );
                results.Add(success ? value : LuaValue.Nil);
            }

            if (readError)
            {
                return CreateBadFileDescriptorResult();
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
        /// <param name="readError">
        /// Set when the read fails in a way that sets the C error flag, as every read from a file
        /// not opened for reading does except a Lua 5.1 or 5.2 number read.
        /// </param>
        /// <param name="success">Whether the format read a value; Lua reports <c>nil</c> if not.</param>
        private LuaValue ReadFormat(
            LuaCompatibilityVersion version,
            LuaValue format,
            int argumentIndex,
            string functionName,
            ref bool readError,
            out bool success
        )
        {
            if (format.Type == DataType.Number)
            {
                long count = GetReadCount(version, format, argumentIndex, functionName);
                if (!CanRead)
                {
                    readError = true;
                    success = false;
                    return LuaValue.Nil;
                }

                if (count == 0)
                {
                    success = !Eof();
                    return LuaValue.EmptyString;
                }

                string chars = ReadChars(
                    count < 0 || count > int.MaxValue ? int.MaxValue : (int)count
                );
                success = chars.Length > 0;
                return LuaValue.NewString(chars);
            }

            // Lua 5.1 and 5.2 read the format with lua_tostring, so any other type is an invalid
            // option; 5.3 and later check for a string.
            if (format.Type != DataType.String && version < LuaCompatibilityVersion.Lua53)
            {
                throw ScriptRuntimeException.BadArgument(
                    argumentIndex,
                    functionName,
                    "invalid option"
                );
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
            if (!CanRead)
            {
                // Reading everything still succeeds, so g_read goes on to check later formats.
                // Lua 5.1 and 5.2 read a number with fscanf, which glibc fails without setting
                // the error flag.
                readError |= kind != 'n' || version >= LuaCompatibilityVersion.Lua53;
                success = kind == 'a';
                return success ? LuaValue.EmptyString : LuaValue.Nil;
            }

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
        /// The smallest count NovaSharp treats as unallocatable: 2^47 bytes is the user address
        /// space of an x86-64 Linux (without five-level paging), Windows, or macOS process. A
        /// machine with a larger address space may allocate more in reference Lua; one
        /// threshold keeps the result independent of the host.
        /// </summary>
        private const long UnallocatableReadCount = 1L << 47;

        /// <summary>
        /// Converts a <c>read</c> character count as the version's <c>g_read</c> does.
        /// </summary>
        /// <remarks>
        /// Lua 5.1 and 5.2 truncate a float count toward zero; a value outside the integer range
        /// becomes the smallest integer, as on x86-64. 5.3 and later require an integer. Every
        /// version converts the count to <c>size_t</c>, so a negative count asks for more bytes
        /// than exist. Lua 5.1 reads in chunks and so reads to the end, while 5.2 and later
        /// allocate the whole buffer first and raise their allocator's error for a count of
        /// <see cref="UnallocatableReadCount"/> or more. Below that, whether reference Lua can
        /// allocate the buffer depends on the machine's memory and overcommit policy; NovaSharp
        /// allocates only what the file holds, so it reads as reference does when the
        /// allocation succeeds. Lua 5.2 reports a request within 42 bytes of <c>SIZE_MAX</c> as
        /// too big for a userdata and anything smaller as out of memory. 5.3 raises its error
        /// with <c>luaL_error</c>, so it carries the caller's position, while 5.2 and 5.4 raise
        /// a memory error without one. 5.5 rejects a size of <c>LUA_MAXINTEGER</c> or more,
        /// which includes every negative count, with <c>luaL_error</c> before allocating, and
        /// raises a memory error when the allocation fails.
        /// </remarks>
        private static long GetReadCount(
            LuaCompatibilityVersion version,
            LuaValue format,
            int argumentIndex,
            string functionName
        )
        {
            long count;
            if (version >= LuaCompatibilityVersion.Lua53)
            {
                count = LuaNumberHelpers.ToLongWithValidation(
                    version,
                    format,
                    functionName,
                    argumentIndex + 1
                );
            }
            else
            {
                double value = format.Number;
                count =
                    value >= -9.2233720368547758E18 && value < 9.2233720368547758E18
                        ? (long)Math.Truncate(value)
                        : long.MinValue;
            }

            if (
                version < LuaCompatibilityVersion.Lua52
                || (count >= 0 && count < UnallocatableReadCount)
            )
            {
                return count;
            }

            switch (version)
            {
                case LuaCompatibilityVersion.Lua52:
                    throw new ScriptRuntimeException(
                        count < 0 && count >= -42
                            ? "memory allocation error: block too big"
                            : "not enough memory"
                    )
                    {
                        DoNotDecorateMessage = true,
                    };
                case LuaCompatibilityVersion.Lua53:
                    throw new ScriptRuntimeException("not enough memory for buffer allocation");
                case LuaCompatibilityVersion.Lua54:
                    throw new ScriptRuntimeException("not enough memory")
                    {
                        DoNotDecorateMessage = true,
                    };
                default:
                    if (count < 0 || count == long.MaxValue)
                    {
                        throw new ScriptRuntimeException("resulting string too large");
                    }

                    throw new ScriptRuntimeException("not enough memory")
                    {
                        DoNotDecorateMessage = true,
                    };
            }
        }

        /// <summary>
        /// Creates reference Lua's <c>luaL_fileresult</c> failure for a file that was not opened
        /// for the read or write it is asked for.
        /// </summary>
        private static LuaValue CreateBadFileDescriptorResult()
        {
            return LuaValue.NewTuple(
                LuaValue.Nil,
                LuaValue.NewString(BadFileDescriptorMessage),
                LuaValue.FromInteger(BadFileDescriptorErrno)
            );
        }

        /// <summary>
        /// Creates the failure of a write to a file not opened for writing. Lua 5.5 also returns
        /// the number of bytes written before the failure, which is zero for such a file.
        /// </summary>
        private static LuaValue CreateBadFileDescriptorWriteResult(LuaCompatibilityVersion version)
        {
            if (version < LuaCompatibilityVersion.Lua55)
            {
                return CreateBadFileDescriptorResult();
            }

            return LuaValue.NewTuple(
                LuaValue.Nil,
                LuaValue.NewString(BadFileDescriptorMessage),
                LuaValue.FromInteger(BadFileDescriptorErrno),
                LuaValue.FromInteger(0)
            );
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
        internal static int GetArgumentIndex(in CallbackArgumentsView args, int first, int index)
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
        /// callers can chain additional writes. A file not opened for writing returns <c>nil</c>,
        /// a message, and an error number once a non-empty value fails to write, as reference
        /// <c>g_write</c> does after checking the remaining arguments (Lua 5.1-5.4) or at once
        /// with the bytes written so far (Lua 5.5). A stream that throws a recoverable IO
        /// exception fails the same way: nothing more is written, Lua 5.1-5.4 still check the
        /// remaining arguments, and Lua 5.5 returns the bytes of the values written before it.
        /// </returns>
        internal LuaValue Write(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args,
            int first,
            LuaValue handle
        )
        {
            LuaCompatibilityVersion version = executionContext.Script.CompatibilityVersion;
            LuaCompatibilityVersion resolved = LuaVersionDefaults.Resolve(version);
            long written = 0;
            bool canWrite = CanWrite;
            bool failed = false;
            Exception writeFailure = null;

            // After a failed write, reference g_write writes nothing more. Lua 5.5 returns at
            // once; earlier versions still check every remaining argument.
            bool stopAtFailure = resolved >= LuaCompatibilityVersion.Lua55;
            for (int i = first; i < args.Count && !(failed && stopAtFailure); i++)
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
                if (failed)
                {
                    continue;
                }

                if (!canWrite)
                {
                    failed = str.Length > 0;
                    continue;
                }

                try
                {
                    Write(str);
                    written += str.Length;
                }
                catch (Exception ex)
                    when (ex is not ScriptRuntimeException && IsRecoverableIoException(ex))
                {
                    writeFailure = ex;
                    failed = true;
                }
            }

            if (writeFailure != null)
            {
                return resolved >= LuaCompatibilityVersion.Lua55
                    ? LuaValue.NewTuple(
                        LuaValue.Nil,
                        LuaValue.NewString(writeFailure.Message),
                        LuaValue.NewNumber(-1),
                        LuaValue.FromInteger(written)
                    )
                    : CreateIoFailure(writeFailure);
            }

            if (failed)
            {
                return CreateBadFileDescriptorWriteResult(resolved);
            }

            if (resolved == LuaCompatibilityVersion.Lua51)
            {
                return LuaValue.True;
            }

            return handle;
        }

        /// <summary>
        /// Implements Lua's <c>file:close</c> (§6.8), returning <c>true</c> on success, the
        /// <c>(nil, message)</c> pair for a standard file, which cannot be closed, or the
        /// <c>(nil, message, code)</c> tuple when closing fails with a recoverable IO error.
        /// </summary>
        /// <returns>A <see cref="LuaValue"/> conveying <c>true</c> or the Lua error tuple.</returns>
        public LuaValue Close()
        {
            lock (_closeSync)
            {
                try
                {
                    string msg = CloseCore();
                    return msg == null
                        ? LuaValue.True
                        : LuaValue.NewTuple(LuaValue.Nil, LuaValue.NewString(msg));
                }
                catch (ScriptRuntimeException)
                {
                    throw;
                }
                catch (Exception ex) when (IsRecoverableIoException(ex))
                {
                    return CreateIoFailure(ex);
                }
                finally
                {
                    if (!IsOpen())
                    {
                        Dispose();
                    }
                }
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

            // Lua 5.3 and later stop at L_MAXLENNUM characters: the numeral fails, and the
            // character that would have exceeded the limit stays unread. 5.1 and 5.2 use fscanf.
            int maxLength =
                version >= LuaCompatibilityVersion.Lua53 ? MaxNumeralLength : int.MaxValue;
            bool tooLong = false;

            while (true)
            {
                int peekValue = PeekRaw();
                if (peekValue == -1)
                {
                    break;
                }

                char current = (char)peekValue;
                if (literal.Length >= maxLength)
                {
                    tooLong = IsNumeralContinuation(
                        literal,
                        current,
                        isHex,
                        hasDecimalPoint,
                        exponentSeen,
                        hexExponentSeen,
                        hasDigits || hexDigitsSeen
                    );
                    break;
                }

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
                    // read_number reads the binary exponent's digits as decimal.
                    if (hexExponentSeen ? IsDecimalDigit(current) : IsHexDigit(current))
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
                    if (IsDecimalDigit(current))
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
            if (tooLong)
            {
                if (canRewind)
                {
                    ResetToPosition(lastConsumedPosition);
                }

                return null;
            }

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

                if (!IsCSpace((char)peekValue))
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

        /// <summary>
        /// Whether <paramref name="c"/> is a C <c>isspace</c> character in the C locale.
        /// </summary>
        private static bool IsCSpace(char c)
        {
            return c == ' ' || (c >= '\t' && c <= '\r');
        }

        private static bool IsDecimalDigit(char c)
        {
            return c >= '0' && c <= '9';
        }

        private static bool IsHexDigit(char c)
        {
            return IsDecimalDigit(c) || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
        }

        /// <summary>
        /// Whether the numeral parser would accept <paramref name="c"/> next, which decides if a
        /// numeral at the length limit is too long or simply ends there.
        /// </summary>
        private static bool IsNumeralContinuation(
            StringBuilder literal,
            char c,
            bool isHex,
            bool hasDecimalPoint,
            bool exponentSeen,
            bool hexExponentSeen,
            bool hasDigits
        )
        {
            bool inExponent = isHex ? hexExponentSeen : exponentSeen;
            if (inExponent)
            {
                char previous = literal[literal.Length - 1];
                bool afterMarker =
                    previous == 'e' || previous == 'E' || previous == 'p' || previous == 'P';
                return IsDecimalDigit(c) || (afterMarker && (c == '+' || c == '-'));
            }

            if (isHex ? IsHexDigit(c) : IsDecimalDigit(c))
            {
                return true;
            }

            if (c == '.' && !hasDecimalPoint)
            {
                return true;
            }

            if (hasDigits)
            {
                return isHex ? c == 'p' || c == 'P' : c == 'e' || c == 'E';
            }

            return false;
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

        protected static bool IsRecoverableIoException(Exception exception)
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

        /// <summary>
        /// Gets whether the file was opened for reading. Reads from any other file fail with
        /// <c>Bad file descriptor</c>.
        /// </summary>
        protected virtual bool CanRead => true;

        /// <summary>
        /// Gets whether the file was opened for writing. Writes to any other file fail with
        /// <c>Bad file descriptor</c>.
        /// </summary>
        protected virtual bool CanWrite => true;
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
