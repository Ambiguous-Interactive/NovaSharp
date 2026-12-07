namespace WallstopStudios.NovaSharp.Interpreter.Interop
{
    using System;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.Errors;

    /// <summary>
    /// Describes a runtime-owned userdata that Lua can only pass around, such as a prepared
    /// <c>dynamic</c> expression or JSON null: like a Lua userdata without a metatable, it has
    /// no fields, no metamethods, and <c>tostring</c> prints its address.
    /// </summary>
    internal sealed class OpaqueUserDataDescriptor : IUserDataDescriptorTryAccess
    {
        /// <summary>
        /// Initializes a descriptor for values of <paramref name="type"/>.
        /// </summary>
        /// <param name="name">The name diagnostics use for the value.</param>
        /// <param name="type">The CLR type of the values, which may be static (no object).</param>
        internal OpaqueUserDataDescriptor(string name, Type type)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Type = type ?? throw new ArgumentNullException(nameof(type));
        }

        /// <inheritdoc />
        public string Name { get; }

        /// <inheritdoc />
        public Type Type { get; }

        /// <inheritdoc />
        public bool TryIndex(
            Script script,
            object obj,
            LuaValue index,
            bool isDirectIndexing,
            out LuaValue value
        )
        {
            throw CreateIndexError();
        }

        /// <inheritdoc />
        public bool SetIndex(
            Script script,
            object obj,
            LuaValue index,
            LuaValue value,
            bool isDirectIndexing
        )
        {
            throw CreateIndexError();
        }

        /// <inheritdoc />
        public string AsString(object obj)
        {
            return null;
        }

        /// <inheritdoc />
        public bool TryMetaIndex(Script script, object obj, string metaname, out LuaValue value)
        {
            value = LuaValue.Nil;
            return false;
        }

        /// <inheritdoc />
        public bool IsTypeCompatible(Type type, object obj)
        {
            return type != null && type.IsInstanceOfType(obj);
        }

        private static ScriptRuntimeException CreateIndexError()
        {
            return new ScriptRuntimeException("attempt to index a userdata value");
        }
    }
}
