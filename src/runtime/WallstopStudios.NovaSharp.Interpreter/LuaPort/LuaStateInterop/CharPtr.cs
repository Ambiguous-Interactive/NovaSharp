namespace WallstopStudios.NovaSharp.Interpreter.LuaPort.LuaStateInterop
{
#pragma warning disable IDE1006 // Mirrors upstream Lua C API naming (snake_case preserved intentionally).
#pragma warning disable CA1720 // Legacy LuaPort identifiers intentionally match upstream pointer naming.
#pragma warning disable CA1725 // Legacy LuaPort overrides keep upstream parameter shapes for readability.

    //
    // This part taken from KopiLua - https://github.com/NLua/KopiLua
    //
    // =======================================================================================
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
    using System.Diagnostics;
    using System.Runtime.CompilerServices;
    using System.Text;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib.StringLib;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;

    /// <summary>
    /// A pointer-like view over a Lua string. The view keeps the string and an index instead of
    /// copying the bytes into a NUL-terminated <see cref="char" /> array, so a library call that
    /// works on an existing Lua string allocates nothing.
    /// </summary>
    /// <remarks>
    /// As with the original C pointers, reading at or past the end yields <c>'\0'</c>; embedded
    /// NUL characters are ordinary characters. All views derived from one pointer share the same
    /// string, which is what pointer subtraction and ordering assume.
    /// <para>
    /// Arithmetic and navigation on <see cref="Null"/> keep the null backing and do not throw;
    /// callers must not dereference or append from such a view. <see cref="ToString()"/> and
    /// <see cref="ToString(int)"/> return an empty string for a null view, matching the old array
    /// pointer. <see cref="AppendTo"/> rejects a null view.
    /// </para>
    /// </remarks>
    internal readonly struct CharPtr : IEquatable<CharPtr>
    {
        internal readonly string text;
        internal readonly int index;

        /// <summary>
        /// Gets a null-equivalent CharPtr instance.
        /// </summary>
        public static CharPtr Null => default;

        /// <summary>
        /// Returns true if this CharPtr represents a null pointer (no backing string).
        /// </summary>
        public bool IsNull
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => text == null;
        }

        public char this[int offset]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                int cursor = index + offset;
                // Reading the terminator position yields '\0' exactly like the old char[] view,
                // whose buffer carried a trailing NUL. Reads past it are not valid Lua accesses.
                return cursor >= text.Length ? '\0' : text[cursor];
            }
        }

        public char this[uint offset]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => this[(int)offset];
        }

        public char this[long offset]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => this[(int)offset];
        }

        public static implicit operator CharPtr(string str)
        {
            if (str == null)
            {
                return Null;
            }
            return new CharPtr(str);
        }

        public static CharPtr FromString(string value)
        {
            if (value == null)
            {
                return Null;
            }
            return new CharPtr(value);
        }

        public CharPtr(string str)
        {
            text = str ?? throw new ArgumentNullException(nameof(str));
            index = 0;
        }

        private CharPtr(string text, int index)
        {
            this.text = text;
            this.index = index;
        }

        public CharPtr(CharPtr ptr)
        {
            if (ptr.IsNull)
            {
                throw new ArgumentException("CharPtr cannot be null", nameof(ptr));
            }
            text = ptr.text;
            index = ptr.index;
        }

        public CharPtr(CharPtr ptr, int index)
        {
            if (ptr.IsNull)
            {
                throw new ArgumentException("CharPtr cannot be null", nameof(ptr));
            }
            text = ptr.text;
            this.index = index;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static CharPtr operator +(CharPtr ptr, int offset)
        {
            return new CharPtr(ptr.text, ptr.index + offset);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static CharPtr operator -(CharPtr ptr, int offset)
        {
            return new CharPtr(ptr.text, ptr.index - offset);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static CharPtr operator +(CharPtr ptr, uint offset)
        {
            return new CharPtr(ptr.text, ptr.index + (int)offset);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static CharPtr operator -(CharPtr ptr, uint offset)
        {
            return new CharPtr(ptr.text, ptr.index - (int)offset);
        }

        public static CharPtr Subtract(CharPtr ptr, int offset)
        {
            return ptr - offset;
        }

        public static CharPtr Subtract(CharPtr ptr, uint offset)
        {
            return ptr - offset;
        }

        public static int Subtract(CharPtr left, CharPtr right)
        {
            return left - right;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public CharPtr Next()
        {
            return new CharPtr(text, index + 1);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public CharPtr Prev()
        {
            return new CharPtr(text, index - 1);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public CharPtr Add(int ofs)
        {
            return new CharPtr(text, index + ofs);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public CharPtr Subtract(int ofs)
        {
            return new CharPtr(text, index - ofs);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public CharPtr Sub(int ofs)
        {
            return Subtract(ofs);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(CharPtr ptr, char ch)
        {
            return ptr[0] == ch;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(char ch, CharPtr ptr)
        {
            return ptr[0] == ch;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(CharPtr ptr, char ch)
        {
            return ptr[0] != ch;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(char ch, CharPtr ptr)
        {
            return ptr[0] != ch;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int operator -(CharPtr ptr1, CharPtr ptr2)
        {
            Debug.Assert(ReferenceEquals(ptr1.text, ptr2.text));
            return ptr1.index - ptr2.index;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator <(CharPtr ptr1, CharPtr ptr2)
        {
            Debug.Assert(ReferenceEquals(ptr1.text, ptr2.text));
            return ptr1.index < ptr2.index;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator <=(CharPtr ptr1, CharPtr ptr2)
        {
            Debug.Assert(ReferenceEquals(ptr1.text, ptr2.text));
            return ptr1.index <= ptr2.index;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator >(CharPtr ptr1, CharPtr ptr2)
        {
            Debug.Assert(ReferenceEquals(ptr1.text, ptr2.text));
            return ptr1.index > ptr2.index;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator >=(CharPtr ptr1, CharPtr ptr2)
        {
            Debug.Assert(ReferenceEquals(ptr1.text, ptr2.text));
            return ptr1.index >= ptr2.index;
        }

        public static int Compare(CharPtr left, CharPtr right)
        {
            Debug.Assert(ReferenceEquals(left.text, right.text));

            if (left.index == right.index)
            {
                return 0;
            }

            return left.index < right.index ? -1 : 1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(CharPtr ptr1, CharPtr ptr2)
        {
            return ReferenceEquals(ptr1.text, ptr2.text) && (ptr1.index == ptr2.index);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(CharPtr ptr1, CharPtr ptr2)
        {
            return !(ptr1 == ptr2);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(CharPtr other)
        {
            return ReferenceEquals(text, other.text) && (index == other.index);
        }

        public override bool Equals(object obj)
        {
            return obj is CharPtr other && Equals(other);
        }

        public override int GetHashCode()
        {
            if (text == null)
            {
                return 0;
            }
            return HashCodeHelper.HashCode(RuntimeHelpers.GetHashCode(text), index);
        }

        /// <summary>
        /// Appends <paramref name="length" /> characters starting at this view to
        /// <paramref name="builder" /> without creating an intermediate string.
        /// </summary>
        public void AppendTo(StringBuilder builder, int length)
        {
            if (builder == null)
            {
                throw new ArgumentNullException(nameof(builder));
            }

            if (text == null)
            {
                throw new InvalidOperationException("Cannot append from a null CharPtr.");
            }

            int start = index;
            int available = text.Length - start;
            if (available <= 0 || length <= 0)
            {
                return;
            }

            builder.Append(text, start, Math.Min(length, available));
        }

        public override string ToString()
        {
            if (text == null)
            {
                return string.Empty;
            }

            int start = index;
            if (start >= text.Length)
            {
                return string.Empty;
            }

            int nul = text.IndexOf('\0', start);
            int end = nul < 0 ? text.Length : nul;
            return text.Substring(start, end - start);
        }

        public string ToString(int length)
        {
            if (text == null)
            {
                return string.Empty;
            }

            int start = index;
            int available = text.Length - start;
            if (available <= 0 || length <= 0)
            {
                return string.Empty;
            }

            int count = Math.Min(length, available);
            if (
                start == 0
                && count == text.Length
                && Encoding.UTF8.GetByteCount(text) > LuaStringFormat.ShortStringLimit
            )
            {
                // Reference Lua's captures are fresh strings; long strings therefore get a
                // distinct identity even when a capture covers the whole subject.
                return new string(text.AsSpan());
            }

            return text.Substring(start, count);
        }
    }
}
