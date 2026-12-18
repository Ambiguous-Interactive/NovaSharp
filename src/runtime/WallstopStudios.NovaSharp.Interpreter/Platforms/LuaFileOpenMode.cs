namespace WallstopStudios.NovaSharp.Interpreter.Platforms
{
    using System;
    using System.IO;

    /// <summary>
    /// Grammar used to validate a Lua file-open mode.
    /// </summary>
    internal enum LuaFileOpenModeGrammar
    {
        Legacy51,
        Lua52,
        Lua53Plus,
    }

    /// <summary>
    /// Parsed Lua file-open mode. Both platform accessors share this parser so host file opens
    /// match reference <c>fopen</c> modes instead of diverging by platform.
    /// </summary>
    internal readonly struct LuaFileOpenMode
    {
        private readonly char _primary;
        private readonly bool _plus;
        private readonly bool _binary;

        private LuaFileOpenMode(char primary, bool plus, bool binary)
        {
            _primary = primary;
            _plus = plus;
            _binary = binary;
        }

        /// <summary>Gets whether the mode opens the file for reading.</summary>
        internal bool CanRead =>
            _primary == 'r' || (_primary == 'a' && _plus) || (_primary == 'w' && _plus);

        /// <summary>Gets whether the mode opens the file for writing.</summary>
        internal bool CanWrite => _primary != 'r' || _plus;

        /// <summary>Gets whether writes are forced to the end of the file.</summary>
        internal bool IsAppend => _primary == 'a';

        /// <summary>Gets whether the mode requests binary I/O.</summary>
        internal bool IsBinary => _binary;

        internal FileAccess Access
        {
            get
            {
                if (_plus)
                {
                    return FileAccess.ReadWrite;
                }

                return _primary == 'r' ? FileAccess.Read : FileAccess.Write;
            }
        }

        internal FileMode FileModeForOpen
        {
            get
            {
                if (_primary == 'r')
                {
                    return FileMode.Open;
                }

                if (_primary == 'w')
                {
                    return FileMode.Create;
                }

                return FileMode.OpenOrCreate;
            }
        }

        internal Stream OpenStream(string filename)
        {
            FileStream stream = new(
                filename,
                FileModeForOpen,
                Access,
                FileShare.ReadWrite | FileShare.Delete
            );

            try
            {
                if (!IsAppend)
                {
                    return stream;
                }

                if (!CanRead && stream.CanSeek)
                {
                    stream.Seek(0, SeekOrigin.End);
                }

                return new AppendFileStream(stream);
            }
            catch
            {
                stream.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Parses a Lua open mode. Lua 5.2 uses its single-<c>b</c> <c>l_checkmode</c>
        /// grammar, Lua 5.3+ allows repeated <c>b</c> modifiers, and Lua 5.1 passes the mode
        /// to C <c>fopen</c>, so only the starter is validated and trailing modifiers are
        /// treated leniently. Every version stops at the first embedded NUL, like C strings.
        /// </summary>
        internal static bool TryParse(
            string mode,
            LuaFileOpenModeGrammar grammar,
            out LuaFileOpenMode parsed
        )
        {
            parsed = default;
            if (string.IsNullOrEmpty(mode))
            {
                return false;
            }

            int length = mode.IndexOf('\0', StringComparison.Ordinal);
            if (length < 0)
            {
                length = mode.Length;
            }

            if (length == 0)
            {
                return false;
            }

            char primary = mode[0];
            if (primary != 'r' && primary != 'w' && primary != 'a')
            {
                return false;
            }

            bool plus = false;
            bool binary = false;
            int index = 1;
            if (grammar == LuaFileOpenModeGrammar.Legacy51)
            {
                for (; index < length; index++)
                {
                    char modifier = mode[index];
                    if (modifier == '+')
                    {
                        plus = true;
                    }
                    else if (modifier == 'b')
                    {
                        binary = true;
                    }
                }
            }
            else
            {
                if (index < length && mode[index] == '+')
                {
                    plus = true;
                    index++;
                }

                if (grammar == LuaFileOpenModeGrammar.Lua52)
                {
                    if (index < length)
                    {
                        if (mode[index] != 'b')
                        {
                            return false;
                        }

                        binary = true;
                        index++;
                    }

                    if (index != length)
                    {
                        return false;
                    }
                }
                else
                {
                    for (; index < length; index++)
                    {
                        if (mode[index] != 'b')
                        {
                            return false;
                        }

                        binary = true;
                    }
                }
            }

            parsed = new LuaFileOpenMode(primary, plus, binary);
            return true;
        }

        internal static LuaFileOpenMode Parse(string mode)
        {
            if (mode == null)
            {
                throw new ArgumentNullException(nameof(mode));
            }

            if (!TryParse(mode, LuaFileOpenModeGrammar.Legacy51, out LuaFileOpenMode parsed))
            {
                throw new ArgumentException($"Invalid Lua file open mode '{mode}'.", nameof(mode));
            }

            return parsed;
        }
    }
}
