namespace WallstopStudios.NovaSharp.Interpreter.DataTypes
{
    /// <summary>
    /// Identifies pure, contextless built-in callbacks that may be evaluated directly by the VM
    /// without renting a CLR call frame or constructing an argument view.
    /// </summary>
    internal enum FastBuiltinKind : byte
    {
        None = 0,
        Sin = 1,
        Cos = 2,
        Sqrt = 3,
    }
}
