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

            if (IsAlreadyNormalizedAscii(name))
            {
                return name;
            }

            if (IsAllLowerAsciiLetters(name))
            {
                int lowerLength = name.Length;
                Span<char> upper =
                    lowerLength <= 256 ? stackalloc char[lowerLength] : new char[lowerLength];
                upper[0] = (char)(name[0] - 0x20);
                name.AsSpan(1).CopyTo(upper.Slice(1));
                return new string(upper);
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

        /// <summary>
        /// Recognizes ASCII identifiers the normalizer returns unchanged: an uppercase first
        /// letter, only ASCII letters and digits, no consecutive uppercase letters, and no
        /// lowercase letter directly after a digit.
        /// </summary>
        private static bool IsAlreadyNormalizedAscii(string name)
        {
            char first = name[0];
            if ((uint)(first - 'A') > ('Z' - 'A'))
            {
                return false;
            }

            char previous = first;
            for (int i = 1; i < name.Length; i++)
            {
                char current = name[i];
                bool currentUpper = (uint)(current - 'A') <= ('Z' - 'A');
                bool currentLower = (uint)(current - 'a') <= ('z' - 'a');
                bool currentDigit = (uint)(current - '0') <= 9;
                if (!currentUpper && !currentLower && !currentDigit)
                {
                    return false;
                }

                bool previousUpper = (uint)(previous - 'A') <= ('Z' - 'A');
                bool previousDigit = (uint)(previous - '0') <= 9;
                if ((currentUpper && previousUpper) || (currentLower && previousDigit))
                {
                    return false;
                }

                previous = current;
            }

            return true;
        }

        private static bool IsAllLowerAsciiLetters(string name)
        {
            for (int i = 0; i < name.Length; i++)
            {
                if ((uint)(name[i] - 'a') > ('z' - 'a'))
                {
                    return false;
                }
            }

            return name.Length > 0;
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
