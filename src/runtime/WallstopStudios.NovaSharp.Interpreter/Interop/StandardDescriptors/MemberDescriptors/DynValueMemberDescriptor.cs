namespace WallstopStudios.NovaSharp.Interpreter.Interop.StandardDescriptors.MemberDescriptors
{
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Interop.BasicDescriptors;

    /// <summary>
    /// Class providing a simple descriptor for constant DynValues in userdata
    /// </summary>
    internal sealed class DynValueMemberDescriptor : IMemberDescriptor
    {
        private readonly LuaValue _value;

        /// <summary>
        /// Initializes a new instance of the <see cref="DynValueMemberDescriptor"/> class.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <param name="value">The value.</param>
        public DynValueMemberDescriptor(string name, LuaValue value)
        {
            _value = value;
            Name = name;

            if (value.Type == DataType.ClrFunction)
            {
                MemberAccess = MemberDescriptorAccess.CanRead | MemberDescriptorAccess.CanExecute;
            }
            else
            {
                MemberAccess = MemberDescriptorAccess.CanRead;
            }
        }

        /// <summary>
        /// Gets a value indicating whether the described member is static.
        /// </summary>
        public bool IsStatic
        {
            get { return true; }
        }

        /// <summary>
        /// Gets the name of the member
        /// </summary>
        public string Name { get; private set; }

        /// <summary>
        /// Gets the types of access supported by this member
        /// </summary>
        public MemberDescriptorAccess MemberAccess { get; private set; }

        /// <summary>
        /// Gets the value of this member as a <see cref="LuaValue" /> to be exposed to scripts.
        /// </summary>
        /// <param name="script">The script.</param>
        /// <param name="obj">The object owning this member, or null if static.</param>
        /// <returns>
        /// The value of this member as a <see cref="LuaValue" />.
        /// </returns>
        public LuaValue GetValue(Script script, object obj)
        {
            return _value;
        }

        /// <summary>
        /// Sets the value of this member from a <see cref="LuaValue" />.
        /// </summary>
        /// <param name="script">The script.</param>
        /// <param name="obj">The object owning this member, or null if static.</param>
        /// <param name="value">The value to be set.</param>
        /// <exception cref="ScriptRuntimeException">userdata '{0}' cannot be written to.</exception>
        public void SetValue(Script script, object obj, LuaValue value)
        {
            throw new ScriptRuntimeException("userdata '{0}' cannot be written to.", Name);
        }
    }
}
