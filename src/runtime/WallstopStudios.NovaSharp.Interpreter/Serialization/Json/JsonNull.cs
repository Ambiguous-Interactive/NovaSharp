namespace WallstopStudios.NovaSharp.Interpreter.Serialization.Json
{
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Interop;

    /// <summary>
    /// The opaque userdata that represents a null value in a table converted from JSON.
    /// </summary>
    internal static class JsonNull
    {
        private static readonly OpaqueUserDataDescriptor Descriptor = new(
            "json null",
            typeof(JsonNull)
        );

        /// <summary>
        /// Detects whether the supplied value is the JSON null userdata.
        /// </summary>
        public static bool IsJsonNull(LuaValue v)
        {
            return v.Type == DataType.UserData
                && ReferenceEquals(v.UserData.Descriptor, Descriptor);
        }

        /// <summary>
        /// Creates a userdata value representing JSON null.
        /// </summary>
        public static LuaValue Create()
        {
            UserData.TryCreateStatic(Descriptor, out LuaValue value);
            return value;
        }
    }
}
