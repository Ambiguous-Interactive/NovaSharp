namespace NovaSharp
{
    /// <summary>
    /// A CLR object that can create its own Lua representation.
    /// </summary>
    /// <remarks>
    /// The <c>[LuaObject]</c> source generator implements this interface explicitly on every
    /// <see cref="LuaObjectAttribute"/> type, so the member does not appear on the bound type.
    /// Hosts pass bound objects to <see cref="LuaEngine.CreateObject{T}(T)"/> instead of calling
    /// <see cref="CreateLuaValue(LuaEngine)"/> directly.
    /// </remarks>
    public interface ILuaObject
    {
        /// <summary>
        /// Creates a new Lua value that exposes this instance on <paramref name="engine"/>.
        /// </summary>
        /// <param name="engine">The engine that owns the created value.</param>
        /// <returns>
        /// A value owned by <paramref name="engine"/>. Each call creates a distinct value, so two
        /// calls for the same instance are not equal in Lua.
        /// </returns>
        public LuaValue CreateLuaValue(LuaEngine engine);
    }
}
