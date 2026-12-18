namespace WallstopStudios.NovaSharp.Interpreter.Platforms
{
    using System;
    using System.IO;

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

            if (!IsAppend)
            {
                return stream;
            }

            if (!CanRead)
            {
                stream.Seek(0, SeekOrigin.End);
            }

            return new AppendFileStream(stream);
        }

        /// <summary>
        /// Parses a Lua open mode. Lua 5.2 and later use <c>l_checkmode</c>'s grammar: a
        /// <c>r</c>, <c>w</c>, or <c>a</c> starter, an optional <c>+</c>, then only optional
        /// <c>b</c> extensions. Lua 5.1 passes the mode to C <c>fopen</c>, so only the starter
        /// is validated and trailing modifiers are treated leniently.
        /// </summary>
        internal static bool TryParse(string mode, bool strict, out LuaFileOpenMode parsed)
        {
            parsed = default;
            if (string.IsNullOrEmpty(mode))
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
            if (strict)
            {
                if (index < mode.Length && mode[index] == '+')
                {
                    plus = true;
                    index++;
                }

                for (; index < mode.Length; index++)
                {
                    if (mode[index] != 'b')
                    {
                        return false;
                    }

                    binary = true;
                }
            }
            else
            {
                for (; index < mode.Length; index++)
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

            parsed = new LuaFileOpenMode(primary, plus, binary);
            return true;
        }

        internal static LuaFileOpenMode Parse(string mode)
        {
            if (mode == null)
            {
                throw new ArgumentNullException(nameof(mode));
            }

            if (!TryParse(mode, strict: false, out LuaFileOpenMode parsed))
            {
                throw new ArgumentException($"Invalid Lua file open mode '{mode}'.", nameof(mode));
            }

            return parsed;
        }
    }
}
