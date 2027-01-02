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
    using System.Runtime.CompilerServices;
    using global::NovaSharp;
    using Cysharp.Text;
    using LuaPort.LuaStateInterop;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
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
        /// <summary>
        /// Per-call version and result storage, kept out of <see cref="MatchState"/> so the
        /// matcher's hot fields keep their compact layout.
        /// </summary>
        public sealed class MatchContext
        {
            public LuaCompatibilityVersion version;

            /// <summary>
            /// Capture values produced by the current call, reused by the next rent.
            /// </summary>
            public LuaValue[] results = new LuaValue[2 + LuaPatternMaxCaptures];
            public int resultCount;

            /// <summary>
            /// Releases the values a call left in <see cref="results"/>.
            /// </summary>
            public void Reset()
            {
                Array.Clear(results, 0, resultCount);
                resultCount = 0;
            }
        }

        public sealed class MatchState
        {
            public int matchdepth; /* control for recursive depth (to avoid C stack overflow) */
            public CharPtr srcInit; /* init of source string */
            public CharPtr srcEnd; /* end (`\0') of source string */
            public int patternEnd; /* end index in the pattern string */
            public MatchContext context;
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
                context = null!;
                isLua51 = false;
                level = 0;
                // Clear capture array to prevent holding references to old CharPtr data
                Array.Clear(capture, 0, capture.Length);
            }
        }

        // Thread-local pool for MatchState instances to avoid allocations in pattern matching
        [ThreadStatic]
        private static MatchState t_cachedMatchState;

        [ThreadStatic]
        private static MatchContext t_cachedMatchContext;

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
            }
            else
            {
                ms = new MatchState();
            }

            MatchContext context = t_cachedMatchContext;
            if (context != null)
            {
                t_cachedMatchContext = null!;
            }
            else
            {
                context = new MatchContext();
            }

            ms.context = context;
            return ms;
        }

        /// <summary>
        /// Returns a MatchState instance to the thread-local cache for reuse.
        /// </summary>
        private static void ReturnMatchState(MatchState ms)
        {
            MatchContext context = ms.context;
            context.Reset();
            // Clear the subject and captures before the state is cached on this thread.
            ms.Reset();
            t_cachedMatchContext = context;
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
                if (ms.context.version >= LuaCompatibilityVersion.Lua52)
                {
                    throw new ScriptRuntimeException("invalid capture index %{0}", l + 1);
                }

                throw new ScriptRuntimeException("invalid capture index");
            }

            return l;
        }

        private static ScriptRuntimeException PatternError(string message, params object[] args)
        {
            return new ScriptRuntimeException(message, args);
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

            throw PatternError("invalid pattern capture");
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
                        throw PatternError(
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
                            throw PatternError(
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
                throw PatternError("unbalanced pattern");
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
                throw PatternError("too many captures");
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
                throw PatternError("pattern too complex");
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
                                throw PatternError(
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

        private static LuaValue GetCaptureValue(MatchState ms, int i, CharPtr s, CharPtr e)
        {
            if (i >= ms.level)
            {
                if (i == 0) /* ms.level == 0, too */
                {
                    return LuaValue.NewString(s.ToString(e - s)); /* whole match */
                }

                if (ms.context.version >= LuaCompatibilityVersion.Lua53)
                {
                    throw PatternError("invalid capture index %{0}", i + 1);
                }

                throw PatternError("invalid capture index");
            }

            ptrdiff_t l = ms.capture[i].len;
            if (l == CAP_UNFINISHED)
            {
                throw PatternError("unfinished capture");
            }

            if (l == CAP_POSITION)
            {
                return LuaValue.NewNumber(ms.capture[i].init - ms.srcInit + 1);
            }

            return LuaValue.NewString(ms.capture[i].init.ToString((int)l));
        }

        private static int PushCaptures(MatchState ms, CharPtr s, CharPtr e, int offset)
        {
            int nlevels = ((ms.level == 0) && (!s.IsNull)) ? 1 : ms.level;
            LuaValue[] values = ms.context.results;
            for (int i = 0; i < nlevels; i++)
            {
                // Record every slot before extraction can throw, so the pooled array
                // never keeps a subject substring alive after the call.
                ms.context.resultCount = offset + i + 1;
                values[offset + i] = GetCaptureValue(ms, i, s, e);
            }

            return nlevels; /* number of strings pushed */
        }

        private static LuaValue PackCaptures(ReadOnlySpan<LuaValue> values, int count)
        {
            if (count == 0)
            {
                return LuaValue.Nil;
            }

            if (count == 1)
            {
                return values[0];
            }

            return LuaValue.NewTuple(values.Slice(0, count).ToArray());
        }

        private static int OptionalInteger(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args,
            int argNum,
            string functionName,
            int defaultValue
        )
        {
            LuaValue value = args.AsType(
                executionContext,
                argNum,
                functionName,
                DataType.Number,
                true
            );

            return value.IsNil ? defaultValue : (int)value.Number;
        }

        private static LuaValue FindAux(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args,
            string functionName,
            bool find
        )
        {
            string subject = args.AsType(
                executionContext,
                0,
                functionName,
                DataType.String,
                false
            ).String;
            string pattern = args.AsType(
                executionContext,
                1,
                functionName,
                DataType.String,
                false
            ).String;
            CharPtr s = subject;
            uint l1 = (uint)subject.Length;
            uint l2 = (uint)pattern.Length;
            LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                executionContext.Script.CompatibilityVersion
            );
            CharPtr p = PatchPattern(pattern, version);

            ptrdiff_t init =
                Posrelat(OptionalInteger(executionContext, args, 2, functionName, 1), l1) - 1;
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
                    return LuaValue.Nil;
                }

                init = (ptrdiff_t)l1;
            }

            if (
                find
                && (
                    args[3].CastToBool()
                    || /* explicit request? */
                    StringFindAny(p, SPECIALS).IsNull
                )
            )
            { /* or no special characters? */
                /* do a plain search; use the original pattern so an embedded NUL stays a byte */
                CharPtr s2 = Lmemfind(s + init, (uint)(l1 - init), new CharPtr(pattern), l2);
                if (!s2.IsNull)
                {
                    return LuaValue.NewTuple(
                        LuaValue.NewNumber(s2 - s + 1),
                        LuaValue.NewNumber((int)(s2 - s + l2))
                    );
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
                    ms.context.version = version;
                    ms.isLua51 = version == LuaCompatibilityVersion.Lua51;
                    ms.matchdepth = MAXCCALLS;
                    ms.srcInit = s;
                    ms.srcEnd = s + l1;
                    ms.patternEnd = p.text.Length;
                    Span<LuaValue> values = ms.context.results;
                    do
                    {
                        CharPtr res;
                        ms.level = 0;
                        // LuaAssert(ms.matchdepth == MAXCCALLS);
                        ms.matchdepth = MAXCCALLS;
                        if (!(res = Match(ms, s1, p)).IsNull)
                        {
                            if (find)
                            {
                                values[0] = LuaValue.NewNumber(s1 - s + 1); /* start */
                                values[1] = LuaValue.NewNumber(res - s); /* end */
                                int captures = PushCaptures(ms, CharPtr.Null, CharPtr.Null, 2);
                                return PackCaptures(values, captures + 2);
                            }

                            int count = PushCaptures(ms, s1, res, 0);
                            return PackCaptures(values, count);
                        }
                    } while (((s1 = s1.Next()) <= ms.srcEnd) && (anchor == 0));
                }
                finally
                {
                    ReturnMatchState(ms);
                }
            }

            return LuaValue.Nil; /* not found */
        }

        public static LuaValue StringFind(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args
        )
        {
            return FindAux(executionContext, args, "find", true);
        }

        public static LuaValue StringMatch(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args
        )
        {
            return FindAux(executionContext, args, "match", false);
        }

        private class GMatchAuxData
        {
            public CharPtr s;
            public CharPtr p;
            public uint ls;
            public uint pos;
            public CharPtr lastMatch;
            public LuaCompatibilityVersion version;
            public bool skipRepeatedEmpty;
        }

        private static LuaValue GMatchAux(
            ScriptExecutionContext executionContext,
            GMatchAuxData auxdata
        )
        {
            MatchState ms = RentMatchState();
            try
            {
                uint ls = auxdata.ls;
                CharPtr s = auxdata.s;
                CharPtr p = auxdata.p;
                CharPtr src;
                ms.context.version = auxdata.version;
                ms.isLua51 = auxdata.version == LuaCompatibilityVersion.Lua51;
                ms.matchdepth = MAXCCALLS;
                ms.srcInit = s;
                ms.srcEnd = s + ls;
                ms.patternEnd = p.text.Length;
                Span<LuaValue> values = ms.context.results;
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
                            int count = PushCaptures(ms, src, e, 0);
                            return PackCaptures(values, count);
                        }

                        lua_Integer newstart = e - s;
                        if (e == src)
                        {
                            newstart++; /* empty match? go at least one position */
                        }

                        auxdata.pos = (uint)newstart;
                        int captures = PushCaptures(ms, src, e, 0);
                        return PackCaptures(values, captures);
                    }
                }
                return LuaValue.Nil; /* not found */
            }
            finally
            {
                ReturnMatchState(ms);
            }
        }

        private static LuaValue GMatchAuxCallback(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args
        )
        {
            return GMatchAux(executionContext, (GMatchAuxData)executionContext.AdditionalData);
        }

        public static LuaValue StringGMatch(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args
        )
        {
            string subject = args.AsType(
                executionContext,
                0,
                "gmatch",
                DataType.String,
                false
            ).String;
            LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                executionContext.Script.CompatibilityVersion
            );
            string pattern = PatchPattern(
                args.AsType(executionContext, 1, "gmatch", DataType.String, false).String,
                version
            );

            // Lua 5.4 added optional 'init' parameter (§6.4.1)
            uint startPos = 0;
            if (version >= LuaCompatibilityVersion.Lua54)
            {
                // Get init parameter (default 1 in Lua terms = position 0 in C# terms)
                ptrdiff_t init =
                    Posrelat(
                        OptionalInteger(executionContext, args, 2, "gmatch", 1),
                        (uint)subject.Length
                    ) - 1;
                if (init < 0)
                {
                    init = 0;
                }
                else if (init > subject.Length + 1)
                {
                    // A start past len+1 yields no matches; len+1 itself is the one-past-end
                    // position that can still produce an empty match.
                    init = subject.Length + 1;
                }
                startPos = (uint)init;
            }
            // For Lua 5.1-5.3, the third argument is ignored (always starts at position 0)

            CallbackFunction callback = CallbackFunction.FromArgumentView(
                executionContext.Script,
                GMatchAuxCallback,
                "gmatch"
            );
            callback.AdditionalData = new GMatchAuxData()
            {
                s = new CharPtr(subject),
                p = new CharPtr(pattern),
                ls = (uint)subject.Length,
                pos = startPos,
                version = version,
                skipRepeatedEmpty = version >= LuaCompatibilityVersion.Lua53,
            };

            return LuaValue.NewCallback(callback);
        }

        private static void AppendSlice(
            ref Utf16ValueStringBuilder builder,
            CharPtr value,
            int length
        )
        {
            if (value.IsNull)
            {
                throw new InvalidOperationException("Cannot append from a null CharPtr.");
            }

            int start = value.index;
            int available = value.text.Length - start;
            if (available <= 0 || length <= 0)
            {
                return;
            }

            builder.Append(value.text.AsSpan(start, Math.Min(length, available)));
        }

        private static void AppendCapture(
            MatchState ms,
            ref Utf16ValueStringBuilder builder,
            int i,
            CharPtr s,
            CharPtr e
        )
        {
            if (i >= ms.level)
            {
                if (i == 0) /* ms.level == 0, too */
                {
                    AppendSlice(ref builder, s, e - s); /* add whole match */
                    return;
                }

                if (ms.context.version >= LuaCompatibilityVersion.Lua53)
                {
                    throw PatternError("invalid capture index %{0}", i + 1);
                }

                throw PatternError("invalid capture index");
            }

            ptrdiff_t l = ms.capture[i].len;
            if (l == CAP_UNFINISHED)
            {
                throw PatternError("unfinished capture");
            }

            if (l == CAP_POSITION)
            {
                builder.Append(ms.capture[i].init - ms.srcInit + 1);
            }
            else
            {
                AppendSlice(ref builder, ms.capture[i].init, (int)l);
            }
        }

        private static void AppendS(
            MatchState ms,
            ref Utf16ValueStringBuilder builder,
            string replacement,
            CharPtr s,
            CharPtr e
        )
        {
            uint l = (uint)replacement.Length;
            CharPtr news = replacement;
            for (uint i = 0; i < l; i++)
            {
                if (news[i] != L_ESC)
                {
                    builder.Append(news[i]);
                }
                else
                {
                    i++; /* skip ESC */
                    if (!IsDigit(news[i]))
                    {
                        if (news[i] != L_ESC)
                        {
                            // Lua 5.2+ rejects invalid % escapes; Lua 5.1 treats them as literal chars
                            if (ms.context.version >= LuaCompatibilityVersion.Lua52)
                            {
                                throw PatternError("invalid use of '%' in replacement string");
                            }
                        }
                        builder.Append(news[i]);
                    }
                    else if (news[i] == '0')
                    {
                        AppendSlice(ref builder, s, e - s);
                    }
                    else
                    {
                        AppendCapture(ms, ref builder, news[i] - '1', s, e);
                    }
                }
            }
        }

        private static bool AppendValue(
            in ScriptExecutionContext executionContext,
            MatchState ms,
            ref Utf16ValueStringBuilder builder,
            CharPtr s,
            CharPtr e,
            in LuaValue replacement
        )
        {
            if (replacement.Type == DataType.Function || replacement.Type == DataType.ClrFunction)
            {
                int n = PushCaptures(ms, s, e, 0);
                LuaValue result = executionContext.CallLibrary(
                    replacement,
                    ms.context.results.AsSpan(0, n)
                );
                return AppendReplacementResult(ref builder, ms.context.version, result, s, e);
            }

            if (replacement.Type == DataType.Table)
            {
                return AppendTableValue(in executionContext, ms, ref builder, s, e, replacement);
            }

            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool AppendTableValue(
            in ScriptExecutionContext executionContext,
            MatchState ms,
            ref Utf16ValueStringBuilder builder,
            CharPtr s,
            CharPtr e,
            in LuaValue replacement
        )
        {
            LuaValue key = GetCaptureValue(ms, 0, s, e);
            LuaValue value = executionContext.HasProcessor
                ? TableIndexAccess.GetStrict(
                    executionContext,
                    executionContext.ActiveProcessor,
                    replacement,
                    key
                )
                : replacement.Table.GetValue(key);
            return AppendReplacementResult(ref builder, ms.context.version, value, s, e);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static bool AppendReplacementResult(
            ref Utf16ValueStringBuilder builder,
            LuaCompatibilityVersion version,
            LuaValue result,
            CharPtr s,
            CharPtr e
        )
        {
            if (result.Type == DataType.YieldRequest)
            {
                throw ScriptRuntimeException.CannotYield();
            }

            LuaValue value = result.ToScalar();
            if (!value.CastToBool())
            { /* nil or false? */
                AppendSlice(ref builder, s, e - s); /* keep original text */
                return false;
            }

            if (value.Type != DataType.String && value.Type != DataType.Number)
            {
                throw PatternError(
                    "invalid replacement value (a {0})",
                    value.Type.ToErrorTypeString()
                );
            }

            if (value.Type == DataType.Number)
            {
                builder.Append(value.CastToString(version));
            }
            else
            {
                builder.Append(value.String);
            }

            return true;
        }

        private readonly struct GSubArguments
        {
            public readonly LuaCompatibilityVersion version;
            public readonly LuaValue replacement;
            public readonly int maxS;
            public readonly string subject;
            public readonly CharPtr src;
            public readonly CharPtr pattern;
            public readonly int anchor;
            public readonly string replacementText;
            public readonly int subjectLength;

            public GSubArguments(
                LuaCompatibilityVersion version,
                LuaValue replacement,
                int maxS,
                string subject,
                CharPtr src,
                CharPtr pattern,
                int anchor,
                string replacementText,
                int subjectLength
            )
            {
                this.version = version;
                this.replacement = replacement;
                this.maxS = maxS;
                this.subject = subject;
                this.src = src;
                this.pattern = pattern;
                this.anchor = anchor;
                this.replacementText = replacementText;
                this.subjectLength = subjectLength;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static GSubArguments ParseGSubArguments(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args
        )
        {
            string subject = args.AsType(
                executionContext,
                0,
                "gsub",
                DataType.String,
                false
            ).String;
            LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                executionContext.Script.CompatibilityVersion
            );
            string pattern = args.AsType(
                executionContext,
                1,
                "gsub",
                DataType.String,
                false
            ).String;
            LuaValue replacement = args[2];
            int maxS = OptionalInteger(
                executionContext,
                args,
                3,
                "gsub",
                (int)(subject.Length + 1)
            );
            CharPtr src = subject;
            CharPtr p = PatchPattern(pattern, version);
            int anchor = 0;
            if (p[0] == '^')
            {
                p = p.Next();
                anchor = 1;
            }

            bool validReplacement =
                replacement.Type == DataType.Number
                || replacement.Type == DataType.String
                || replacement.Type == DataType.Function
                || replacement.Type == DataType.ClrFunction
                || replacement.Type == DataType.Table;
            if (!validReplacement)
            {
                throw ScriptRuntimeException.BadArgument(
                    2,
                    "gsub",
                    "string/function/table expected"
                );
            }

            string replacementText = null;
            if (replacement.Type == DataType.Number)
            {
                replacementText = replacement.CastToString(version);
            }
            else if (replacement.Type == DataType.String)
            {
                replacementText = replacement.String;
            }

            return new GSubArguments(
                version,
                replacement,
                maxS,
                subject,
                src,
                p,
                anchor,
                replacementText,
                subject.Length
            );
        }

        public static LuaValue StringGSub(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args
        )
        {
            GSubArguments operations = ParseGSubArguments(executionContext, in args);
            CharPtr src = operations.src;

            int n = 0;
            bool changed = false;
            MatchState ms = RentMatchState();
            Utf16ValueStringBuilder builder = ZStringBuilder.Create();
            try
            {
                ms.context.version = operations.version;
                ms.isLua51 = operations.version == LuaCompatibilityVersion.Lua51;
                ms.matchdepth = MAXCCALLS;
                ms.srcInit = src;
                ms.srcEnd = src + operations.subjectLength;
                ms.patternEnd = operations.pattern.text.Length;
                CharPtr lastMatch = CharPtr.Null;
                bool skipRepeatedEmpty = operations.version >= LuaCompatibilityVersion.Lua53;
                while (n < operations.maxS)
                {
                    CharPtr e;
                    ms.level = 0;
                    //LuaAssert(ms.matchdepth == MAXCCALLS);
                    ms.matchdepth = MAXCCALLS;
                    e = Match(ms, src, operations.pattern);
                    // Lua 5.3+ skip an empty match at the end of the previous match.
                    bool matched = !e.IsNull && (!skipRepeatedEmpty || e != lastMatch);
                    if (matched)
                    {
                        n++;
                        if (operations.replacementText != null)
                        {
                            AppendS(ms, ref builder, operations.replacementText, src, e);
                            changed = true;
                        }
                        else
                        {
                            changed |= AppendValue(
                                executionContext,
                                ms,
                                ref builder,
                                src,
                                e,
                                operations.replacement
                            );
                        }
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
                        builder.Append(c);
                    }
                    else
                    {
                        break;
                    }

                    if (operations.anchor != 0)
                    {
                        break;
                    }
                }
                if (!changed)
                {
                    return LuaValue.NewTuple(
                        LuaValue.NewString(operations.subject),
                        LuaValue.NewNumber(n) /* number of substitutions */
                    );
                }

                AppendSlice(ref builder, src, ms.srcEnd - src);
                return LuaValue.NewTuple(
                    LuaValue.NewString(builder.ToString()),
                    LuaValue.NewNumber(n) /* number of substitutions */
                );
            }
            finally
            {
                builder.Dispose();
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
