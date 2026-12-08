// Disable warnings about XML documentation
namespace WallstopStudios.NovaSharp.Interpreter.LuaPort
{
#pragma warning disable CS1591 // File mirrors upstream KopiLua without translated XML documentation.
#pragma warning disable IDE1006 // Mirrors upstream KopiLua naming (snake_case kept intentionally).

    // NOTE: This file mirrors the upstream KopiLua string library so we can diff and port fixes
    // without translating every identifier to PascalCase. Keep the intentional snake_case members.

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

    using System;
    using global::NovaSharp;
    using LuaPort.LuaStateInterop;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Utilities;
    using static NovaSharp.Interpreter.LuaPort.LuaStateInterop.LuaBase;
    using lua_Integer = System.Int32;
    using ptrdiff_t = System.Int32;

    internal static class KopiLuaStringLib
    {
        public const int LuaPatternMaxCaptures = 32;

        private static ptrdiff_t Posrelat(ptrdiff_t pos, uint len)
        {
            /* relative string position: negative means back from end */
            if (pos < 0)
            {
                pos += (ptrdiff_t)len + 1;
            }

            return (pos >= 0) ? pos : 0;
        }

        /*
        ** {======================================================
        ** PATTERN MATCHING
        ** =======================================================
        */

        public const int CAP_UNFINISHED = (-1);
        public const int CAP_POSITION = (-2);

        /// <summary>
        /// Capture data for pattern matching. Converted from class to struct to eliminate
        /// 32 heap allocations per MatchState instance.
        /// </summary>
        public struct Capture
        {
            public CharPtr init;
            public ptrdiff_t len;
        }

        /// <summary>
        /// State for pattern matching operations. Uses thread-local pooling to avoid
        /// repeated allocations during string.find, string.match, string.gmatch, and string.gsub.
        /// </summary>
        public sealed class MatchState
        {
            public int matchdepth; /* control for recursive depth (to avoid C stack overflow) */
            public CharPtr srcInit; /* init of source string */
            public CharPtr srcEnd; /* end (`\0') of source string */
            public int patternEnd; /* end index in the pattern string */
            public LuaState l;
            public bool isLua51;
            public int level; /* total number of captures (finished or unfinished) */

            // Struct array - no per-element heap allocation needed
            public Capture[] capture = new Capture[LuaPatternMaxCaptures];

            /// <summary>
            /// Resets the MatchState for reuse. Called when renting from the pool.
            /// </summary>
            public void Reset()
            {
                matchdepth = 0;
                srcInit = CharPtr.Null;
                srcEnd = CharPtr.Null;
                patternEnd = 0;
                l = null!;
                isLua51 = false;
                level = 0;
                // Clear capture array to prevent holding references to old CharPtr data
                Array.Clear(capture, 0, capture.Length);
            }
        }

        // Thread-local pool for MatchState instances to avoid allocations in pattern matching
        [ThreadStatic]
        private static MatchState t_cachedMatchState;

        /// <summary>
        /// Gets a MatchState instance, either from thread-local cache or newly allocated.
        /// </summary>
        private static MatchState RentMatchState()
        {
            MatchState ms = t_cachedMatchState;
            if (ms != null)
            {
                t_cachedMatchState = null!;
                ms.Reset();
                return ms;
            }
            return new MatchState();
        }

        /// <summary>
        /// Returns a MatchState instance to the thread-local cache for reuse.
        /// </summary>
        private static void ReturnMatchState(MatchState ms)
        {
            // Clear references to allow GC of the LuaState and source string
            ms.Reset();
            t_cachedMatchState = ms;
        }

        public const int MAXCCALLS = 200;
        public const char L_ESC = '%';
        public const string SPECIALS = "^$*+?.([%-";

        private static int check_capture(MatchState ms, int l)
        {
            l -= '1';
            if (l < 0 || l >= ms.level || ms.capture[l].len == CAP_UNFINISHED)
            {
                LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                    ms.l.ExecutionContext.Script.CompatibilityVersion
                );
                if (version >= LuaCompatibilityVersion.Lua52)
                {
                    return LuaLError(ms.l, "invalid capture index %{0}", l + 1);
                }

                return LuaLError(ms.l, "invalid capture index");
            }

            return l;
        }

