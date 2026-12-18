namespace WallstopStudios.NovaSharp.Interpreter.Interop
{
    using System;

    /// <summary>
    /// Name-normalization helpers shared by generated-module registration and diagnostics.
    /// </summary>
    internal static class InteropNaming
    {
        /// <summary>
        /// Normalizes consecutive uppercase runs so that only the first character remains uppercase.
        /// </summary>
        public static string NormalizeUppercaseRuns(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return name;
            }

            int length = name.Length;
            Span<char> buffer = length <= 256 ? stackalloc char[length] : new char[length];
            int outputLength = 0;
            bool atWordStart = true;

            for (int i = 0; i < length; i++)
            {
                char ch = name[i];
                if (
                    ch < 0x80
                    && (atWordStart || name[i - 1] < 0x80)
                    && (i + 1 >= length || name[i + 1] < 0x80)
                )
                {
                    bool curUpper = (uint)(ch - 'A') <= ('Z' - 'A');
                    bool curLetter = curUpper || (uint)(ch - 'a') <= ('z' - 'a');
                    bool curDigit = (uint)(ch - '0') <= 9;
                    if (!curLetter && !curDigit)
                    {
                        atWordStart = true;
                        continue;
                    }

                    bool startsWord = atWordStart;
                    if (!startsWord)
                    {
                        char prev = name[i - 1];
                        bool prevDigit = (uint)(prev - '0') <= 9;
                        if (curUpper)
                        {
                            bool prevUpper = (uint)(prev - 'A') <= ('Z' - 'A');
                            bool prevLower = (uint)(prev - 'a') <= ('z' - 'a');
                            startsWord =
                                prevLower
                                || prevDigit
                                || (
                                    prevUpper
                                    && i + 1 < length
                                    && (uint)(name[i + 1] - 'a') <= ('z' - 'a')
                                );
                        }
                        else if (curDigit)
                        {
                            bool prevLetter = (uint)((prev | 0x20) - 'a') <= ('z' - 'a');
                            startsWord = prevLetter && HasLetterAfterDigits(name, i);
                        }
                        else
                        {
                            startsWord = prevDigit;
                        }
                    }

                    if (startsWord)
                    {
                        buffer[outputLength++] = curUpper || !curLetter ? ch : (char)(ch - 0x20);
                    }
                    else
                    {
                        buffer[outputLength++] = curUpper ? (char)(ch + 0x20) : ch;
                    }

                    atWordStart = false;
                    continue;
                }

                if (!char.IsLetterOrDigit(ch))
                {
                    atWordStart = true;
                    continue;
                }

                bool startsWordUnicode = atWordStart;
                if (!startsWordUnicode)
                {
                    char prev = name[i - 1];
                    bool prevIsLetter = char.IsLetter(prev);
                    bool prevIsLowerOrDigit = char.IsLower(prev) || char.IsDigit(prev);
                    bool prevIsDigit = char.IsDigit(prev);
                    bool prevIsUpper = char.IsUpper(prev);
                    bool curIsUpper = char.IsUpper(ch);
                    bool curIsLetter = char.IsLetter(ch);
                    bool curIsDigit = char.IsDigit(ch);
                    bool nextIsLower = i + 1 < length && char.IsLower(name[i + 1]);

                    startsWordUnicode =
                        (curIsUpper && prevIsLowerOrDigit)
                        || (curIsUpper && prevIsUpper && nextIsLower)
                        || (curIsLetter && prevIsDigit)
                        || (curIsDigit && prevIsLetter && HasLetterAfterDigits(name, i));
                }

                buffer[outputLength++] = startsWordUnicode
                    ? char.ToUpperInvariant(char.ToUpperInvariant(ch))
                    : char.ToLowerInvariant(char.ToUpperInvariant(ch));
                atWordStart = false;
            }

            if (outputLength == 0)
            {
                return string.Empty;
            }

            return new string(buffer.Slice(0, outputLength));
        }

        private static bool HasLetterAfterDigits(string name, int index)
        {
            for (int i = index; i < name.Length; i++)
            {
                char ch = name[i];

                if (char.IsLetter(ch))
                {
                    return true;
                }

                if (!char.IsDigit(ch))
                {
                    break;
                }
            }

            return false;
        }
    }
}
