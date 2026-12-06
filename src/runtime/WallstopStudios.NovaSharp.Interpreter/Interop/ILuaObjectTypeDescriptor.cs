namespace WallstopStudios.NovaSharp.Interpreter.Interop
{
    /// <summary>
    /// Marks the descriptor of a generated <c>[LuaObject]</c> binding, whose userdata compare and
    /// hash by the identity of the bound instance rather than by its CLR equality.
    /// </summary>
    internal interface ILuaObjectTypeDescriptor : IUserDataDescriptor { }
}