        private static int capture_to_close(MatchState ms)
        {
            int level = ms.level;
            for (level--; level >= 0; level--)
            {
                if (ms.capture[level].len == CAP_UNFINISHED)
                {
                    return level;
                }
            }

            return LuaLError(ms.l, "invalid pattern capture");
        }

        private static CharPtr Classend(MatchState ms, CharPtr p)
        {
            p = new CharPtr(p);
            char c = p[0];
            p = p.Next();
            switch (c)
            {
                case L_ESC:
                {
                    if (p.index >= ms.patternEnd)
                    {
                        LuaLError(
                            ms.l,
                            "malformed pattern (ends with " + LuaQuoteLiteral("%") + ")"
                        );
                    }

                    return p + 1;
                }
                case '[':
                {
                    if (p[0] == '^')
                    {
                        p = p.Next();
                    }

                    do
                    { /* look for a `]' */
                        if (p.index >= ms.patternEnd)
                        {
                            LuaLError(
                                ms.l,
                                "malformed pattern (missing " + LuaQuoteLiteral("]") + ")"
                            );
                        }

                        c = p[0];
                        p = p.Next();
                        if (c == L_ESC && p.index < ms.patternEnd)
                        {
                            p = p.Next(); /* skip escapes (e.g. `%]') */
                        }
                    } while (p[0] != ']');
                    return p + 1;
                }
                default:
                {
                    return p;
                }
            }
        }

        private static int match_class(MatchState ms, char c, char cl)
        {
            if (ms.isLua51 && (ToLower(cl) == 'g'))
            {
                // Lua 5.1 has no %g class; an unknown class letter matches itself.
                return (cl == c) ? 1 : 0;
            }

            bool res;
            switch (ToLower(cl))
            {
                case 'a':
                    res = IsAlpha(c);
                    break;
                case 'c':
                    res = IsControl(c);
                    break;
                case 'd':
                    res = IsDigit(c);
                    break;
                case 'l':
                    res = IsLower(c);
                    break;
                case 'p':
                    res = IsPunctuation(c);
                    break;
                case 's':
                    res = IsSpace(c);
                    break;
                case 'g':
                    res = IsGraphical(c);
                    break;
                case 'u':
                    res = IsUpper(c);
                    break;
                case 'w':
                    res = IsAlphanumeric(c);
                    break;
                case 'x':
                    res = IsHexDigit((char)c);
                    break;
                case 'z':
                    res = (c == 0);
                    break;
                default:
                    return (cl == c) ? 1 : 0;
            }
            return (IsLower(cl) ? (res ? 1 : 0) : ((!res) ? 1 : 0));
        }

        private static int Matchbracketclass(MatchState ms, int c, CharPtr p, CharPtr ec)
        {
            int sig = 1;
            if (p[1] == '^')
            {
                sig = 0;
                p = p.Next(); /* skip the `^' */
            }
            while ((p = p.Next()) < ec)
            {
                if (p == L_ESC)
                {
                    p = p.Next();
                    if (match_class(ms, (char)c, (char)(p[0])) != 0)
                    {
                        return sig;
                    }
                }
                else if ((p[1] == '-') && (p + 2 < ec))
                {
                    p += 2;
                    if ((byte)((p[-2])) <= c && (c <= (byte)p[0]))
                    {
                        return sig;
                    }
                }
                else if ((byte)(p[0]) == c)
                {
                    return sig;
                }
            }
            return (sig == 0) ? 1 : 0;
        }

        private static int Singlematch(MatchState ms, int c, CharPtr p, CharPtr ep)
        {
            switch (p[0])
            {
                case '.':
                    return 1; /* matches any char */
                case L_ESC:
                    return match_class(ms, (char)c, (char)(p[1]));
                case '[':
                    return Matchbracketclass(ms, c, p, ep - 1);
                default:
                    return ((byte)(p[0]) == c) ? 1 : 0;
            }
        }

        private static CharPtr Matchbalance(MatchState ms, CharPtr s, CharPtr p)
        {
            if (p.index + 1 >= ms.patternEnd)
            {
                LuaLError(ms.l, "unbalanced pattern");
            }

            if (s[0] != p[0])
            {
                return CharPtr.Null;
            }
            else
            {
                int b = p[0];
                int e = p[1];
                int cont = 1;
                while ((s = s.Next()) < ms.srcEnd)
                {
                    if (s[0] == e)
                    {
                        if (--cont == 0)
                        {
                            return s + 1;
                        }
                    }
                    else if (s[0] == b)
                    {
                        cont++;
                    }
                }
            }
            return CharPtr.Null; /* string ends out of balance */
        }

