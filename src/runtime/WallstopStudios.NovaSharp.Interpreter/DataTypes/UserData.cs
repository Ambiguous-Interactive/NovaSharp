namespace WallstopStudios.NovaSharp.Interpreter.DataTypes
{
    using System;
    using System.Diagnostics.CodeAnalysis;
    using System.Runtime.CompilerServices;
    using global::NovaSharp;
    using DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.Interop;

    /// <summary>
    /// Class exposing C# objects as Lua userdata.
    /// </summary>
    internal class UserData : RefIdObject, IScriptPrivateResource
    {
        private int _stableHashCode;
        private bool _stableHashCodeInitialized;
        private Script _ownerScript;
        private LuaValue _userValue;

        private UserData()
        {
            // This type can only be instantiated using one of the Create methods
        }

        /// <summary>
        /// Gets or sets the "uservalue". See debug.getuservalue and debug.setuservalue.
        /// http://www.lua.org/manual/5.2/manual.html#pdf-debug.setuservalue
        /// </summary>
        public LuaValue UserValue
        {
            get { return _userValue; }
            set
            {
                Script valueOwner = value.GetOwnerScript();
                if (_ownerScript == null && valueOwner != null)
                {
                    _ownerScript = valueOwner;
                }

                this.CheckScriptOwnership(value);
                _userValue = value;
            }
        }

        /// <summary>
        /// Gets the script owning this userdata, or <c>null</c> when it is intentionally shared.
        /// </summary>
        public Script OwnerScript => _ownerScript;

        /// <summary>
        /// Gets the object associated to this userdata (null for static members)
        /// </summary>
        [SuppressMessage(
            "Naming",
            "CA1720:Identifier contains type name",
            Justification = "UserData exposes the underlying CLR object and keeps the historical API surface."
        )]
        public object Object { get; private set; }

        /// <summary>
        /// Gets the type descriptor of this userdata
        /// </summary>
        public IUserDataDescriptor Descriptor { get; private set; }

        /// <summary>
        /// Gets a stable hash code captured on first access.
        /// </summary>
        internal int StableHashCode
        {
            get
            {
                if (!_stableHashCodeInitialized)
                {
                    _stableHashCode = CalculateStableHashCode(Object, Descriptor);
                    _stableHashCodeInitialized = true;
                }

                return _stableHashCode;
            }
        }

        /// <summary>
        /// Creates a userdata LuaValue from the specified object, using a specific descriptor
        /// </summary>
        /// <param name="o">The object</param>
        /// <param name="descr">The descriptor.</param>
        /// <returns></returns>
        public static LuaValue Create(object o, IUserDataDescriptor descr)
        {
            return LuaValue.NewUserData(CreateCore(null, o, descr));
        }

        /// <summary>
        /// Creates script-owned userdata from the specified object and descriptor.
        /// </summary>
        internal static LuaValue Create(Script script, object o, IUserDataDescriptor descr)
        {
            return LuaValue.NewUserData(CreateCore(script, o, descr));
        }

        /// <summary>
        /// Creates a static userdata LuaValue from the specified IUserDataDescriptor
        /// </summary>
        /// <param name="descr">The IUserDataDescriptor</param>
        /// <returns></returns>
        public static LuaValue? CreateStatic(IUserDataDescriptor descr)
        {
            return TryCreateStatic(descr, out LuaValue value) ? value : (LuaValue?)null;
        }

        /// <summary>
        /// Attempts to create a static userdata value from the specified descriptor.
        /// </summary>
        /// <param name="descr">The userdata descriptor.</param>
        /// <param name="value">The static userdata value when the descriptor is available.</param>
        /// <returns><see langword="true"/> when the descriptor is available.</returns>
        public static bool TryCreateStatic(IUserDataDescriptor descr, out LuaValue value)
        {
            if (descr == null)
            {
                value = LuaValue.Nil;
                return false;
            }

            value = LuaValue.NewUserData(CreateCore(null, null, descr));
            return true;
        }

        private static UserData CreateCore(
            Script ownerScript,
            object obj,
            IUserDataDescriptor descriptor
        )
        {
            return new UserData()
            {
                _ownerScript = ownerScript,
                Descriptor = descriptor,
                Object = obj,
            };
        }

        private static int CalculateStableHashCode(object obj, IUserDataDescriptor descriptor)
        {
            DeterministicHashBuilder hash = default;
            if (descriptor != null)
            {
                hash.AddInt(RuntimeHelpers.GetHashCode(descriptor));
            }

            if (obj != null)
            {
                hash.AddInt(
                    descriptor is ILuaObjectTypeDescriptor
                        ? RuntimeHelpers.GetHashCode(obj)
                        : obj.GetHashCode()
                );
            }

            return hash.ToHashCode();
        }
    }
}
