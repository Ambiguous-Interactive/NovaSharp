namespace WallstopStudios.NovaSharp.Interpreter.Execution
{
    using System;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using global::NovaSharp;

    /// <summary>
    /// Stack-resident argument carrier for one fixed callback argument.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct CallArguments1
    {
        private LuaValue _arg0;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void Init(ref CallArguments1 args, in LuaValue arg0)
        {
            args._arg0 = arg0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal ReadOnlySpan<LuaValue> AsSpan()
        {
            return MemoryMarshal.CreateReadOnlySpan(ref _arg0, 1);
        }
    }

    /// <summary>
    /// Stack-resident argument carrier for two fixed callback arguments.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct CallArguments2
    {
        private LuaValue _arg0;
        private LuaValue _arg1;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void Init(ref CallArguments2 args, in LuaValue arg0, in LuaValue arg1)
        {
            args._arg0 = arg0;
            args._arg1 = arg1;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal ReadOnlySpan<LuaValue> AsSpan()
        {
            return MemoryMarshal.CreateReadOnlySpan(ref _arg0, 2);
        }
    }

    /// <summary>
    /// Stack-resident argument carrier for three fixed callback arguments.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct CallArguments3
    {
        private LuaValue _arg0;
        private LuaValue _arg1;
        private LuaValue _arg2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void Init(
            ref CallArguments3 args,
            in LuaValue arg0,
            in LuaValue arg1,
            in LuaValue arg2
        )
        {
            args._arg0 = arg0;
            args._arg1 = arg1;
            args._arg2 = arg2;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal ReadOnlySpan<LuaValue> AsSpan()
        {
            return MemoryMarshal.CreateReadOnlySpan(ref _arg0, 3);
        }
    }

    /// <summary>
    /// Stack-resident argument carrier for four fixed callback arguments.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct CallArguments4
    {
        private LuaValue _arg0;
        private LuaValue _arg1;
        private LuaValue _arg2;
        private LuaValue _arg3;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void Init(
            ref CallArguments4 args,
            in LuaValue arg0,
            in LuaValue arg1,
            in LuaValue arg2,
            in LuaValue arg3
        )
        {
            args._arg0 = arg0;
            args._arg1 = arg1;
            args._arg2 = arg2;
            args._arg3 = arg3;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal ReadOnlySpan<LuaValue> AsSpan()
        {
            return MemoryMarshal.CreateReadOnlySpan(ref _arg0, 4);
        }
    }

    /// <summary>
    /// Stack-resident argument carrier for five fixed callback arguments.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct CallArguments5
    {
        private LuaValue _arg0;
        private LuaValue _arg1;
        private LuaValue _arg2;
        private LuaValue _arg3;
        private LuaValue _arg4;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void Init(
            ref CallArguments5 args,
            in LuaValue arg0,
            in LuaValue arg1,
            in LuaValue arg2,
            in LuaValue arg3,
            in LuaValue arg4
        )
        {
            args._arg0 = arg0;
            args._arg1 = arg1;
            args._arg2 = arg2;
            args._arg3 = arg3;
            args._arg4 = arg4;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal ReadOnlySpan<LuaValue> AsSpan()
        {
            return MemoryMarshal.CreateReadOnlySpan(ref _arg0, 5);
        }
    }

    /// <summary>
    /// Stack-resident argument carrier for six fixed callback arguments.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct CallArguments6
    {
        private LuaValue _arg0;
        private LuaValue _arg1;
        private LuaValue _arg2;
        private LuaValue _arg3;
        private LuaValue _arg4;
        private LuaValue _arg5;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void Init(
            ref CallArguments6 args,
            in LuaValue arg0,
            in LuaValue arg1,
            in LuaValue arg2,
            in LuaValue arg3,
            in LuaValue arg4,
            in LuaValue arg5
        )
        {
            args._arg0 = arg0;
            args._arg1 = arg1;
            args._arg2 = arg2;
            args._arg3 = arg3;
            args._arg4 = arg4;
            args._arg5 = arg5;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal ReadOnlySpan<LuaValue> AsSpan()
        {
            return MemoryMarshal.CreateReadOnlySpan(ref _arg0, 6);
        }
    }

    /// <summary>
    /// Stack-resident argument carrier for seven fixed callback arguments.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct CallArguments7
    {
        private LuaValue _arg0;
        private LuaValue _arg1;
        private LuaValue _arg2;
        private LuaValue _arg3;
        private LuaValue _arg4;
        private LuaValue _arg5;
        private LuaValue _arg6;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal static void Init(
            ref CallArguments7 args,
            in LuaValue arg0,
            in LuaValue arg1,
            in LuaValue arg2,
            in LuaValue arg3,
            in LuaValue arg4,
            in LuaValue arg5,
            in LuaValue arg6
        )
        {
            args._arg0 = arg0;
            args._arg1 = arg1;
            args._arg2 = arg2;
            args._arg3 = arg3;
            args._arg4 = arg4;
            args._arg5 = arg5;
            args._arg6 = arg6;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal ReadOnlySpan<LuaValue> AsSpan()
        {
            return MemoryMarshal.CreateReadOnlySpan(ref _arg0, 7);
        }
    }
}