        private static CharPtr max_expand(MatchState ms, CharPtr s, CharPtr p, CharPtr ep)
        {
            ptrdiff_t i = 0; /* counts maximum expand for item */
            while ((s + i < ms.srcEnd) && (Singlematch(ms, (byte)(s[i]), p, ep) != 0))
            {
                i++;
            }

            /* keeps trying to match with the maximum repetitions */
            while (i >= 0)
            {
                CharPtr res = Match(ms, (s + i), ep + 1);
                if (!res.IsNull)
                {
                    return res;
                }

                i--; /* else didn't match; reduce 1 repetition to try again */
            }
            return CharPtr.Null;
        }

        private static CharPtr min_expand(MatchState ms, CharPtr s, CharPtr p, CharPtr ep)
        {
            for (; ; )
            {
                CharPtr res = Match(ms, s, ep + 1);
                if (!res.IsNull)
                {
                    return res;
                }
                else if ((s < ms.srcEnd) && (Singlematch(ms, (byte)(s[0]), p, ep) != 0))
                {
                    s = s.Next(); /* try with one more repetition */
                }
                else
                {
                    return CharPtr.Null;
                }
            }
        }

        private static CharPtr start_capture(MatchState ms, CharPtr s, CharPtr p, int what)
        {
            CharPtr res;
            int level = ms.level;
            if (level >= LuaPatternMaxCaptures)
            {
                LuaLError(ms.l, "too many captures");
            }

            ms.capture[level].init = s;
            ms.capture[level].len = what;
            ms.level = level + 1;
            if ((res = Match(ms, s, p)).IsNull) /* match failed? */
            {
                ms.level--; /* undo capture */
            }

            return res;
        }

        private static CharPtr end_capture(MatchState ms, CharPtr s, CharPtr p)
        {
            int l = capture_to_close(ms);
            CharPtr res;
            ms.capture[l].len = s - ms.capture[l].init; /* close capture */
            if ((res = Match(ms, s, p)).IsNull) /* match failed? */
            {
                ms.capture[l].len = CAP_UNFINISHED; /* undo capture */
            }

            return res;
        }

        private static CharPtr match_capture(MatchState ms, CharPtr s, int l)
        {
            uint len;
            l = check_capture(ms, l);
            len = (uint)ms.capture[l].len;
            if ((uint)(ms.srcEnd - s) >= len && MemoryCompare(ms.capture[l].init, s, len) == 0)
            {
                return s + len;
            }
            else
            {
                return CharPtr.Null;
            }
        }

        /// <summary>
        /// Matches pattern <paramref name="p"/> at <paramref name="s"/>, as reference Lua's
        /// <c>match</c> does. Like Lua 5.2 and later, it limits the recursion depth rather than
        /// the number of steps, so each call gives its level back when it returns, and an item
        /// that matches nothing costs no level. Lua 5.1 has no limit; NovaSharp keeps it there
        /// too, because a deeper .NET stack cannot be caught.
        /// </summary>
        private static CharPtr Match(MatchState ms, CharPtr s, CharPtr p)
        {
            if (ms.matchdepth-- == 0)
            {
                LuaLError(ms.l, "pattern too complex");
            }

            CharPtr result = MatchStep(ms, s, p);
            ms.matchdepth++;
            return result;
        }

