namespace WallstopStudios.NovaSharp.Interpreter.Modding
{
    using System;
    using System.IO;
    using System.Text;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;

    /// <summary>
    /// Minimal strict JSON reader for <c>mod.json</c> manifests.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The manifest schema is three optional string properties. Using the full
    /// <c>System.Text.Json</c> stack for it forced every Unity consumer to ship that assembly
    /// and its dependency chain, so this reader implements only the JSON grammar the manifest
    /// needs and skips unknown values without materializing them.
    /// </para>
    /// <para>
    /// Accepted syntax matches the previous serializer configuration: comments are skipped,
    /// property names are matched case-insensitively, unknown properties of any JSON type are
    /// ignored, and duplicate keys keep the last value. Everything else stays strict: single
    /// quotes, trailing commas, unterminated comments or strings, and depth beyond
    /// <see cref="MaxDepth"/> are rejected with a positional diagnostic.
    /// </para>
    /// </remarks>
    internal static class ModManifestJson
    {
        private const int MaxDepth = 64;
        private const int InitialStreamBufferBytes = 4096;

        // Rejects invalid byte sequences instead of substituting U+FFFD, so a corrupt
        // manifest cannot silently rename a mod.
        private static readonly UTF8Encoding StrictUtf8 = new(
            encoderShouldEmitUTF8Identifier: false,
            throwOnInvalidBytes: true
        );

        private static readonly byte[] EmptyBytes = Array.Empty<byte>();

        /// <summary>
        /// Parses a manifest from JSON text, throwing <see cref="ArgumentException"/> when the
        /// text is empty and <see cref="InvalidDataException"/> when it is malformed.
        /// </summary>
        internal static ModManifest Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new ArgumentException("Manifest JSON cannot be empty.", nameof(json));
            }

