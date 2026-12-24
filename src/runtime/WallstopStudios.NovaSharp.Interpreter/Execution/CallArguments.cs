namespace WallstopStudios.NovaSharp.Interpreter.Execution
{
    using System.Runtime.InteropServices;
    using global::NovaSharp;

    /// <summary>
    /// Stack-resident argument carrier for one fixed callback argument.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct CallArguments1
    {
        internal LuaValue _arg0;

        internal CallArguments1(LuaValue arg0)
        {
            _arg0 = arg0;
        }
    }

    /// <summary>
    /// Stack-resident argument carrier for two fixed callback arguments.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct CallArguments2
    {
        internal LuaValue _arg0;
        internal LuaValue _arg1;

        internal CallArguments2(LuaValue arg0, LuaValue arg1)
        {
            _arg0 = arg0;
            _arg1 = arg1;
        }
    }

    /// <summary>
    /// Stack-resident argument carrier for three fixed callback arguments.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct CallArguments3
    {
        internal LuaValue _arg0;
        internal LuaValue _arg1;
        internal LuaValue _arg2;

        internal CallArguments3(LuaValue arg0, LuaValue arg1, LuaValue arg2)
        {
            _arg0 = arg0;
            _arg1 = arg1;
            _arg2 = arg2;
        }
    }

    /// <summary>
    /// Stack-resident argument carrier for four fixed callback arguments.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct CallArguments4
    {
        internal LuaValue _arg0;
        internal LuaValue _arg1;
        internal LuaValue _arg2;
        internal LuaValue _arg3;

        internal CallArguments4(LuaValue arg0, LuaValue arg1, LuaValue arg2, LuaValue arg3)
        {
            _arg0 = arg0;
            _arg1 = arg1;
            _arg2 = arg2;
            _arg3 = arg3;
        }
    }

    /// <summary>
    /// Stack-resident argument carrier for five fixed callback arguments.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct CallArguments5
    {
        internal LuaValue _arg0;
        internal LuaValue _arg1;
        internal LuaValue _arg2;
        internal LuaValue _arg3;
        internal LuaValue _arg4;

        internal CallArguments5(
            LuaValue arg0,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4
        )
        {
            _arg0 = arg0;
            _arg1 = arg1;
            _arg2 = arg2;
            _arg3 = arg3;
            _arg4 = arg4;
        }
    }

    /// <summary>
    /// Stack-resident argument carrier for six fixed callback arguments.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct CallArguments6
    {
        internal LuaValue _arg0;
        internal LuaValue _arg1;
        internal LuaValue _arg2;
        internal LuaValue _arg3;
        internal LuaValue _arg4;
        internal LuaValue _arg5;

        internal CallArguments6(
            LuaValue arg0,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5
        )
        {
            _arg0 = arg0;
            _arg1 = arg1;
            _arg2 = arg2;
            _arg3 = arg3;
            _arg4 = arg4;
            _arg5 = arg5;
        }
    }

    /// <summary>
    /// Stack-resident argument carrier for seven fixed callback arguments.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct CallArguments7
    {
        internal LuaValue _arg0;
        internal LuaValue _arg1;
        internal LuaValue _arg2;
        internal LuaValue _arg3;
        internal LuaValue _arg4;
        internal LuaValue _arg5;
        internal LuaValue _arg6;

        internal CallArguments7(
            LuaValue arg0,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6
        )
        {
            _arg0 = arg0;
            _arg1 = arg1;
            _arg2 = arg2;
            _arg3 = arg3;
            _arg4 = arg4;
            _arg5 = arg5;
            _arg6 = arg6;
        }
    }
}