        private static CharPtr MatchStep(MatchState ms, CharPtr s, CharPtr p)
        {
            s = new CharPtr(s);
            p = new CharPtr(p);

            init: /* using goto's to optimize tail recursion */
            if (p.index >= ms.patternEnd)
            {
                return s; /* end of pattern */
            }

            switch (p[0])
            {
                case '(':
                { /* start capture */
                    if (p[1] == ')') /* position capture? */
                    {
                        return start_capture(ms, s, p + 2, CAP_POSITION);
                    }
                    else
                    {
                        return start_capture(ms, s, p + 1, CAP_UNFINISHED);
                    }
                }
                case ')':
                { /* end capture */
                    return end_capture(ms, s, p + 1);
                }
                case L_ESC:
                {
                    switch (p[1])
                    {
                        case 'b':
                        { /* balanced string? */
                            s = Matchbalance(ms, s, p + 2);
                            if (s.IsNull)
                            {
                                return CharPtr.Null;
                            }

                            p += 4;
                            goto init; /* else return match(ms, s, p+4); */
                        }
                        case 'f':
                        { /* frontier? */
                            CharPtr ep;
                            char previous;
                            p += 2;
                            if (p[0] != '[')
                            {
                                LuaLError(
                                    ms.l,
                                    "missing "
                                        + LuaQuoteLiteral("[")
                                        + " after "
                                        + LuaQuoteLiteral("%f")
                                        + " in pattern"
                                );
                            }

                            ep = Classend(ms, p); /* points to what is next */
                            previous = (s == ms.srcInit) ? '\0' : s[-1];
                            if (
                                (Matchbracketclass(ms, (byte)(previous), p, ep - 1) != 0)
                                || (Matchbracketclass(ms, (byte)(s[0]), p, ep - 1) == 0)
                            )
                            {
                                return CharPtr.Null;
                            }

                            p = ep;
                            goto init; /* else return match(ms, s, ep); */
                        }
                        default:
                        {
                            if (IsDigit((char)(p[1])))
                            { /* capture results (%0-%9)? */
                                s = match_capture(ms, s, (byte)(p[1]));
                                if (s.IsNull)
                                {
                                    return CharPtr.Null;
                                }

                                p += 2;
                                goto init; /* else return match(ms, s, p+2) */
                            }
                            //ismeretlen hiba miatt lett ide átmásolva
                            { /* it is a pattern item */
                                CharPtr ep = Classend(ms, p); /* points to what is next */
                                int m =
                                    (s < ms.srcEnd) && (Singlematch(ms, (byte)(s[0]), p, ep) != 0)
                                        ? 1
                                        : 0;
                                switch (ep[0])
                                {
                                    case '?':
                                    { /* optional */
                                        CharPtr res;
                                        if ((m != 0) && (!(res = Match(ms, s + 1, ep + 1)).IsNull))
                                        {
                                            return res;
                                        }

                                        p = ep + 1;
                                        goto init; /* else return match(ms, s, ep+1); */
                                    }
                                    case '*':
                                    { /* 0 or more repetitions */
                                        // An item that matches nothing here is skipped without recursing, as in
                                        // reference Lua, so it costs no depth.
                                        if (m == 0)
                                        {
                                            p = ep + 1;
                                            goto init;
                                        }

                                        return max_expand(ms, s, p, ep);
                                    }
                                    case '+':
                                    { /* 1 or more repetitions */
                                        return ((m != 0) ? max_expand(ms, s + 1, p, ep) : CharPtr.Null);
                                    }
                                    case '-':
                                    { /* 0 or more repetitions (minimum) */
                                        if (m == 0)
                                        {
                                            p = ep + 1;
                                            goto init;
                                        }

                                        return min_expand(ms, s, p, ep);
                                    }
                                    default:
                                    {
                                        if (m == 0)
                                        {
                                            return CharPtr.Null;
                                        }

                                        s = s.Next();
                                        p = ep;
                                        goto init; /* else return match(ms, s+1, ep); */
                                    }
                                }
                            }
                            //goto dflt;  /* case default */
                        }
                    }
                }
                case '$':
                {
                    if (p.index + 1 >= ms.patternEnd) /* is the `$' the last char? */
                    {
                        return (s == ms.srcEnd) ? s : CharPtr.Null; /* check end of string */
                    }
                    else
                    {
                        goto dflt;
                    }
                }
                default:
                    dflt:
                    { /* it is a pattern item */
                        CharPtr ep = Classend(ms, p); /* points to what is next */
                        int m =
                            (s < ms.srcEnd) && (Singlematch(ms, (byte)(s[0]), p, ep) != 0) ? 1 : 0;
                        switch (ep[0])
                        {
                            case '?':
                            { /* optional */
                                CharPtr res;
                                if ((m != 0) && (!(res = Match(ms, s + 1, ep + 1)).IsNull))
                                {
                                    return res;
                                }

                                p = ep + 1;
                                goto init; /* else return match(ms, s, ep+1); */
                            }
                            case '*':
                            { /* 0 or more repetitions */
                                // An item that matches nothing here is skipped without recursing, as in
                                // reference Lua, so it costs no depth.
                                if (m == 0)
                                {
                                    p = ep + 1;
                                    goto init;
                                }

                                return max_expand(ms, s, p, ep);
                            }
                            case '+':
                            { /* 1 or more repetitions */
                                return ((m != 0) ? max_expand(ms, s + 1, p, ep) : CharPtr.Null);
                            }
                            case '-':
                            { /* 0 or more repetitions (minimum) */
                                if (m == 0)
                                {
                                    p = ep + 1;
                                    goto init;
                                }

                                return min_expand(ms, s, p, ep);
                            }
                            default:
                            {
                                if (m == 0)
                                {
                                    return CharPtr.Null;
                                }

                                s = s.Next();
                                p = ep;
                                goto init; /* else return match(ms, s+1, ep); */
                            }
                        }
                    }
            }
        }