            ValidateRawText(json);
            return new Reader(json).ReadManifest();
        }

        private static void ValidateRawText(string text)
        {
            for (int index = 0; index < text.Length; index++)
            {
                char character = text[index];
                if (char.IsHighSurrogate(character))
                {
                    if (index + 1 >= text.Length || !char.IsLowSurrogate(text[index + 1]))
                    {
                        throw new InvalidDataException(
                            "Manifest JSON contains an unpaired UTF-16 surrogate at character "
                                + index.ToString(System.Globalization.CultureInfo.InvariantCulture)
                                + "."
                        );
                    }

                    index++;
                }
                else if (char.IsLowSurrogate(character))
                {
                    throw new InvalidDataException(
                        "Manifest JSON contains an unpaired UTF-16 surrogate at character "
                            + index.ToString(System.Globalization.CultureInfo.InvariantCulture)
                            + "."
                    );
                }
            }
        }

        /// <summary>
        /// Parses a manifest from a UTF-8 stream.
        /// </summary>
        internal static ModManifest Load(Stream stream)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            byte[] first = ReadFirstSignificantBytes(stream, out int skipped);
            if (first.Length == 0)
            {
                throw new InvalidDataException("Manifest JSON resolved to an empty document.");
            }

            byte[] bytes = ReadAllBytes(stream, first);
            string text;
            try
            {
                text = StrictUtf8.GetString(bytes, 0, bytes.Length);
            }
            catch (DecoderFallbackException exception)
            {
                int character = skipped;
                if (exception.Index > 0 && exception.Index <= bytes.Length)
                {
                    character += Encoding.UTF8.GetString(bytes, 0, exception.Index).Length;
                }

                throw new InvalidDataException(
                    "Manifest JSON is not valid UTF-8 at character "
                        + character.ToString(System.Globalization.CultureInfo.InvariantCulture)
                        + "."
                );
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                throw new InvalidDataException("Manifest JSON resolved to an empty document.");
            }

            return new Reader(text, skipped).ReadManifest();
        }

        /// <summary>
        /// Consumes a UTF-8 BOM and leading JSON whitespace, returning the remaining
        /// bytes of the first block that contains a significant byte. Whitespace is
        /// dropped instead of buffered so a large prefix does not become part of the
        /// document string; its character length is reported through
        /// <paramref name="skipped"/> so diagnostics still point at the original stream.
        /// </summary>
        private static byte[] ReadFirstSignificantBytes(Stream stream, out int skipped)
        {
            skipped = 0;
            byte[] block = new byte[InitialStreamBufferBytes];
            int length = 0;
            bool firstBlock = true;

            while (true)
            {
                int read = stream.Read(block, length, block.Length - length);
                if (read <= 0)
                {
                    return EmptyBytes;
                }

                length += read;

                int start = 0;
                if (firstBlock)
                {
                    firstBlock = false;
                    while (length < 3)
                    {
                        int more = stream.Read(block, length, 3 - length);
                        if (more <= 0)
                        {
                            break;
                        }

                        length += more;
                    }

                    if (length >= 3 && block[0] == 0xEF && block[1] == 0xBB && block[2] == 0xBF)
                    {
                        start = 3;
                        skipped++;
                    }
                }

                for (int index = start; index < length; index++)
                {
                    if (IsJsonWhitespaceByte(block[index]))
                    {
                        skipped++;
                        continue;
                    }

                    byte[] buffered = new byte[length - index];
                    Array.Copy(block, index, buffered, 0, buffered.Length);
                    return buffered;
                }

                length = 0;
            }
        }

        private static bool IsJsonWhitespaceByte(int value)
        {
            return value == ' ' || value == '\t' || value == '\r' || value == '\n';
        }

        private static byte[] ReadAllBytes(Stream stream, byte[] first)
        {
            int capacity = InitialStreamBufferBytes;
            if (first.Length > capacity)
            {
                capacity = first.Length;
            }

            byte[] buffer = new byte[capacity];
            Array.Copy(first, buffer, first.Length);
            int length = first.Length;

            while (true)
            {
                if (length == buffer.Length)
                {
                    Array.Resize(ref buffer, buffer.Length * 2);
                }

                int read = stream.Read(buffer, length, buffer.Length - length);
                if (read <= 0)
                {
                    break;
                }

                length += read;
            }

            if (length != buffer.Length)
            {
                Array.Resize(ref buffer, length);
            }

            return buffer;
        }

        private sealed class Reader
        {
            private readonly string _text;
            private readonly int _baseOffset;
            private int _index;
            private int _depth = 1;

            internal Reader(string text, int baseOffset = 0)
            {
                _text = text;
                _baseOffset = baseOffset;
            }

            /// <summary>
            /// Reads the root manifest object, skipping unknown properties.
            /// </summary>
            internal ModManifest ReadManifest()
            {
                string name = null;
                string version = null;
                string compatibility = null;

                SkipTrivia();
                if (Peek() == 'n')
                {
                    // Matches the previous serializer contract: a bare null document resolves
                    // to no manifest, while trailing content after it stays a syntax error.
                    ReadLiteral("null");
                    SkipTrivia();
                    if (_index != _text.Length)
                    {
                        throw Error("unexpected trailing content");
                    }

                    throw new InvalidDataException("Manifest JSON resolved to an empty document.");
                }

                Expect('{');
                SkipTrivia();
                if (Peek() == '}')
                {
                    _index++;
                }
                else
                {
                    while (true)
                    {
                        SkipTrivia();
                        ManifestKey key = ReadKey();
                        SkipWhitespace();
                        Expect(':');
                        SkipTrivia();

                        switch (key)
                        {
                            case ManifestKey.Name:
                                name = ReadOptionalString();
                                break;
                            case ManifestKey.Version:
                                version = ReadOptionalString();
                                break;
                            case ManifestKey.LuaCompatibility:
                                compatibility = ReadOptionalString();
                                break;
                            default:
                                SkipValue();
                                break;
                        }

                        SkipTrivia();
                        char next = Peek();
                        if (next == ',')
                        {
                            _index++;
                            continue;
                        }

                        Expect('}');
                        break;
                    }
                }

                SkipTrivia();
                if (_index != _text.Length)
                {
                    throw Error("unexpected trailing content");
                }

                return new ModManifest(name, version, ParseCompatibility(compatibility));
            }

            private enum ManifestKey
            {
                Unknown,
                Name,
                Version,
                LuaCompatibility,
            }

            private ManifestKey ReadKey()
            {
                int quote = _index;
                Expect('"');
                int start = _index;

                while (_index < _text.Length)
                {
                    char character = _text[_index];
                    if (character == '"')
                    {
                        ReadOnlySpan<char> key = _text.AsSpan(start, _index - start);
                        _index++;
                        if (key.Equals("name".AsSpan(), StringComparison.OrdinalIgnoreCase))
                        {
                            return ManifestKey.Name;
                        }

                        if (key.Equals("version".AsSpan(), StringComparison.OrdinalIgnoreCase))
                        {
                            return ManifestKey.Version;
                        }

                        if (
                            key.Equals(
                                "luaCompatibility".AsSpan(),
                                StringComparison.OrdinalIgnoreCase
                            )
                        )
                        {
                            return ManifestKey.LuaCompatibility;
                        }

                        return ManifestKey.Unknown;
                    }

                    if (character == '\\')
                    {
                        // Escaped keys are rare; decode through the general reader.
                        _index = quote;
                        string decoded = ReadString();
                        if (string.Equals(decoded, "name", StringComparison.OrdinalIgnoreCase))
                        {
                            return ManifestKey.Name;
                        }

                        if (string.Equals(decoded, "version", StringComparison.OrdinalIgnoreCase))
                        {
                            return ManifestKey.Version;
                        }

                        return string.Equals(
                            decoded,
                            "luaCompatibility",
                            StringComparison.OrdinalIgnoreCase
                        )
                            ? ManifestKey.LuaCompatibility
                            : ManifestKey.Unknown;
                    }

                    if (character < ' ')
                    {
                        throw Error("control character in string");
                    }

                    _index++;
                }

                throw Error("unterminated string");
            }

            private static LuaCompatibilityVersion? ParseCompatibility(string raw)
            {
                if (string.IsNullOrWhiteSpace(raw))
                {
                    return null;
                }

                string candidate = raw.Trim();

                if (Enum.TryParse(candidate, ignoreCase: true, out LuaCompatibilityVersion parsed))
                {
                    return parsed;
                }

                string digitsOnly = ExtractDigits(candidate);

                if (digitsOnly.Length == 0)
                {
                    throw new InvalidDataException(
                        string.Concat(
                            "Unable to parse luaCompatibility value \"",
                            raw,
                            "\". Expected examples: \"Lua54\", \"5.4\", \"latest\"."
                        )
                    );
                }

                string enumCandidate = "Lua" + digitsOnly;

                if (Enum.TryParse(enumCandidate, ignoreCase: true, out parsed))
                {
                    return parsed;
                }

                throw new InvalidDataException(
                    string.Concat(
                        "Unable to parse luaCompatibility value \"",
                        raw,
                        "\". Expected examples: \"Lua54\", \"5.4\", \"latest\"."
                    )
                );
            }

            private static string ExtractDigits(string value)
            {
                Span<char> buffer = stackalloc char[value.Length];
                int count = 0;

                foreach (char character in value)
                {
                    if (char.IsDigit(character))
                    {
                        buffer[count++] = character;
                    }
                }

                return new string(buffer.Slice(0, count));
            }

            private string ReadOptionalString()
            {
                if (Peek() == 'n')
                {
                    ReadLiteral("null");
                    return null;
                }

                if (Peek() != '"')
                {
                    throw Error("expected a string or null");
                }

                return ReadString();
            }

            private string ReadString()
            {
                Expect('"');
                int start = _index;

                // Fast path: no escapes, so the value is a contiguous slice.
                while (_index < _text.Length)
                {
                    char character = _text[_index];
                    if (character == '"')
                    {
                        string value = _text.Substring(start, _index - start);
                        _index++;
                        return value;
                    }

                    if (character == '\\')
                    {
                        break;
                    }

                    if (character < ' ')
                    {
                        throw Error("control character in string");
                    }

                    _index++;
                }

                StringBuilder builder = new(_index - start + 8);
                builder.Append(_text, start, _index - start);

                while (_index < _text.Length)
                {
                    char character = _text[_index];
                    if (character == '"')
                    {
                        _index++;
                        return builder.ToString();
                    }

                    if (character < ' ')
                    {
                        throw Error("control character in string");
                    }

                    if (character != '\\')
                    {
                        builder.Append(character);
                        _index++;
                        continue;
                    }

                    _index++;
                    if (_index >= _text.Length)
                    {
                        throw Error("unterminated escape sequence");
                    }

                    char escape = _text[_index++];
                    switch (escape)
                    {
                        case '"':
                            builder.Append('"');
                            break;
                        case '\\':
                            builder.Append('\\');
                            break;
                        case '/':
                            builder.Append('/');
                            break;
                        case 'b':
                            builder.Append('\b');
                            break;
                        case 'f':
                            builder.Append('\f');
                            break;
                        case 'n':
                            builder.Append('\n');
                            break;
                        case 'r':
                            builder.Append('\r');
                            break;
                        case 't':
                            builder.Append('\t');
                            break;
                        case 'u':
                            AppendDecodedCodePoint(builder);
                            break;
                        default:
                            throw Error("invalid escape sequence");
                    }
                }

                throw Error("unterminated string");
            }

            private void SkipString()
            {
                Expect('"');
                while (_index < _text.Length)
                {
                    char character = _text[_index];
                    if (character == '"')
                    {
                        _index++;
                        return;
                    }

                    if (character < ' ')
                    {
                        throw Error("control character in string");
                    }

                    if (character != '\\')
                    {
                        _index++;
                        continue;
                    }

                    _index++;
                    if (_index >= _text.Length)
                    {
                        throw Error("unterminated escape sequence");
                    }

                    char escape = _text[_index++];
                    switch (escape)
                    {
                        case '"':
                        case '\\':
                        case '/':
                        case 'b':
                        case 'f':
                        case 'n':
                        case 'r':
                        case 't':
                            break;
                        case 'u':
                            ReadHexQuad();
                            break;
                        default:
                            throw Error("invalid escape sequence");
                    }
                }

                throw Error("unterminated string");
            }

            private void AppendDecodedCodePoint(StringBuilder builder)
            {
                int codePoint = ReadHexQuad();
                if (codePoint >= 0xD800 && codePoint <= 0xDBFF)
                {
                    if (
                        _index + 1 >= _text.Length
                        || _text[_index] != '\\'
                        || _text[_index + 1] != 'u'
                    )
                    {
                        throw Error("unpaired high surrogate escape");
                    }

                    _index += 2;
                    int low = ReadHexQuad();
                    if (low < 0xDC00 || low > 0xDFFF)
                    {
                        throw Error("unpaired high surrogate escape");
                    }

                    builder.Append((char)codePoint);
                    builder.Append((char)low);
                    return;
                }

                if (codePoint >= 0xDC00 && codePoint <= 0xDFFF)
                {
                    throw Error("unpaired low surrogate escape");
                }

                builder.Append((char)codePoint);
            }

            private int ReadHexQuad()
            {
                int value = 0;
                for (int digit = 0; digit < 4; digit++)
                {
                    if (_index >= _text.Length)
                    {
                        throw Error("unterminated unicode escape");
                    }

                    int nibble = HexValue(_text[_index]);
                    if (nibble < 0)
                    {
                        throw Error("invalid unicode escape");
                    }

                    value = (value << 4) | nibble;
                    _index++;
                }

                return value;
            }

            private static int HexValue(char character)
            {
                if (character >= '0' && character <= '9')
                {
                    return character - '0';
                }

                if (character >= 'a' && character <= 'f')
                {
                    return character - 'a' + 10;
                }

                if (character >= 'A' && character <= 'F')
                {
                    return character - 'A' + 10;
                }

                return -1;
            }

            private void SkipValue()
            {
                char character = Peek();
                switch (character)
                {
                    case '"':
                        SkipString();
                        return;
                    case '{':
                        SkipObject();
                        return;
                    case '[':
                        SkipArray();
                        return;
                    case 't':
                        ReadLiteral("true");
                        return;
                    case 'f':
                        ReadLiteral("false");
                        return;
                    case 'n':
                        ReadLiteral("null");
                        return;
                    default:
                        SkipNumber();
                        return;
                }
            }

            private void SkipObject()
            {
                EnterContainer();
                Expect('{');
                SkipTrivia();
                if (Peek() == '}')
                {
                    _index++;
                    _depth--;
                    return;
                }

                while (true)
                {
                    SkipTrivia();
                    SkipString();
                    SkipWhitespace();
                    Expect(':');
                    SkipTrivia();
                    SkipValue();
                    SkipTrivia();

                    if (Peek() == ',')
                    {
                        _index++;
                        continue;
                    }

                    Expect('}');
                    break;
                }

                _depth--;
            }

            private void SkipArray()
            {
                EnterContainer();
                Expect('[');
                SkipTrivia();
                if (Peek() == ']')
                {
                    _index++;
                    _depth--;
                    return;
                }

                while (true)
                {
                    SkipTrivia();
                    SkipValue();
                    SkipTrivia();

                    if (Peek() == ',')
                    {
                        _index++;
                        continue;
                    }

                    Expect(']');
                    break;
                }

                _depth--;
            }

            private void EnterContainer()
            {
                _depth++;
                if (_depth > MaxDepth)
                {
                    throw Error("maximum nesting depth exceeded");
                }
            }

            private void SkipNumber()
            {
                if (Peek() == '-')
                {
                    _index++;
                }

                if (!IsDigit(Peek()))
                {
                    throw Error("invalid number");
                }

                if (Peek() == '0')
                {
                    _index++;
                }
                else
                {
                    ReadDigits();
                }

                if (Peek() == '.')
                {
                    _index++;
                    if (!IsDigit(Peek()))
                    {
                        throw Error("invalid number");
                    }

                    ReadDigits();
                }

                if (Peek() == 'e' || Peek() == 'E')
                {
                    _index++;
                    if (Peek() == '+' || Peek() == '-')
                    {
                        _index++;
                    }

                    if (!IsDigit(Peek()))
                    {
                        throw Error("invalid number");
                    }

                    ReadDigits();
                }
            }

            private static bool IsDigit(char character)
            {
                return character >= '0' && character <= '9';
            }

            private void ReadDigits()
            {
                while (IsDigit(Peek()))
                {
                    _index++;
                }
            }

            private void ReadLiteral(string literal)
            {
                if (_index + literal.Length > _text.Length)
                {
                    throw Error("invalid literal");
                }

                for (int offset = 0; offset < literal.Length; offset++)
                {
                    if (_text[_index + offset] != literal[offset])
                    {
                        throw Error("invalid literal");
                    }
                }

                _index += literal.Length;
            }

            private void SkipWhitespace()
            {
                while (_index < _text.Length && IsJsonWhitespace(_text[_index]))
                {
                    _index++;
                }
            }

            private static bool IsJsonWhitespace(char character)
            {
                return character == ' '
                    || character == '\t'
                    || character == '\r'
                    || character == '\n';
            }

            private void SkipTrivia()
            {
                while (_index < _text.Length)
                {
                    if (IsJsonWhitespace(_text[_index]))
                    {
                        _index++;
                        continue;
                    }

                    if (_text[_index] != '/')
                    {
                        return;
                    }

                    if (_index + 1 >= _text.Length)
                    {
                        throw Error("unterminated comment");
                    }

                    char next = _text[_index + 1];
                    if (next == '/')
                    {
                        _index += 2;
                        while (_index < _text.Length)
                        {
                            char commentChar = _text[_index];
                            if (commentChar == '\r' || commentChar == '\n')
                            {
                                break;
                            }

                            if (commentChar == '\u2028' || commentChar == '\u2029')
                            {
                                throw Error("invalid line separator in comment");
                            }

                            _index++;
                        }

                        continue;
                    }

                    if (next != '*')
                    {
                        throw Error("invalid comment");
                    }

                    _index += 2;
                    bool closed = false;
                    while (_index + 1 < _text.Length)
                    {
                        if (_text[_index] == '*' && _text[_index + 1] == '/')
                        {
                            _index += 2;
                            closed = true;
                            break;
                        }

                        _index++;
                    }

                    if (!closed)
                    {
                        throw Error("unterminated comment");
                    }
                }
            }

            private void Expect(char expected)
            {
                if (Peek() != expected)
                {
                    throw Error(string.Concat("expected '", expected.ToString(), "'"));
                }

                _index++;
            }

            private char Peek()
            {
                return _index < _text.Length ? _text[_index] : '\0';
            }

            private InvalidDataException Error(string message)
            {
                return new InvalidDataException(
                    string.Concat(
                        "Manifest JSON error at character ",
                        (_index + _baseOffset).ToString(
                            System.Globalization.CultureInfo.InvariantCulture
                        ),
                        ": ",
                        message,
                        "."
                    )
                );
            }
        }
    }
}
