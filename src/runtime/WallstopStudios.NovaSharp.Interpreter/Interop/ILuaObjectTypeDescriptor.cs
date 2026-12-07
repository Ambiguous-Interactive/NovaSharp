namespace WallstopStudios.NovaSharp.Interpreter.Interop
{
    /// <summary>
    /// Marks the descriptor of a generated <c>[LuaObject]</c> binding, whose userdata compare and
    /// hash by the identity of the bound instance rather than by its CLR equality.
    /// </summary>
    internal interface ILuaObjectTypeDescriptor : IUserDataDescriptor
    {
        /// <summary>
        /// Gets the bound CLR object that a value's storage holds: the instance itself, or a copy
        /// of a bound value type.
        /// </summary>
        public object GetClrObject(object storage);
    }
}