        private static CharPtr Lmemfind(CharPtr s1, uint l1, CharPtr s2, uint l2)
        {
            if (l2 == 0)
            {
                return s1; /* empty strings are everywhere */
            }
            else if (l2 > l1)
            {
                return CharPtr.Null; /* avoids a negative `l1' */
            }
            else
            {
                CharPtr init; /* to search for a `*s2' inside `s1' */
                l2--; /* 1st char will be checked by `memchr' */
                l1 = l1 - l2; /* `s2' cannot be found after that */
                while (l1 > 0 && !(init = MemoryFindCharacter(s1, s2[0], l1)).IsNull)
                {
                    init = init.Next(); /* 1st char is already checked */
                    if (MemoryCompare(init, s2 + 1, l2) == 0)
                    {
                        return init - 1;
                    }
                    else
                    { /* correct `l1' and `s1' to try again */
                        l1 -= (uint)(init - s1);
                        s1 = init;
                    }
                }
                return CharPtr.Null; /* not found */
            }
        }

        private static void push_onecapture(MatchState ms, int i, CharPtr s, CharPtr e)
        {
            if (i >= ms.level)
            {
                if (i == 0) /* ms.level == 0, too */
                {
                    LuaPushLString(ms.l, s, (uint)(e - s)); /* add whole match */
                }
                else
                {
                    LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                        ms.l.ExecutionContext.Script.CompatibilityVersion
                    );
                    if (version >= LuaCompatibilityVersion.Lua53)
                    {
                        LuaLError(ms.l, "invalid capture index %{0}", i + 1);
                    }

                    LuaLError(ms.l, "invalid capture index");
                }
            }
            else
            {
                ptrdiff_t l = ms.capture[i].len;
                if (l == CAP_UNFINISHED)
                {
                    LuaLError(ms.l, "unfinished capture");
                }

                if (l == CAP_POSITION)
                {
                    LuaPushInteger(ms.l, ms.capture[i].init - ms.srcInit + 1);
                }
                else
                {
                    LuaPushLString(ms.l, ms.capture[i].init, (uint)l);
                }
            }
        }

        private static int push_captures(MatchState ms, CharPtr s, CharPtr e)
        {
            int i;
            int nlevels = ((ms.level == 0) && (!s.IsNull)) ? 1 : ms.level;
            LuaLCheckStack(ms.l, nlevels, "too many captures");
            for (i = 0; i < nlevels; i++)
            {
                push_onecapture(ms, i, s, e);
            }

            return nlevels; /* number of strings pushed */
        }

        private static int str_find_aux(LuaState l, int find)
        {
            CharPtr s = LuaLCheckLString(l, 1, out uint l1);
            string pattern = LuaLCheckLString(l, 2, out uint l2);
            LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                l.ExecutionContext.Script.CompatibilityVersion
            );
            CharPtr p = PatchPattern(pattern, version);

            ptrdiff_t init = Posrelat(LuaLOptInteger(l, 3, 1), l1) - 1;
            if (init < 0)
            {
                init = 0;
            }
            else if ((uint)(init) > l1)
            {
                // Lua 5.1 clamps an out-of-range start to the end and can still match an empty
                // pattern there. Lua 5.2+ instead report no match when the start is past len+1.
                if (version >= LuaCompatibilityVersion.Lua52)
                {
                    LuaPushNil(l);
                    return 1;
                }

                init = (ptrdiff_t)l1;
            }

            if (
                (find != 0)
                && (
                    (LuaToBoolean(l, 4) != 0)
                    || /* explicit request? */
                    StringFindAny(p, SPECIALS).IsNull
                )
            )
            { /* or no special characters? */
                /* do a plain search; use the original pattern so an embedded NUL stays a byte */
                CharPtr s2 =
                    Lmemfind(s + init, (uint)(l1 - init), new CharPtr(pattern), (uint)(l2));
                if (!s2.IsNull)
                {
                    LuaPushInteger(l, s2 - s + 1);
                    LuaPushInteger(l, (int)(s2 - s + l2));
                    return 2;
                }
            }
            else
            {
                MatchState ms = RentMatchState();
                try
                {
                    int anchor = 0;
                    if (p[0] == '^')
                    {
                        p = p.Next();
                        anchor = 1;
                    }
                    CharPtr s1 = s + init;
                    ms.l = l;
                    ms.isLua51 = version == LuaCompatibilityVersion.Lua51;
                    ms.matchdepth = MAXCCALLS;
                    ms.srcInit = s;
                    ms.srcEnd = s + l1;
                    ms.patternEnd = p.text.Length;
                    do
                    {
                        CharPtr res;
                        ms.level = 0;
                        // LuaAssert(ms.matchdepth == MAXCCALLS);
                        ms.matchdepth = MAXCCALLS;
                        if (!(res = Match(ms, s1, p)).IsNull)
                        {
                            if (find != 0)
                            {
                                LuaPushInteger(l, s1 - s + 1); /* start */
                                LuaPushInteger(l, res - s); /* end */
                                return push_captures(ms, CharPtr.Null, CharPtr.Null) + 2;
                            }
                            else
                            {
                                return push_captures(ms, s1, res);
                            }
                        }
                    } while (((s1 = s1.Next()) <= ms.srcEnd) && (anchor == 0));
                }
                finally
                {
                    ReturnMatchState(ms);
                }
            }
            LuaPushNil(l); /* not found */
            return 1;
        }

        public static int str_find(LuaState l)
        {
            return str_find_aux(l, 1);
        }

        public static int str_match(LuaState l)
        {
            return str_find_aux(l, 0);
        }

        private class GMatchAuxData
        {
            public CharPtr s;
            public CharPtr p;
            public uint ls;
            public uint pos;
            public CharPtr lastMatch;
            public bool isLua51;
            public bool skipRepeatedEmpty;
        }

        private static int gmatch_aux(LuaState l, GMatchAuxData auxdata)
        {
            MatchState ms = RentMatchState();
            try
            {
                uint ls = auxdata.ls;
                CharPtr s = auxdata.s;
                CharPtr p = auxdata.p;
                CharPtr src;
                ms.l = l;
                ms.isLua51 = auxdata.isLua51;
                ms.matchdepth = MAXCCALLS;
                ms.srcInit = s;
                ms.srcEnd = s + ls;
                ms.patternEnd = p.text.Length;
                for (src = s + auxdata.pos; src <= ms.srcEnd; src = src.Next())
                {
                    CharPtr e;
                    ms.level = 0;
                    //LuaAssert(ms.matchdepth == MAXCCALLS);
                    ms.matchdepth = MAXCCALLS;

                    if (!(e = Match(ms, src, p)).IsNull)
                    {
                        if (auxdata.skipRepeatedEmpty)
                        {
                            if (e == auxdata.lastMatch)
                            {
                                continue; /* empty match at the last match's end */
                            }

                            auxdata.pos = (uint)(e - s);
                            auxdata.lastMatch = e;
                            return push_captures(ms, src, e);
                        }

                        lua_Integer newstart = e - s;
                        if (e == src)
                        {
                            newstart++; /* empty match? go at least one position */
                        }

                        auxdata.pos = (uint)newstart;
                        return push_captures(ms, src, e);
                    }
                }
                return 0; /* not found */
            }
            finally
            {
                ReturnMatchState(ms);
            }
        }

        private static LuaValue gmatch_aux_2(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            return executionContext.EmulateClassicCall(args, "gmatch", gmatch_aux_3);
        }

        private static int gmatch_aux_3(LuaState l)
        {
            return gmatch_aux(l, (GMatchAuxData)l.ExecutionContext.AdditionalData);
        }

        public static int str_gmatch(LuaState l)
        {
            CallbackFunction c = CallbackFunction.FromArgumentView(
                l.ExecutionContext.Script,
                gmatch_aux_2,
                "gmatch"
            );
            string s = ArgAsType(l, 1, DataType.String, false).String;
            LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                l.ExecutionContext.Script.CompatibilityVersion
            );
            string p = PatchPattern(ArgAsType(l, 2, DataType.String, false).String, version);

            // Lua 5.4 added optional 'init' parameter (§6.4.1)
            uint startPos = 0;
            if (version >= LuaCompatibilityVersion.Lua54)
            {
                // Get init parameter (default 1 in Lua terms = position 0 in C# terms)
                ptrdiff_t init = Posrelat(LuaLOptInteger(l, 3, 1), (uint)s.Length) - 1;
                if (init < 0)
                {
                    init = 0;
                }
                else if (init > s.Length + 1)
                {
                    // A start past len+1 yields no matches; len+1 itself is the one-past-end
                    // position that can still produce an empty match.
                    init = s.Length + 1;
                }
                startPos = (uint)init;
            }
            // For Lua 5.1-5.3, the third argument is ignored (always starts at position 0)

            c.AdditionalData = new GMatchAuxData()
            {
                s = new CharPtr(s),
                p = new CharPtr(p),
                ls = (uint)s.Length,
                pos = startPos,
                isLua51 = version == LuaCompatibilityVersion.Lua51,
                skipRepeatedEmpty = version >= LuaCompatibilityVersion.Lua53,
            };

            l.Push(LuaValue.NewCallback(c));

            return 1;
        }

        private static int gfind_nodef(LuaState l)
        {
            return LuaLError(
                l,
                LuaQuoteLiteral("string.gfind")
                    + " was renamed to "
                    + LuaQuoteLiteral("string.gmatch")
            );
        }

        private static void add_onecapture(MatchState ms, LuaLBuffer b, int i, CharPtr s, CharPtr e)
        {
            if (i >= ms.level)
            {
                if (i == 0) /* ms.level == 0, too */
                {
                    s.AppendTo(b.StringBuilder, e - s); /* add whole match */
                    return;
                }

                LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                    ms.l.ExecutionContext.Script.CompatibilityVersion
                );
                if (version >= LuaCompatibilityVersion.Lua53)
                {
                    LuaLError(ms.l, "invalid capture index %{0}", i + 1);
                }

                LuaLError(ms.l, "invalid capture index");
                return;
            }

            ptrdiff_t l = ms.capture[i].len;
            if (l == CAP_UNFINISHED)
            {
                LuaLError(ms.l, "unfinished capture");
            }

            if (l == CAP_POSITION)
            {
                b.StringBuilder.Append(ms.capture[i].init - ms.srcInit + 1);
            }
            else
            {
                ms.capture[i].init.AppendTo(b.StringBuilder, (int)l);
            }
        }

        private static void add_s(MatchState ms, LuaLBuffer b, CharPtr s, CharPtr e)
        {
            uint i;
            CharPtr news = LuaToLString(ms.l, 3, out uint l);
            for (i = 0; i < l; i++)
            {
                if (news[i] != L_ESC)
                {
                    LuaLAddChar(b, news[i]);
                }
                else
                {
                    i++; /* skip ESC */
                    if (!IsDigit((char)(news[i])))
                    {
                        if (news[i] != L_ESC)
                        {
                            // Lua 5.2+ rejects invalid % escapes; Lua 5.1 treats them as literal chars
                            LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                                ms.l.ExecutionContext.Script.CompatibilityVersion
                            );
                            if (version >= LuaCompatibilityVersion.Lua52)
                            {
                                LuaLError(ms.l, "invalid use of '%' in replacement string");
                            }
                        }
                        LuaLAddChar(b, news[i]);
                    }
                    else if (news[i] == '0')
                    {
                        s.AppendTo(b.StringBuilder, e - s);
                    }
                    else
                    {
                        add_onecapture(ms, b, news[i] - '1', s, e);
                    }
                }
            }
        }

        private static void add_value(MatchState ms, LuaLBuffer b, CharPtr s, CharPtr e)
        {
            LuaState l = ms.l;
            switch (LuaType(l, 3))
            {
                case LuaTypeNumber:
                case LuaTypeString:
                {
                    add_s(ms, b, s, e);
                    return;
                }
                // case LuaTypeUserData: /// +++ does this make sense ??
                case LuaTypeFunction:
                {
                    int n;
                    LuaPushValue(l, 3);
                    n = push_captures(ms, s, e);
                    LuaCall(l, n, 1);
                    break;
                }
                case LuaTypeTable:
                {
                    push_onecapture(ms, 0, s, e);
                    LuaGetTable(l, 3);
                    break;
                }
            }
            if (LuaToBoolean(l, -1) == 0)
            { /* nil or false? */
                LuaPop(l, 1);
                LuaPushLString(l, s, (uint)(e - s)); /* keep original text */
            }
            else if (LuaIsString(l, -1) == 0)
            {
                LuaLError(l, "invalid replacement value (a {0})", LuaLTypeName(l, -1));
            }

            LuaLAddValue(b); /* add result to accumulator */
        }

        public static int str_gsub(LuaState l)
        {
            LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                l.ExecutionContext.Script.CompatibilityVersion
            );
            CharPtr src = LuaLCheckLString(l, 1, out uint srcl);
            CharPtr p = PatchPattern(LuaLCheckStringStr(l, 2), version);
            int tr = LuaType(l, 3);
            int maxS = LuaLOptInt(l, 4, (int)(srcl + 1));
            int anchor = 0;
            if (p[0] == '^')
            {
                p = p.Next();
                anchor = 1;
            }
            int n = 0;
            MatchState ms = RentMatchState();
            try
            {
                LuaLBuffer b = new(l, Math.Min((int)srcl + 16, 4096));
                LuaLArgCheck(
                    l,
                    tr == LuaTypeNumber
                        || tr == LuaTypeString
                        || tr == LuaTypeFunction
                        || tr == LuaTypeTable
                        || tr == LuaTypeUserData,
                    3,
                    "string/function/table expected"
                );
                LuaLBuffInit(l, b);
                ms.l = l;
                ms.isLua51 = version == LuaCompatibilityVersion.Lua51;
                ms.matchdepth = MAXCCALLS;
                ms.srcInit = src;
                ms.srcEnd = src + srcl;
                ms.patternEnd = p.text.Length;
                CharPtr lastMatch = CharPtr.Null;
                bool skipRepeatedEmpty = version >= LuaCompatibilityVersion.Lua53;
                while (n < maxS)
                {
                    CharPtr e;
                    ms.level = 0;
                    //LuaAssert(ms.matchdepth == MAXCCALLS);
                    ms.matchdepth = MAXCCALLS;
                    e = Match(ms, src, p);
                    // Lua 5.3+ skip an empty match at the end of the previous match.
                    bool matched = !e.IsNull && (!skipRepeatedEmpty || e != lastMatch);
                    if (matched)
                    {
                        n++;
                        add_value(ms, b, src, e);
                        lastMatch = e;
                    }

                    if (matched && (skipRepeatedEmpty || e > src))
                    {
                        src = e;
                    }
                    else if (src < ms.srcEnd)
                    {
                        char c = src[0];
                        src = src.Next();
                        LuaLAddChar(b, c);
                    }
                    else
                    {
                        break;
                    }

                    if (anchor != 0)
                    {
                        break;
                    }
                }
                LuaLAddLString(b, src, (uint)(ms.srcEnd - src));
                LuaLPushResult(b);
                LuaPushInteger(l, n); /* number of substitutions */
                return 2;
            }
            finally
            {
                ReturnMatchState(ms);
            }
        }

        /* }====================================================== */

        private static string PatchPattern(string pattern, LuaCompatibilityVersion version)
        {
            if (version != LuaCompatibilityVersion.Lua51)
            {
                // Lua 5.2+ match against the pattern length, so embedded NULs stay literal.
                return pattern;
            }

            // Lua 5.1's matcher stops at the first NUL in a pattern.
            int nul = pattern.IndexOf('\0', StringComparison.Ordinal);
            return nul < 0 ? pattern : pattern.Substring(0, nul);
        }
    }
}
