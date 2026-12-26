namespace WallstopStudios.NovaSharp.Interpreter.CoreLib.StringLib
{
    using System;
    using System.Buffers;
    using System.Runtime.CompilerServices;
    using global::NovaSharp;
    using Cysharp.Text;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Interpreter.Utilities;

    /// <summary>
    /// Implements Lua 5.3+ string.pack, string.unpack, and string.packsize functions (§6.4.2).
    /// These functions provide binary serialization and deserialization capabilities.
    /// </summary>
    /// <remarks>
    /// Format string options:
    /// &lt; - Little endian
    /// &gt; - Big endian
    /// = - Native endian
    /// ![n] - Set maximum alignment to n (default is native alignment)
    /// b - Signed byte
    /// B - Unsigned byte
    /// h - Signed short (native size)
    /// H - Unsigned short (native size)
    /// l - Signed long (native size)
    /// L - Unsigned long (native size)
    /// j - lua_Integer (8 bytes)
    /// J - lua_Unsigned (8 bytes)
    /// T - size_t (platform dependent, typically 8 bytes)
    /// i[n] - Signed int with n bytes (default is native int size)
    /// I[n] - Unsigned int with n bytes (default is native int size)
    /// f - Float (4 bytes)
    /// d - Double (8 bytes)
    /// n - lua_Number (8 bytes, same as double)
    /// cn - Fixed-size string with n bytes (padding with zeros)
    /// z - Zero-terminated string
    /// s[n] - String preceded by its length coded as unsigned int with n bytes (default 8)
    /// x - One byte of padding (zero)
    /// Xop - Empty item that aligns according to option op
    /// ' ' (space) - Ignored
    /// </remarks>
    [NovaSharpModule(Namespace = "string")]
    internal static class StringPackModule
    {
        // Native sizes for platform-dependent types.
        //
        // Reference Lua derives these from the host C ABI, so 'l'/'L' are 4 bytes on
        // Windows and 8 bytes on 64-bit Unix. NovaSharp targets a single .NET/Unity
        // runtime where `long` and `size_t` are always 64-bit, so 'l'/'L'/'T' stay
        // deterministic across operating systems. Scripts that need a fixed width
        // should use 'j'/'J' or an explicit 'i[n]'/'I[n]'.
        private const int NativeShortSize = sizeof(short);
        private const int NativeLongSize = sizeof(long);
        private const int NativeIntSize = sizeof(int);
        private const int NativeSizeT = sizeof(ulong);
        private const int LuaIntegerSize = 8;
        private const int MaxStringPackSize = 16; // Maximum size for 'i'/'I' specifiers
        private const int DefaultAlignment = 1; // Default is no alignment
        private const int InitialBufferSize = 256; // Initial pooled buffer size
        private const int MaxResultsCapacity = 64; // Maximum expected unpack results

        /// <summary>
        /// Implements Lua `string.pack`, returning a binary string containing the packed values.
        /// Available in Lua 5.3+.
        /// </summary>
        [Preserve]
        [NovaSharpModuleMethod(Name = "pack")]
        private static LuaValue Pack(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args
        )
        {
            LuaVersionGuard.ThrowIfUnavailable(
                executionContext.Script.CompatibilityVersion,
                LuaCompatibilityVersion.Lua53,
                "string.pack"
            );

            LuaValue fmtArg = args.AsType(executionContext, 0, "pack", DataType.String, false);
            string fmt = fmtArg.String;

            // Estimate buffer size based on format string
            int estimatedSize = EstimatePackSize(fmt, args.Count - 1);

            // Use pooled buffer - may be larger than requested
            using PooledResource<byte[]> pooled = SystemArrayPool<byte>.Get(
                estimatedSize,
                clearOnReturn: false,
                out byte[] buffer
            );
            int writePos = 0;
            int capacity = buffer.Length;

            bool wideNumerals =
                LuaVersionDefaults.Resolve(executionContext.Script.CompatibilityVersion)
                >= LuaCompatibilityVersion.Lua55;
            int argIndex = 1;
            bool littleEndian = BitConverter.IsLittleEndian; // Default to native
            int maxAlignment = DefaultAlignment;

            for (int i = 0; i < fmt.Length; i++)
            {
                char c = fmt[i];

                switch (c)
                {
                    case '<':
                        littleEndian = true;
                        break;

                    case '>':
                        littleEndian = false;
                        break;

                    case '=':
                        littleEndian = BitConverter.IsLittleEndian;
                        break;

                    case '!':
                        maxAlignment = ParseOptionalSize(
                            fmt,
                            ref i,
                            DefaultAlignment,
                            wideNumerals,
                            "pack"
                        );
                        break;

                    case 'b': // Signed byte
                    case 'B': // Unsigned byte
                    case 'h': // Signed short (native)
                    case 'H': // Unsigned short (native)
                    case 'l': // Signed long (native)
                    case 'L': // Unsigned long (native)
                    case 'j': // lua_Integer
                    case 'J': // lua_Unsigned
                    case 'T': // size_t
                        PackInteger(
                            args,
                            ref argIndex,
                            c,
                            buffer: ref buffer,
                            capacity: ref capacity,
                            writePos: ref writePos,
                            size: GetFixedFormatSize(c),
                            littleEndian
                        );
                        break;

                    case 'i': // Signed int with optional size
                    case 'I': // Unsigned int with optional size
                    {
                        int size = ParseOptionalSize(
                            fmt,
                            ref i,
                            NativeIntSize,
                            wideNumerals,
                            "pack"
                        );
                        ValidateIntegerSize(size, "pack");
                        PackInteger(
                            args,
                            ref argIndex,
                            c,
                            buffer: ref buffer,
                            capacity: ref capacity,
                            writePos: ref writePos,
                            size,
                            littleEndian
                        );
                        break;
                    }

                    case 'f': // Float
                    {
                        double value = GetNumberArg(args, argIndex++, "pack");
                        float floatVal = (float)value;
                        EnsureCapacity(ref buffer, ref capacity, writePos, 4);
                        WriteFloat(buffer, ref writePos, floatVal, littleEndian);
                        break;
                    }

                    case 'd': // Double
                    case 'n': // lua_Number (same as double)
                    {
                        double value = GetNumberArg(args, argIndex++, "pack");
                        EnsureCapacity(ref buffer, ref capacity, writePos, 8);
                        WriteDouble(buffer, ref writePos, value, littleEndian);
                        break;
                    }

                    case 'c': // Fixed-size string
                    {
                        long longSize = ParseRequiredSize(fmt, ref i, wideNumerals);
                        if (longSize > int.MaxValue)
                        {
                            throw ScriptRuntimeException.BadArgument(
                                0,
                                "pack",
                                "format result too large"
                            );
                        }

                        int size = (int)longSize;
                        int argumentIndex = argIndex;
                        string str = GetStringArg(args, argIndex++, "pack");
                        if (str.Length > size)
                        {
                            throw ScriptRuntimeException.BadArgument(
                                argumentIndex,
                                "pack",
                                "string longer than given size"
                            );
                        }
                        EnsureCapacity(ref buffer, ref capacity, writePos, size);
                        WriteStringBytes(buffer, ref writePos, str);
                        // Pad with zeros
                        int padCount = size - str.Length;
                        for (int pad = 0; pad < padCount; pad++)
                        {
                            buffer[writePos++] = 0;
                        }
                        break;
                    }

                    case 'z': // Zero-terminated string
                    {
                        int argumentIndex = argIndex;
                        string str = GetStringArg(args, argIndex++, "pack");
                        if (ContainsNullChar(str))
                        {
                            throw ScriptRuntimeException.BadArgument(
                                argumentIndex,
                                "pack",
                                "string contains zeros"
                            );
                        }
                        EnsureCapacity(ref buffer, ref capacity, writePos, str.Length + 1);
                        WriteStringBytes(buffer, ref writePos, str);
                        buffer[writePos++] = 0;
                        break;
                    }

                    case 's': // Length-prefixed string
                    {
                        int size = ParseOptionalSize(fmt, ref i, NativeSizeT, wideNumerals, "pack");
                        ValidateIntegerSize(size, "pack");
                        int argumentIndex = argIndex;
                        string str = GetStringArg(args, argIndex++, "pack");
                        long length = str.Length;
                        if (size < LuaIntegerSize && (ulong)length >= (1UL << (size * 8)))
                        {
                            throw ScriptRuntimeException.BadArgument(
                                argumentIndex,
                                "pack",
                                "string length does not fit in given size"
                            );
                        }
                        EnsureCapacity(ref buffer, ref capacity, writePos, size + str.Length);
                        WriteInteger(buffer, ref writePos, length, size, littleEndian);
                        WriteStringBytes(buffer, ref writePos, str);
                        break;
                    }

                    case 'x': // Padding byte
                        EnsureCapacity(ref buffer, ref capacity, writePos, 1);
                        buffer[writePos++] = 0;
                        break;

                    case 'X': // Alignment padding
                    {
                        int alignSize = ParseAlignmentSource(fmt, ref i, "pack", wideNumerals);
                        int alignment = ComputeAlignment(alignSize, maxAlignment, "pack");
                        int padding = (alignment - (writePos % alignment)) % alignment;
                        EnsureCapacity(ref buffer, ref capacity, writePos, padding);
                        for (int p = 0; p < padding; p++)
                        {
                            buffer[writePos++] = 0;
                        }
                        break;
                    }

                    case ' ':
                        // Ignored
                        break;

                    default:
                        throw new ScriptRuntimeException(
                            ZString.Concat("invalid format option '", c, "'")
                        );
                }
            }

            // Convert bytes to a Lua string (ISO-8859-1 encoding where each byte = one char)
            return LuaValue.NewString(BytesToLuaString(buffer, writePos));
        }

        /// <summary>
        /// Implements Lua `string.unpack`, returning the unpacked values from a binary string.
        /// Available in Lua 5.3+.
        /// </summary>
        [Preserve]
        [NovaSharpModuleMethod(Name = "unpack")]
        private static LuaValue Unpack(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args
        )
        {
            LuaVersionGuard.ThrowIfUnavailable(
                executionContext.Script.CompatibilityVersion,
                LuaCompatibilityVersion.Lua53,
                "string.unpack"
            );

            LuaValue fmtArg = args.AsType(executionContext, 0, "unpack", DataType.String, false);
            LuaValue dataArg = args.AsType(executionContext, 1, "unpack", DataType.String, false);
            LuaValue suppliedPosition = args[2];
            LuaValue posArg;
            if (suppliedPosition.Type == DataType.String)
            {
                posArg = LuaNumber.TryParse(
                    suppliedPosition.String,
                    executionContext.Script.CompatibilityVersion,
                    out LuaNumber parsedPosition
                )
                    ? LuaValue.NewNumber(parsedPosition)
                    : suppliedPosition.CheckType(
                        "unpack",
                        DataType.Number,
                        2,
                        TypeValidationOptions.None
                    );
            }
            else
            {
                posArg = args.AsType(2, "unpack", DataType.Number, true);
            }

            string fmt = fmtArg.String;
            string data = dataArg.String;
            int pos = ResolveUnpackPosition(
                executionContext.Script.CompatibilityVersion,
                posArg,
                data.Length
            );

            // Estimate result count based on format - use pooled LuaValue array
            int estimatedResults = EstimateResultCount(fmt);
            using PooledResource<LuaValue[]> pooled = DynValueArrayPool.Get(
                Math.Max(estimatedResults + 1, MaxResultsCapacity),
                out LuaValue[] resultsBuffer
            );
            int resultCount = 0;
            int resultsCapacity = resultsBuffer.Length;

            bool littleEndian = BitConverter.IsLittleEndian;
            int maxAlignment = DefaultAlignment;
            // Lua 5.3 reads a 'z' string to the end of the data when no terminator is
            // present; 5.4+ raises "unfinished string for format 'z'".
            LuaCompatibilityVersion resolvedVersion = LuaVersionDefaults.Resolve(
                executionContext.Script.CompatibilityVersion
            );
            bool requireZeroTerminator = resolvedVersion >= LuaCompatibilityVersion.Lua54;
            bool wideNumerals = resolvedVersion >= LuaCompatibilityVersion.Lua55;

            for (int i = 0; i < fmt.Length; i++)
            {
                char c = fmt[i];

                switch (c)
                {
                    case '<':
                        littleEndian = true;
                        break;

                    case '>':
                        littleEndian = false;
                        break;

                    case '=':
                        littleEndian = BitConverter.IsLittleEndian;
                        break;

                    case '!':
                        maxAlignment = ParseOptionalSize(
                            fmt,
                            ref i,
                            DefaultAlignment,
                            wideNumerals,
                            "unpack"
                        );
                        break;

                    case 'b': // Signed byte
                    case 'B': // Unsigned byte
                    case 'h': // Signed short
                    case 'H': // Unsigned short
                    case 'l': // Signed long
                    case 'L': // Unsigned long
                    case 'j': // lua_Integer
                    case 'J': // lua_Unsigned
                    case 'T': // size_t
                        ReadUnpackedInteger(
                            c,
                            data,
                            ref pos,
                            littleEndian,
                            ref resultsBuffer,
                            ref resultCount,
                            ref resultsCapacity
                        );
                        break;

                    case 'i': // Signed int with optional size
                    case 'I': // Unsigned int with optional size
                    {
                        int size = ParseOptionalSize(
                            fmt,
                            ref i,
                            NativeIntSize,
                            wideNumerals,
                            "unpack"
                        );
                        ValidateIntegerSize(size, "unpack");
                        CheckAvailable(data, pos, size);
                        EnsureResultsCapacity(ref resultsBuffer, resultCount, ref resultsCapacity);
                        resultsBuffer[resultCount++] = CreateUnpackedInteger(
                            data,
                            ref pos,
                            size,
                            littleEndian,
                            c == 'I'
                        );
                        break;
                    }

                    case 'f': // Float
                        CheckAvailable(data, pos, 4);
                        EnsureResultsCapacity(ref resultsBuffer, resultCount, ref resultsCapacity);
                        resultsBuffer[resultCount++] = LuaValue.NewNumber(
                            ReadFloat(data, ref pos, littleEndian)
                        );
                        break;

                    case 'd': // Double
                    case 'n': // lua_Number
                        CheckAvailable(data, pos, 8);
                        EnsureResultsCapacity(ref resultsBuffer, resultCount, ref resultsCapacity);
                        resultsBuffer[resultCount++] = LuaValue.NewNumber(
                            ReadDouble(data, ref pos, littleEndian)
                        );
                        break;

                    case 'c': // Fixed-size string
                    {
                        long longSize = ParseRequiredSize(fmt, ref i, wideNumerals);
                        if (longSize > int.MaxValue)
                        {
                            throw ScriptRuntimeException.BadArgument(
                                1,
                                "unpack",
                                "data string too short"
                            );
                        }

                        int size = (int)longSize;
                        CheckAvailable(data, pos, size);
                        EnsureResultsCapacity(ref resultsBuffer, resultCount, ref resultsCapacity);
                        resultsBuffer[resultCount++] = LuaValue.NewString(
                            data.Substring(pos, size)
                        );
                        pos += size;
                        break;
                    }

                    case 'z': // Zero-terminated string
                    {
                        if (pos > data.Length)
                        {
                            throw ScriptRuntimeException.BadArgument(
                                1,
                                "unpack",
                                "data string too short"
                            );
                        }

                        int nullPos = pos < data.Length ? data.IndexOf('\0', pos) : -1;
                        string value;
                        if (nullPos < 0)
                        {
                            if (requireZeroTerminator)
                            {
                                throw ScriptRuntimeException.BadArgument(
                                    1,
                                    "unpack",
                                    "unfinished string for format 'z'"
                                );
                            }

                            // Lua 5.3 reads an unterminated field to the end of the data and
                            // advances one past it, so a following field reports a short data
                            // string instead of reading stale bytes.
                            value = data.Substring(pos);
                            pos = data.Length + 1;
                        }
                        else
                        {
                            value = data.Substring(pos, nullPos - pos);
                            pos = nullPos + 1;
                        }

                        EnsureResultsCapacity(ref resultsBuffer, resultCount, ref resultsCapacity);
                        resultsBuffer[resultCount++] = LuaValue.NewString(value);
                        break;
                    }

                    case 's': // Length-prefixed string
                    {
                        int size = ParseOptionalSize(
                            fmt,
                            ref i,
                            NativeSizeT,
                            wideNumerals,
                            "unpack"
                        );
                        ValidateIntegerSize(size, "unpack");
                        CheckAvailable(data, pos, size);

                        // Reference Lua reads the prefix with unpackInt, so a width wider than
                        // lua_Integer is rejected before the (int) cast could wrap it into a
                        // bogus in-range length.
                        long length = ReadLengthPrefix(data, ref pos, size, littleEndian);
                        if (length < 0 || length > int.MaxValue)
                        {
                            if (!requireZeroTerminator)
                            {
                                // Lua 5.3 only reaches its allocation path when the
                                // unsigned body offset plus length wraps; otherwise the
                                // bound check reports the shorter data string.
                                ulong unsignedLength = unchecked((ulong)length);
                                ulong bodyEnd = unchecked(unsignedLength + (ulong)pos);
                                if (bodyEnd < unsignedLength)
                                {
                                    throw new ScriptRuntimeException(
                                        "memory allocation error: block too big"
                                    );
                                }
                            }

                            throw ScriptRuntimeException.BadArgument(
                                1,
                                "unpack",
                                "data string too short"
                            );
                        }
                        CheckAvailable(data, pos, (int)length);
                        EnsureResultsCapacity(ref resultsBuffer, resultCount, ref resultsCapacity);
                        resultsBuffer[resultCount++] = LuaValue.NewString(
                            data.Substring(pos, (int)length)
                        );
                        pos += (int)length;
                        break;
                    }

                    case 'x': // Skip padding byte
                        CheckAvailable(data, pos, 1);
                        pos++;
                        break;

                    case 'X': // Alignment skip
                    {
                        int alignSize = ParseAlignmentSource(fmt, ref i, "unpack", wideNumerals);
                        int alignment = ComputeAlignment(alignSize, maxAlignment, "unpack");
                        int padding = (alignment - (pos % alignment)) % alignment;
                        CheckAvailable(data, pos, padding);
                        pos += padding;
                        break;
                    }

                    case ' ':
                        // Ignored
                        break;

                    default:
                        throw new ScriptRuntimeException(
                            ZString.Concat("invalid format option '", c, "'")
                        );
                }
            }

            // Add the final position (1-based)
            EnsureResultsCapacity(ref resultsBuffer, resultCount, ref resultsCapacity);
            resultsBuffer[resultCount++] = LuaValue.NewNumber(pos + 1);

            // Create final results array
            LuaValue[] finalResults = new LuaValue[resultCount];
            Array.Copy(resultsBuffer, finalResults, resultCount);
            return LuaValue.NewTuple(finalResults);
        }

        private static int ResolveUnpackPosition(
            LuaCompatibilityVersion version,
            LuaValue positionArgument,
            int dataLength
        )
        {
            if (positionArgument.IsNil)
            {
                return 0;
            }

            long requested = LuaNumberHelpers.ToLongWithValidation(
                version,
                positionArgument,
                "unpack",
                3
            );
            long oneBasedPosition;
            if (requested > 0)
            {
                oneBasedPosition = requested;
            }
            else if (requested < 0 && requested >= -(long)dataLength)
            {
                oneBasedPosition = dataLength + requested + 1L;
            }
            else if (LuaVersionDefaults.Resolve(version) >= LuaCompatibilityVersion.Lua54)
            {
                // Lua 5.4's posrelatI clamps zero and positions before the string to 1.
                oneBasedPosition = 1;
            }
            else
            {
                // Lua 5.3's posrelat maps positions before the string to zero, which fails
                // the subsequent one-based position check.
                oneBasedPosition = 0;
            }

            if (oneBasedPosition < 1 || oneBasedPosition > (long)dataLength + 1L)
            {
                throw ScriptRuntimeException.BadArgument(
                    2,
                    "unpack",
                    "initial position out of string"
                );
            }

            return (int)(oneBasedPosition - 1L);
        }

        /// <summary>
        /// Implements Lua `string.packsize`, returning the size of the packed format.
        /// Available in Lua 5.3+.
        /// </summary>
        [Preserve]
        [NovaSharpModuleMethod(Name = "packsize")]
        private static LuaValue PackSize(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args
        )
        {
            LuaVersionGuard.ThrowIfUnavailable(
                executionContext.Script.CompatibilityVersion,
                LuaCompatibilityVersion.Lua53,
                "string.packsize"
            );

            LuaValue fmtArg = args.AsType(executionContext, 0, "packsize", DataType.String, false);
            string fmt = fmtArg.String;

            bool wideNumerals =
                LuaVersionDefaults.Resolve(executionContext.Script.CompatibilityVersion)
                >= LuaCompatibilityVersion.Lua55;
            long size = 0;
            int maxAlignment = DefaultAlignment;

            for (int i = 0; i < fmt.Length; i++)
            {
                char c = fmt[i];

                switch (c)
                {
                    case '<':
                    case '>':
                    case '=':
                        // Endianness doesn't affect size
                        break;

                    case '!':
                        maxAlignment = ParseOptionalSize(
                            fmt,
                            ref i,
                            DefaultAlignment,
                            wideNumerals,
                            "packsize"
                        );
                        break;

                    case 'b':
                    case 'B':
                        size = AddFormatSize(
                            size,
                            1,
                            0,
                            wideNumerals ? long.MaxValue : int.MaxValue,
                            "packsize"
                        );
                        break;

                    case 'h':
                    case 'H':
                        size = AddFormatSize(
                            size,
                            NativeShortSize,
                            0,
                            wideNumerals ? long.MaxValue : int.MaxValue,
                            "packsize"
                        );
                        break;

                    case 'l':
                    case 'L':
                        size = AddFormatSize(
                            size,
                            NativeLongSize,
                            0,
                            wideNumerals ? long.MaxValue : int.MaxValue,
                            "packsize"
                        );
                        break;

                    case 'j':
                    case 'J':
                        size = AddFormatSize(
                            size,
                            LuaIntegerSize,
                            0,
                            wideNumerals ? long.MaxValue : int.MaxValue,
                            "packsize"
                        );
                        break;

                    case 'T':
                        size = AddFormatSize(
                            size,
                            NativeSizeT,
                            0,
                            wideNumerals ? long.MaxValue : int.MaxValue,
                            "packsize"
                        );
                        break;

                    case 'i':
                    case 'I':
                    {
                        int intSize = ParseOptionalSize(
                            fmt,
                            ref i,
                            NativeIntSize,
                            wideNumerals,
                            "packsize"
                        );
                        ValidateIntegerSize(intSize, "packsize");
                        size = AddFormatSize(
                            size,
                            intSize,
                            0,
                            wideNumerals ? long.MaxValue : int.MaxValue,
                            "packsize"
                        );
                        break;
                    }

                    case 'f':
                        size = AddFormatSize(
                            size,
                            4,
                            0,
                            wideNumerals ? long.MaxValue : int.MaxValue,
                            "packsize"
                        );
                        break;

                    case 'd':
                    case 'n':
                        size = AddFormatSize(
                            size,
                            8,
                            0,
                            wideNumerals ? long.MaxValue : int.MaxValue,
                            "packsize"
                        );
                        break;

                    case 'c':
                    {
                        long strSize = ParseRequiredSize(fmt, ref i, wideNumerals);
                        size = AddFormatSize(
                            size,
                            strSize,
                            0,
                            wideNumerals ? long.MaxValue : int.MaxValue,
                            "packsize"
                        );
                        break;
                    }

                    case 's':
                    {
                        // Parse the width first so an out-of-range size reports the same
                        // "integral size" error reference Lua raises before packsize
                        // rejects the variable-length format.
                        int prefixSize = ParseOptionalSize(
                            fmt,
                            ref i,
                            NativeSizeT,
                            wideNumerals,
                            "packsize"
                        );
                        _ = prefixSize;
                        throw ScriptRuntimeException.BadArgument(
                            0,
                            "packsize",
                            "variable-length format"
                        );
                    }

                    case 'z':
                        // 'z' has no width operand; a following digit is the next option.
                        throw ScriptRuntimeException.BadArgument(
                            0,
                            "packsize",
                            "variable-length format"
                        );

                    case 'x':
                        size = AddFormatSize(
                            size,
                            1,
                            0,
                            wideNumerals ? long.MaxValue : int.MaxValue,
                            "packsize"
                        );
                        break;

                    case 'X':
                    {
                        int alignSize = ParseAlignmentSource(fmt, ref i, "packsize", wideNumerals);
                        int alignment = ComputeAlignment(alignSize, maxAlignment, "packsize");
                        int padding = (int)((alignment - (size % alignment)) % alignment);
                        size = AddFormatSize(
                            size,
                            padding,
                            0,
                            wideNumerals ? long.MaxValue : int.MaxValue,
                            "packsize"
                        );
                        break;
                    }

                    case ' ':
                        // Ignored
                        break;

                    default:
                        throw new ScriptRuntimeException(
                            ZString.Concat("invalid format option '", c, "'")
                        );
                }
            }

            return LuaValue.NewInteger(size);
        }

        #region Helper Methods

        /// <summary>
        /// Estimates the buffer size needed for a pack operation based on format string.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int EstimatePackSize(string fmt, int argCount)
        {
            // Quick estimate: 8 bytes per argument plus some overhead for alignment
            int estimate = argCount * 8 + 16;
            // Add extra for potential strings
            return Math.Max(estimate, InitialBufferSize);
        }

        /// <summary>
        /// Estimates the number of results from an unpack operation.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int EstimateResultCount(string fmt)
        {
            int count = 0;
            for (int i = 0; i < fmt.Length; i++)
            {
                char c = fmt[i];
                // Count format specifiers that produce results
                if (
                    c == 'b'
                    || c == 'B'
                    || c == 'h'
                    || c == 'H'
                    || c == 'l'
                    || c == 'L'
                    || c == 'j'
                    || c == 'J'
                    || c == 'T'
                    || c == 'i'
                    || c == 'I'
                    || c == 'f'
                    || c == 'd'
                    || c == 'n'
                    || c == 'c'
                    || c == 'z'
                    || c == 's'
                )
                {
                    count++;
                }
            }
            return count + 1; // +1 for final position
        }

        /// <summary>
        /// Ensures the buffer has enough capacity, growing if needed.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void EnsureCapacity(
            ref byte[] buffer,
            ref int capacity,
            int writePos,
            int needed
        )
        {
            int requiredSize = writePos + needed;
            if (requiredSize < 0)
            {
                throw ScriptRuntimeException.BadArgument(0, "pack", "format result too large");
            }

            if (requiredSize <= capacity)
            {
                return;
            }

            // Need to grow the buffer
            int newSize = Math.Max(capacity * 2, requiredSize);
            byte[] newBuffer = ArrayPool<byte>.Shared.Rent(newSize);
            Buffer.BlockCopy(buffer, 0, newBuffer, 0, writePos);
            ArrayPool<byte>.Shared.Return(buffer, clearArray: false);
            buffer = newBuffer;
            capacity = newBuffer.Length;
        }

        /// <summary>
        /// Ensures the results buffer has enough capacity.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void EnsureResultsCapacity(
            ref LuaValue[] results,
            int count,
            ref int capacity
        )
        {
            if (count < capacity)
            {
                return;
            }

            // Need to grow - allocate a larger array
            int newSize = capacity * 2;
            LuaValue[] newResults = new LuaValue[newSize];
            Array.Copy(results, newResults, count);
            results = newResults;
            capacity = newSize;
        }

        /// <summary>
        /// Parses an optional decimal size, mirroring reference Lua's <c>getnum</c>: digits
        /// are read as a raw value, then <see cref="ValidateIntegerSize"/> applies the
        /// <c>[1,16]</c> limit. A missing numeral means "use the default".
        /// </summary>
        private static int ParseOptionalSize(
            string fmt,
            ref int index,
            int defaultSize,
            bool wideNumerals,
            string funcName
        )
        {
            bool hasDigits = false;
            long size = ParseNumeral(fmt, ref index, ref hasDigits, wideNumerals);
            if (!hasDigits)
            {
                return defaultSize;
            }

            ValidateIntegerSize(size, funcName);
            return (int)size;
        }

        /// <summary>
        /// Parses the <c>c</c> size, mirroring reference Lua's <c>getnum(fmt, -1)</c>.
        /// Unlike the width-bearing options, <c>c0</c> is legal.
        /// </summary>
        private static long ParseRequiredSize(string fmt, ref int index, bool wideNumerals)
        {
            bool hasDigits = false;
            long size = ParseNumeral(fmt, ref index, ref hasDigits, wideNumerals);
            if (!hasDigits)
            {
                throw new ScriptRuntimeException("missing size for format option 'c'");
            }

            return size;
        }

        /// <summary>
        /// Accumulates a pack/packsize contribution, mirroring reference Lua's
        /// <c>totalsize &lt;= MAXSIZE - size</c> guard so an oversized format cannot wrap.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static long AddFormatSize(
            long total,
            long size,
            int alignment,
            long maxTotal,
            string funcName
        )
        {
            long contribution = size + alignment;
            if (contribution < 0 || total > maxTotal - contribution)
            {
                throw ScriptRuntimeException.BadArgument(0, funcName, "format result too large");
            }

            return total + contribution;
        }

        private static long ParseNumeral(
            string fmt,
            ref int index,
            ref bool hasDigits,
            bool wideNumerals
        )
        {
            // Mirrors reference Lua's getnum do-while: consume a digit, then stop when the
            // accumulated value exceeds the profile's numeral limit so the remaining digits
            // are read as format options. Lua 5.3/5.4 cap at (INT_MAX - 9) / 10; Lua 5.5's
            // size_t limit maps onto the long range that NovaSharp's format sizes use.
            long maxNumeral = wideNumerals ? (long.MaxValue - 9) / 10 : (int.MaxValue - 9) / 10;
            long size = 0;
            while (index + 1 < fmt.Length && char.IsDigit(fmt[index + 1]))
            {
                hasDigits = true;
                int digit = fmt[++index] - '0';
                if (size > (long.MaxValue - digit) / 10)
                {
                    break;
                }

                size = (size * 10) + digit;
                if (size > maxNumeral)
                {
                    break;
                }
            }

            return size;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ValidateIntegerSize(long size, string funcName)
        {
            if (size < 1 || size > MaxStringPackSize)
            {
                throw ScriptRuntimeException.BadArgument(
                    0,
                    funcName,
                    ZString.Concat(
                        "integral size (",
                        size,
                        ") out of limits [1,",
                        MaxStringPackSize,
                        "]"
                    )
                );
            }
        }

        /// <summary>
        /// Resolves the fixed byte width for a single-character integer format option.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int GetFixedFormatSize(char format)
        {
            switch (format)
            {
                case 'b':
                case 'B':
                    return 1;
                case 'h':
                case 'H':
                    return NativeShortSize;
                case 'l':
                case 'L':
                    return NativeLongSize;
                case 'j':
                case 'J':
                    return LuaIntegerSize;
                case 'T':
                    return NativeSizeT;
                default:
                    throw new InternalErrorException(
                        "Unexpected fixed-width integer format option"
                    );
            }
        }

        /// <summary>
        /// Gets whether an integer format option packs an unsigned value.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsUnsignedFormatOption(char format)
        {
            // 'B' (unsigned byte), 'H' (unsigned short), 'L' (unsigned long),
            // 'J' (lua_Unsigned), 'T' (size_t), and 'I[n]' share the unsigned path.
            return format == 'B'
                || format == 'H'
                || format == 'L'
                || format == 'J'
                || format == 'T'
                || format == 'I';
        }

        /// <summary>
        /// Packs one integer field with Lua's exact range checks and bit pattern.
        /// </summary>
        /// <remarks>
        /// Lua encodes signed fields (<c>b</c>, <c>h</c>, <c>i</c>, <c>l</c>, <c>j</c>) by checking
        /// <c>-(1 &lt;&lt; (8 * size - 1)) &lt;= n &lt; (1 &lt;&lt; (8 * size - 1))</c> only when the
        /// field is narrower than <c>lua_Integer</c>, then writing the value's two's-complement
        /// bytes. Unsigned fields (<c>B</c>, <c>H</c>, <c>I</c>, <c>L</c>, <c>J</c>, <c>T</c>) check
        /// <c>(lua_Unsigned)n &lt; (1 &lt;&lt; (8 * size))</c> only when narrower than
        /// <c>lua_Integer</c>; a full-width field therefore accepts any <c>lua_Integer</c>,
        /// including negatives, and preserves its exact bit pattern.
        /// </remarks>
        private static void PackInteger(
            in CallbackArgumentsView args,
            ref int argIndex,
            char format,
            ref byte[] buffer,
            ref int capacity,
            ref int writePos,
            int size,
            bool littleEndian
        )
        {
            int argumentIndex = argIndex;
            long value = GetIntegerArg(args, argIndex, "pack");
            argIndex++;

            bool isUnsigned = IsUnsignedFormatOption(format);
            ValidatePackRange(value, size, isUnsigned, argumentIndex);

            EnsureCapacity(ref buffer, ref capacity, writePos, size);
            WriteInteger(
                buffer,
                ref writePos,
                value,
                size,
                littleEndian,
                signExtend: !isUnsigned && value < 0
            );
        }

        private static void ValidatePackRange(
            long value,
            int size,
            bool isUnsigned,
            int argumentIndex
        )
        {
            if (isUnsigned)
            {
                // Lua compares the value cast to lua_Unsigned against 1 << (8 * size)
                // only when the field is narrower than lua_Integer. A full-width field
                // accepts every lua_Integer and keeps its two's-complement bytes.
                if (size >= LuaIntegerSize)
                {
                    return;
                }

                if (value < 0 || (ulong)value >= (1UL << (size * 8)))
                {
                    throw ScriptRuntimeException.BadArgument(
                        argumentIndex,
                        "pack",
                        "unsigned overflow"
                    );
                }

                return;
            }

            if (size >= LuaIntegerSize)
            {
                return;
            }

            long limit = 1L << ((size * 8) - 1);
            if (value < -limit || value >= limit)
            {
                throw ScriptRuntimeException.BadArgument(argumentIndex, "pack", "integer overflow");
            }
        }

        /// <summary>
        /// Reads one fixed-width unpacked integer as a Lua integer value.
        /// </summary>
        private static void ReadUnpackedInteger(
            char format,
            string data,
            ref int pos,
            bool littleEndian,
            ref LuaValue[] results,
            ref int resultCount,
            ref int resultsCapacity
        )
        {
            int size = GetFixedFormatSize(format);
            CheckAvailable(data, pos, size);
            EnsureResultsCapacity(ref results, resultCount, ref resultsCapacity);
            results[resultCount++] = CreateUnpackedInteger(
                data,
                ref pos,
                size,
                littleEndian,
                format == 'T' || IsUnsignedFormatOption(format)
            );
        }

        /// <summary>
        /// Reads <paramref name="size"/> bytes as a Lua integer, matching the reference
        /// <c>unpackint</c> rules for sign extension and out-of-range rejection.
        /// </summary>
        private static LuaValue CreateUnpackedInteger(
            string data,
            ref int pos,
            int size,
            bool littleEndian,
            bool isUnsigned = false
        )
        {
            CheckAvailable(data, pos, size);

            ulong value = 0;
            int limit = size < 8 ? size : 8;
            for (int significance = 0; significance < limit; significance++)
            {
                int offset = littleEndian ? significance : (size - 1 - significance);
                value |= (ulong)(byte)data[pos + offset] << (significance * 8);
            }

            pos += size;

            if (size < 8)
            {
                if (isUnsigned)
                {
                    return LuaValue.FromInteger(unchecked((long)value));
                }

                // Sign-extend a signed field narrower than lua_Integer.
                int shift = (8 - size) * 8;
                return LuaValue.FromInteger(unchecked((long)value << shift) >> shift);
            }

            // Fields at least lua_Integer wide must have a pure sign/zero extension in
            // every octet above the low 64 bits, exactly as reference Lua's unpackint.
            byte extension = 0;
            if (!isUnsigned && (value & 0x8000000000000000UL) != 0)
            {
                extension = 0xFF;
            }

            for (int index = 8; index < size; index++)
            {
                byte octet = littleEndian
                    ? (byte)data[pos - size + index]
                    : (byte)data[pos - size + (size - 1 - index)];
                if (octet != extension)
                {
                    throw new ScriptRuntimeException(
                        ZString.Concat(size, "-byte integer does not fit into Lua Integer")
                    );
                }
            }

            return LuaValue.FromInteger(unchecked((long)value));
        }

        private static long GetIntegerArg(in CallbackArgumentsView args, int index, string funcName)
        {
            // Reference Lua reads these arguments with luaL_checkinteger, which reports a
            // missing argument as "got nil" rather than "got no value".
            if (index >= args.Count)
            {
                throw ScriptRuntimeException.BadArgument(
                    index,
                    funcName,
                    "number expected, got nil"
                );
            }

            LuaValue arg = args.AsType(index, funcName, DataType.Number, false);
            LuaNumber num = arg.LuaNumber;

            // Integer subtype always has integer representation
            if (num.IsInteger)
            {
                return num.AsInteger;
            }

            // Float subtype: check if it can be exactly converted
            double floatValue = num.AsFloat;

            // NaN and infinity cannot be integers
            if (double.IsNaN(floatValue) || double.IsInfinity(floatValue))
            {
                throw new ScriptRuntimeException(
                    ZString.Concat(
                        "bad argument #",
                        index + 1,
                        " to '",
                        funcName,
                        "' (number has no integer representation)"
                    )
                );
            }

            // Check if it's a whole number
            double floored = Math.Floor(floatValue);
            if (floored != floatValue)
            {
                throw new ScriptRuntimeException(
                    ZString.Concat(
                        "bad argument #",
                        index + 1,
                        " to '",
                        funcName,
                        "' (number has no integer representation)"
                    )
                );
            }

            // Check valid range for long
            const double TwoPow63 = 9223372036854775808.0;
            if (floatValue < -TwoPow63 || floatValue >= TwoPow63)
            {
                throw new ScriptRuntimeException(
                    ZString.Concat(
                        "bad argument #",
                        index + 1,
                        " to '",
                        funcName,
                        "' (number has no integer representation)"
                    )
                );
            }

            return (long)floatValue;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static double GetNumberArg(
            in CallbackArgumentsView args,
            int index,
            string funcName
        )
        {
            LuaValue arg = args.AsType(index, funcName, DataType.Number, false);
            return arg.Number;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static string GetStringArg(
            in CallbackArgumentsView args,
            int index,
            string funcName
        )
        {
            // Reference Lua reads pack strings with luaL_checklstring, which reports a
            // missing argument as "got nil" rather than "got no value".
            if (index >= args.Count)
            {
                throw ScriptRuntimeException.BadArgument(
                    index,
                    funcName,
                    "string expected, got nil"
                );
            }

            LuaValue arg = args.AsType(index, funcName, DataType.String, false);
            return arg.String;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void CheckAvailable(string data, int pos, int needed)
        {
            ThrowIfUnavailable(data, pos, needed);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void ThrowIfUnavailable(string data, int pos, int needed)
        {
            // Compare against the remaining length rather than adding, so a huge
            // length prefix cannot overflow into a negative "available" value.
            if ((uint)pos > (uint)data.Length || needed < 0 || needed > data.Length - pos)
            {
                throw ScriptRuntimeException.BadArgument(1, "unpack", "data string too short");
            }
        }

        /// <summary>
        /// Checks if a string contains the null character.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool ContainsNullChar(string str)
        {
            for (int i = 0; i < str.Length; i++)
            {
                if (str[i] == '\0')
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// Reads the option following <c>X</c> and returns its alignment, mirroring the
        /// reference validation in <c>getdetails</c>: a <c>c</c> option or a zero-size
        /// option cannot supply alignment.
        /// </summary>
        private static int ParseAlignmentSource(
            string fmt,
            ref int index,
            string funcName,
            bool wideNumerals
        )
        {
            if (index + 1 >= fmt.Length)
            {
                throw ScriptRuntimeException.BadArgument(
                    0,
                    funcName,
                    "invalid next option for option 'X'"
                );
            }

            char alignOp = fmt[++index];
            if (alignOp == 'c')
            {
                // Reference Lua parses the following option through getoption, so a
                // missing 'c' size is reported before the alignment source is rejected.
                _ = ParseRequiredSize(fmt, ref index, wideNumerals);
                throw ScriptRuntimeException.BadArgument(
                    0,
                    funcName,
                    "invalid next option for option 'X'"
                );
            }

            int alignSize = GetAlignmentSize(alignOp, fmt, ref index, funcName, wideNumerals);
            if (alignSize <= 0)
            {
                throw ScriptRuntimeException.BadArgument(
                    0,
                    funcName,
                    "invalid next option for option 'X'"
                );
            }

            return alignSize;
        }

        /// <summary>
        /// Enforces the reference alignment rules: clamp to the header maximum, reject
        /// non-power-of-two alignments, and report the padding needed to reach the boundary.
        /// </summary>
        private static int ComputeAlignment(int alignSize, int maxAlignment, string funcName)
        {
            if (alignSize <= 1)
            {
                return 1;
            }

            int alignment = Math.Min(alignSize, maxAlignment);
            if ((alignment & (alignment - 1)) != 0)
            {
                throw ScriptRuntimeException.BadArgument(
                    0,
                    funcName,
                    "format asks for alignment not power of 2"
                );
            }

            return alignment;
        }

        private static int GetAlignmentSize(
            char op,
            string fmt,
            ref int index,
            string funcName,
            bool wideNumerals
        )
        {
            switch (op)
            {
                case 'b':
                case 'B':
                    return 1;
                case 'h':
                case 'H':
                    return NativeShortSize;
                case 'l':
                case 'L':
                    return NativeLongSize;
                case 'j':
                case 'J':
                    return LuaIntegerSize;
                case 'T':
                    return NativeSizeT;
                case 'i':
                case 'I':
                    return ParseOptionalSize(fmt, ref index, NativeIntSize, wideNumerals, funcName);
                case 'f':
                    return 4;
                case 'd':
                case 'n':
                    return 8;
                default:
                    throw new ScriptRuntimeException(
                        ZString.Concat("invalid format option '", op, "'")
                    );
            }
        }

        /// <summary>
        /// Writes an integer value to the buffer in the specified endianness.
        /// </summary>
        /// <remarks>
        /// Matches reference Lua's <c>packint</c>: the value is shifted right as an unsigned
        /// 64-bit quantity so octets above the eighth are zero, then signed formats wider than
        /// <c>lua_Integer</c> overwrite those extra octets with <c>0xFF</c> to sign-extend.
        /// </remarks>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void WriteInteger(
            byte[] buffer,
            ref int writePos,
            long value,
            int byteCount,
            bool littleEndian,
            bool signExtend = false
        )
        {
            ulong bits = unchecked((ulong)value);
            for (int b = 0; b < byteCount; b++)
            {
                byte octet = b < 8 ? (byte)(bits >> (b * 8)) : (byte)0;
                int offset = littleEndian ? b : (byteCount - 1 - b);
                buffer[writePos + offset] = octet;
            }

            if (signExtend && byteCount > 8)
            {
                for (int b = 8; b < byteCount; b++)
                {
                    int offset = littleEndian ? b : (byteCount - 1 - b);
                    buffer[writePos + offset] = 0xFF;
                }
            }

            writePos += byteCount;
        }

        /// <summary>
        /// Writes a float value to the buffer using direct bit manipulation.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void WriteFloat(
            byte[] buffer,
            ref int writePos,
            float value,
            bool littleEndian
        )
        {
            // Use union struct to avoid byte[] allocation
            int intBits = FloatIntUnion.SingleToInt32Bits(value);
            if (BitConverter.IsLittleEndian != littleEndian)
            {
                intBits = ReverseBytes32(intBits);
            }
            if (littleEndian)
            {
                buffer[writePos++] = (byte)intBits;
                buffer[writePos++] = (byte)(intBits >> 8);
                buffer[writePos++] = (byte)(intBits >> 16);
                buffer[writePos++] = (byte)(intBits >> 24);
            }
            else
            {
                buffer[writePos++] = (byte)(intBits >> 24);
                buffer[writePos++] = (byte)(intBits >> 16);
                buffer[writePos++] = (byte)(intBits >> 8);
                buffer[writePos++] = (byte)intBits;
            }
        }

        /// <summary>
        /// Writes a double value to the buffer using direct bit manipulation.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void WriteDouble(
            byte[] buffer,
            ref int writePos,
            double value,
            bool littleEndian
        )
        {
            long longBits = BitConverter.DoubleToInt64Bits(value);
            if (BitConverter.IsLittleEndian != littleEndian)
            {
                longBits = ReverseBytes64(longBits);
            }
            if (littleEndian)
            {
                buffer[writePos++] = (byte)longBits;
                buffer[writePos++] = (byte)(longBits >> 8);
                buffer[writePos++] = (byte)(longBits >> 16);
                buffer[writePos++] = (byte)(longBits >> 24);
                buffer[writePos++] = (byte)(longBits >> 32);
                buffer[writePos++] = (byte)(longBits >> 40);
                buffer[writePos++] = (byte)(longBits >> 48);
                buffer[writePos++] = (byte)(longBits >> 56);
            }
            else
            {
                buffer[writePos++] = (byte)(longBits >> 56);
                buffer[writePos++] = (byte)(longBits >> 48);
                buffer[writePos++] = (byte)(longBits >> 40);
                buffer[writePos++] = (byte)(longBits >> 32);
                buffer[writePos++] = (byte)(longBits >> 24);
                buffer[writePos++] = (byte)(longBits >> 16);
                buffer[writePos++] = (byte)(longBits >> 8);
                buffer[writePos++] = (byte)longBits;
            }
        }

        /// <summary>
        /// Writes string bytes to buffer (ISO-8859-1 encoding where each char = one byte).
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void WriteStringBytes(byte[] buffer, ref int writePos, string str)
        {
            for (int j = 0; j < str.Length; j++)
            {
                buffer[writePos++] = (byte)str[j];
            }
        }

        /// <summary>
        /// Converts bytes to a Lua string (ISO-8859-1: each byte = one char with same value).
        /// Uses stackalloc for small strings to avoid allocation.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static string BytesToLuaString(byte[] bytes, int length)
        {
            if (length == 0)
            {
                return string.Empty;
            }

            // For small strings, use stackalloc to avoid char[] allocation
            if (length <= 256)
            {
                Span<char> chars = stackalloc char[length];
                for (int j = 0; j < length; j++)
                {
                    chars[j] = (char)bytes[j];
                }
                return new string(chars);
            }

            // For larger strings, use pooled char array
            using PooledResource<char[]> pooled = SystemArrayPool<char>.Get(
                length,
                clearOnReturn: false,
                out char[] charBuffer
            );
            for (int j = 0; j < length; j++)
            {
                charBuffer[j] = (char)bytes[j];
            }
            return new string(charBuffer, 0, length);
        }

        /// <summary>
        /// Reads a signed integer from the data string.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static long ReadSignedInteger(
            string data,
            ref int pos,
            int byteCount,
            bool littleEndian
        )
        {
            long result = 0;
            if (littleEndian)
            {
                for (int b = 0; b < byteCount; b++)
                {
                    result |= (long)(byte)data[pos++] << (b * 8);
                }
                // Sign extend if necessary
                if (byteCount < 8 && (result & (1L << (byteCount * 8 - 1))) != 0)
                {
                    result |= -1L << (byteCount * 8);
                }
            }
            else
            {
                for (int b = byteCount - 1; b >= 0; b--)
                {
                    result |= (long)(byte)data[pos++] << (b * 8);
                }
                // Sign extend if necessary
                if (byteCount < 8 && (result & (1L << (byteCount * 8 - 1))) != 0)
                {
                    result |= -1L << (byteCount * 8);
                }
            }
            return result;
        }

        /// <summary>
        /// Reads an unsigned integer from the data string.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static long ReadUnsignedInteger(
            string data,
            ref int pos,
            int byteCount,
            bool littleEndian
        )
        {
            long result = 0;
            if (littleEndian)
            {
                for (int b = 0; b < byteCount; b++)
                {
                    result |= (long)(byte)data[pos++] << (b * 8);
                }
            }
            else
            {
                for (int b = byteCount - 1; b >= 0; b--)
                {
                    result |= (long)(byte)data[pos++] << (b * 8);
                }
            }
            return result;
        }

        /// <summary>
        /// Reads an <c>s</c>/<c>I</c>-style unsigned length prefix that must fit a Lua integer.
        /// </summary>
        private static long ReadLengthPrefix(string data, ref int pos, int size, bool littleEndian)
        {
            CheckAvailable(data, pos, size);

            ulong value = 0;
            int limit = size < 8 ? size : 8;
            for (int significance = 0; significance < limit; significance++)
            {
                int offset = littleEndian ? significance : (size - 1 - significance);
                value |= (ulong)(byte)data[pos + offset] << (significance * 8);
            }

            for (int significance = 8; significance < size; significance++)
            {
                int offset = littleEndian ? significance : (size - 1 - significance);
                if ((byte)data[pos + offset] != 0)
                {
                    throw new ScriptRuntimeException(
                        ZString.Concat(size, "-byte integer does not fit into Lua Integer")
                    );
                }
            }

            pos += size;
            return unchecked((long)value);
        }

        /// <summary>
        /// Reads a float from the data string using direct bit manipulation.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static double ReadFloat(string data, ref int pos, bool littleEndian)
        {
            int intBits;
            if (littleEndian)
            {
                intBits =
                    (byte)data[pos++]
                    | ((byte)data[pos++] << 8)
                    | ((byte)data[pos++] << 16)
                    | ((byte)data[pos++] << 24);
            }
            else
            {
                intBits =
                    ((byte)data[pos++] << 24)
                    | ((byte)data[pos++] << 16)
                    | ((byte)data[pos++] << 8)
                    | (byte)data[pos++];
            }
            if (BitConverter.IsLittleEndian != littleEndian)
            {
                intBits = ReverseBytes32(intBits);
            }
            return FloatIntUnion.Int32BitsToSingle(intBits);
        }

        /// <summary>
        /// Reads a double from the data string using direct bit manipulation.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static double ReadDouble(string data, ref int pos, bool littleEndian)
        {
            long longBits;
            if (littleEndian)
            {
                longBits =
                    (byte)data[pos++]
                    | ((long)(byte)data[pos++] << 8)
                    | ((long)(byte)data[pos++] << 16)
                    | ((long)(byte)data[pos++] << 24)
                    | ((long)(byte)data[pos++] << 32)
                    | ((long)(byte)data[pos++] << 40)
                    | ((long)(byte)data[pos++] << 48)
                    | ((long)(byte)data[pos++] << 56);
            }
            else
            {
                longBits =
                    ((long)(byte)data[pos++] << 56)
                    | ((long)(byte)data[pos++] << 48)
                    | ((long)(byte)data[pos++] << 40)
                    | ((long)(byte)data[pos++] << 32)
                    | ((long)(byte)data[pos++] << 24)
                    | ((long)(byte)data[pos++] << 16)
                    | ((long)(byte)data[pos++] << 8)
                    | (byte)data[pos++];
            }
            if (BitConverter.IsLittleEndian != littleEndian)
            {
                longBits = ReverseBytes64(longBits);
            }
            return BitConverter.Int64BitsToDouble(longBits);
        }

        /// <summary>
        /// Reverses the byte order of a 32-bit integer.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int ReverseBytes32(int value)
        {
            return ((value & 0x000000FF) << 24)
                | ((value & 0x0000FF00) << 8)
                | ((value & 0x00FF0000) >> 8)
                | (int)((uint)(value & unchecked((int)0xFF000000)) >> 24);
        }

        /// <summary>
        /// Reverses the byte order of a 64-bit integer.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static long ReverseBytes64(long value)
        {
            return ((value & 0x00000000000000FFL) << 56)
                | ((value & 0x000000000000FF00L) << 40)
                | ((value & 0x0000000000FF0000L) << 24)
                | ((value & 0x00000000FF000000L) << 8)
                | ((value & 0x000000FF00000000L) >> 8)
                | ((value & 0x0000FF0000000000L) >> 24)
                | ((value & 0x00FF000000000000L) >> 40)
                | (long)((ulong)(value & unchecked((long)0xFF00000000000000L)) >> 56);
        }

        #endregion

        #region FloatIntUnion

        /// <summary>
        /// Union struct for converting between float and int without allocation.
        /// </summary>
        [System.Runtime.InteropServices.StructLayout(
            System.Runtime.InteropServices.LayoutKind.Explicit
        )]
        private struct FloatIntUnion
        {
            [System.Runtime.InteropServices.FieldOffset(0)]
            public float floatValue;

            [System.Runtime.InteropServices.FieldOffset(0)]
            public int intValue;

            /// <summary>
            /// Converts a float to its raw bit representation.
            /// </summary>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static int SingleToInt32Bits(float value)
            {
                FloatIntUnion union = default;
                union.floatValue = value;
                return union.intValue;
            }

            /// <summary>
            /// Converts raw bits to a float.
            /// </summary>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public static float Int32BitsToSingle(int value)
            {
                FloatIntUnion union = default;
                union.intValue = value;
                return union.floatValue;
            }
        }

        #endregion
    }
}
