namespace WallstopStudios.NovaSharp.Interpreter.LuaPort.LuaStateInterop
{
    using System.Text;

    internal class LuaLBuffer
    {
        public StringBuilder StringBuilder { get; private set; }
        public LuaState LuaState { get; private set; }

        public LuaLBuffer(LuaState l)
            : this(l, 0) { }

        public LuaLBuffer(LuaState l, int capacity)
        {
            StringBuilder = new StringBuilder(capacity);
            LuaState = l;
        }
    }
}
