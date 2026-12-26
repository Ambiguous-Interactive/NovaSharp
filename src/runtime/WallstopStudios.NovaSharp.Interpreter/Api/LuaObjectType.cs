namespace NovaSharp
{
    using System;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Interop;

    /// <summary>
    /// The Lua type of a bound CLR type: the members Lua reads, writes, and calls on its values,
    /// and the metamethods Lua's operators reach.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The <c>[LuaObject]</c> source generator emits one sealed subclass per bound type and
    /// creates one instance of it; the members are meant for that generated code. <see
    /// cref="CreateValue"/> binds an instance as Lua userdata whose methods and metamethods every
    /// value of the type shares, created once per engine, as a C library shares one metatable per
    /// type, so a bound value costs one userdata.
    /// </para>
    /// <para>
    /// Methods take the bound value as argument 1, so <c>obj:m(x)</c> and <c>obj.m(obj, x)</c>
    /// are the same call, and <c>a.m(b, x)</c> runs <c>m</c> on <c>b</c>. Value types are bound
    /// as a boxed copy that the value's members read.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The bound CLR type.</typeparam>
    public abstract class LuaObjectType<T> : ILuaObjectTypeDescriptor
    {
        private static readonly bool IsValueType = typeof(T).IsValueType;

        private readonly int _typeIndex = LuaEngine.NextObjectTypeIndex();
        private readonly string _name;

        /// <summary>
        /// Initializes the type with the name Lua's error messages use for its values.
        /// </summary>
        /// <param name="name">The Lua name, such as <c>player</c>.</param>
        protected LuaObjectType(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                throw new ArgumentException("A Lua object type needs a name.", nameof(name));
            }

            _name = name;
        }

        /// <summary>
        /// Gets the name Lua's error messages use for values of this type.
        /// </summary>
        public string Name
        {
            get { return _name; }
        }

        /// <summary>
        /// Creates the Lua value that exposes <paramref name="instance"/> on
        /// <paramref name="engine"/>.
        /// </summary>
        /// <remarks>
        /// Values that expose the same reference-type instance are equal in Lua and index the
        /// same table entry. A value type is copied, so each call creates a distinct value.
        /// </remarks>
        /// <param name="engine">The engine that owns the value.</param>
        /// <param name="instance">The instance to expose.</param>
        /// <returns>A userdata value owned by <paramref name="engine"/>.</returns>
        public LuaValue CreateValue(LuaEngine engine, T instance)
        {
            if (engine == null)
            {
                throw new ArgumentNullException(nameof(engine));
            }

            if (instance == null)
            {
                throw new ArgumentNullException(nameof(instance));
            }

            object storage = IsValueType ? new ValueBox(instance) : instance;
            return engine.CreateUserData(storage, this);
        }

        /// <summary>
        /// Gets the engine's function value for a method or metamethod, creating it on first use;
        /// serve it from <see cref="TryGetMember"/> or <see cref="TryGetMetamethod"/>.
        /// </summary>
        /// <param name="context">The engine that reads the member.</param>
        /// <param name="id">The identifier <see cref="Invoke"/> receives for this member.</param>
        /// <param name="name">The member's Lua name.</param>
        /// <returns>
        /// A function value owned by the engine, the same for every value of the type.
        /// </returns>
        protected LuaValue GetMethod(LuaContext context, int id, string name)
        {
            LuaEngine engine = context.Engine;
            if (engine.TryGetObjectTypeMethod(_typeIndex, id, out LuaValue method))
            {
                return method;
            }

            return CreateMethod(engine, id, name);
        }

        // Kept apart from GetMethod: the lambda's captured id would otherwise allocate its closure
        // on every lookup, not only on the first.
        private LuaValue CreateMethod(LuaEngine engine, int id, string name)
        {
            if (id < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(id));
            }

            if (name == null)
            {
                throw new ArgumentNullException(nameof(name));
            }

            LuaValue method = engine.CreateObjectTypeMethod(
                (in ScriptExecutionContext executionContext, in CallbackArgumentsView args) =>
                    InvokeShared(in executionContext, id, args),
                string.Concat(_name, ".", name)
            );
            engine.AddObjectTypeMethod(_typeIndex, id, method);
            return method;
        }

        /// <summary>
        /// Reads the member <paramref name="name"/> of a bound value: a property or field value,
        /// a method from <see cref="GetMethod"/>, or a table from <see cref="GetTable"/>.
        /// </summary>
        /// <param name="context">The engine that reads the member.</param>
        /// <param name="self">The bound value's storage; pass it to <see cref="GetInstance"/>.</param>
        /// <param name="name">The member's Lua name.</param>
        /// <param name="value">The member's value.</param>
        /// <returns><c>false</c> when the type has no such member; Lua then reads nil.</returns>
        protected abstract bool TryGetMember(
            LuaContext context,
            object self,
            string name,
            out LuaValue value
        );

        /// <summary>
        /// Writes the member <paramref name="name"/> of a bound value.
        /// </summary>
        /// <param name="context">The engine that writes the member.</param>
        /// <param name="self">
        /// The bound value's storage; pass it to <see cref="GetInstance"/>, or to
        /// <see cref="GetInstanceReference"/> for a value type.
        /// </param>
        /// <param name="name">The member's Lua name.</param>
        /// <param name="value">The value Lua assigns.</param>
        /// <returns><c>false</c> when the type has no such member.</returns>
        protected abstract bool TrySetMember(
            LuaContext context,
            object self,
            string name,
            LuaValue value
        );

        /// <summary>
        /// Gets the metamethod Lua uses for the event <paramref name="name"/>, such as
        /// <c>__tostring</c> or <c>__add</c>.
        /// </summary>
        /// <param name="context">The engine that looks up the metamethod.</param>
        /// <param name="name">The event's metatable key.</param>
        /// <param name="value">A function from <see cref="GetMethod"/>.</param>
        /// <returns><c>false</c> when the type does not handle the event.</returns>
        protected virtual bool TryGetMetamethod(LuaContext context, string name, out LuaValue value)
        {
            value = LuaValue.Nil;
            return false;
        }

        /// <summary>
        /// Runs the method or metamethod that <see cref="GetMethod"/> created with
        /// <paramref name="id"/>.
        /// </summary>
        /// <param name="context">The calling engine.</param>
        /// <param name="id">The member identifier.</param>
        /// <param name="args">
        /// Every Lua argument. A method's receiver is argument 1; recover it with
        /// <see cref="GetSelf"/>.
        /// </param>
        /// <returns>The call's single result.</returns>
        protected abstract LuaValue Invoke(LuaContext context, int id, ReadOnlySpan<LuaValue> args);

        /// <summary>
        /// Creates the table that <see cref="GetTable"/> serves for <paramref name="id"/>.
        /// </summary>
        /// <param name="engine">The engine that owns the table.</param>
        /// <param name="id">The table identifier.</param>
        /// <returns>A table owned by <paramref name="engine"/>.</returns>
        protected virtual LuaTable CreateTable(LuaEngine engine, int id)
        {
            throw new ArgumentOutOfRangeException(nameof(id));
        }

        /// <summary>
        /// Gets the table this type serves as member data, such as an enum's constants. Each engine
        /// creates it once, through <see cref="CreateTable"/>.
        /// </summary>
        /// <param name="context">The engine that owns the table.</param>
        /// <param name="id">The table identifier.</param>
        /// <returns>The engine's table.</returns>
        protected LuaValue GetTable(LuaContext context, int id)
        {
            LuaEngine engine = context.Engine;
            if (!engine.TryGetObjectTypeTable(this, id, out LuaValue table))
            {
                table = CreateTable(engine, id).ToValue();
                engine.AddObjectTypeTable(this, id, table);
            }

            return table;
        }

        /// <summary>
        /// Gets the receiver of a method call from argument 1.
        /// </summary>
        /// <param name="args">The call's arguments.</param>
        /// <param name="name">The method's Lua name, for the error message.</param>
        /// <returns>The receiver's storage.</returns>
        /// <exception cref="LuaRuntimeException">
        /// Argument 1 is not a value of this type: <c>bad argument #1 to 'name' (type expected, got
        /// number)</c>.
        /// </exception>
        protected object GetSelf(ReadOnlySpan<LuaValue> args, string name)
        {
            if (args.Length > 0 && TryGetStorage(args[0], out object storage))
            {
                return storage;
            }

            throw BadArgument(
                args.Length > 0 ? args[0].Type.ToLuaTypeString() : "no value",
                1,
                name,
                _name
            );
        }

        /// <summary>
        /// Gets the instance that a bound value's storage holds.
        /// </summary>
        /// <param name="self">Storage from <see cref="GetSelf"/> or a member accessor.</param>
        /// <returns>The instance; a copy for a value type.</returns>
        protected static T GetInstance(object self)
        {
            return self is ValueBox box ? box._value : (T)self;
        }

        /// <summary>
        /// Gets a reference to the value-type instance that a bound value's storage holds, so
        /// members read the bound copy in place.
        /// </summary>
        /// <param name="self">Storage from <see cref="GetSelf"/> or a member accessor.</param>
        /// <returns>A reference to the bound copy.</returns>
        protected static ref T GetInstanceReference(object self)
        {
            if (self == null)
            {
                throw new ArgumentNullException(nameof(self));
            }

            return ref ((ValueBox)self)._value;
        }

        /// <summary>
        /// Reads a Lua argument as a value of the bound type <typeparamref name="TObject"/>.
        /// </summary>
        /// <typeparam name="TObject">The bound type the parameter accepts.</typeparam>
        /// <param name="value">The argument.</param>
        /// <param name="position">The argument's 1-based Lua position, for the error message.</param>
        /// <param name="name">The member's Lua name, for the error message.</param>
        /// <param name="typeName">The parameter type's Lua name, for the error message.</param>
        /// <returns>The instance; a copy for a value type.</returns>
        /// <exception cref="LuaRuntimeException">
        /// The argument is not a value of <typeparamref name="TObject"/>: <c>bad argument #2 to
        /// 'name' (type expected, got number)</c>.
        /// </exception>
        protected static TObject GetObjectArgument<TObject>(
            LuaValue value,
            int position,
            string name,
            string typeName
        )
        {
            if (LuaObjectType<TObject>.TryGetStorage(value, out object storage))
            {
                return LuaObjectType<TObject>.GetInstance(storage);
            }

            throw BadArgument(value.Type.ToLuaTypeString(), position, name, typeName);
        }

        /// <summary>
        /// Creates the Lua value for a bound object a member returns, or nil for <c>null</c>.
        /// </summary>
        /// <typeparam name="TObject">The returned bound type.</typeparam>
        /// <param name="context">The engine that receives the value.</param>
        /// <param name="value">The returned object.</param>
        /// <returns>The object's value, or nil.</returns>
        protected static LuaValue CreateObjectValue<TObject>(LuaContext context, TObject value)
            where TObject : ILuaObject
        {
            return value == null ? LuaValue.Nil : context.Engine.CreateObject(value);
        }

        string IUserDataDescriptor.Name
        {
            get { return _name; }
        }

        Type IUserDataDescriptor.Type
        {
            get { return typeof(T); }
        }

        bool IUserDataDescriptor.TryIndex(
            Script script,
            object obj,
            LuaValue index,
            bool isDirectIndexing,
            out LuaValue value
        )
        {
            value = LuaValue.Nil;
            if (index.Type != DataType.String)
            {
                return true;
            }

            LuaEngine engine = GetEngine(script);
            try
            {
                if (TryGetMember(new LuaContext(engine), obj, index.String, out LuaValue member))
                {
                    value = member.ToDynValue(script);
                }

                return true;
            }
            catch (Exception exception) when (LuaEngine.IsTranslatedCallbackException(exception))
            {
                throw engine.TranslateCallbackException(exception);
            }
        }

        bool IUserDataDescriptor.SetIndex(
            Script script,
            object obj,
            LuaValue index,
            LuaValue value,
            bool isDirectIndexing
        )
        {
            if (index.Type != DataType.String)
            {
                throw new ScriptRuntimeException("Lua member keys must be strings.");
            }

            LuaEngine engine = GetEngine(script);
            string name = index.String;
            bool assigned;
            try
            {
                assigned = TrySetMember(new LuaContext(engine), obj, name, value);
            }
            catch (Exception exception) when (LuaEngine.IsTranslatedCallbackException(exception))
            {
                throw engine.TranslateCallbackException(exception);
            }

            if (!assigned)
            {
                throw new ScriptRuntimeException(
                    string.Concat("Lua member '", name, "' is not writable.")
                );
            }

            return true;
        }

        string IUserDataDescriptor.AsString(object obj)
        {
            return null;
        }

        bool IUserDataDescriptor.TryMetaIndex(
            Script script,
            object obj,
            string metaname,
            out LuaValue value
        )
        {
            value = LuaValue.Nil;
            LuaEngine engine = GetEngine(script);
            try
            {
                if (
                    !TryGetMetamethod(new LuaContext(engine), metaname, out LuaValue metamethod)
                    || metamethod.IsNil
                )
                {
                    return false;
                }

                value = metamethod.ToDynValue(script);
                return true;
            }
            catch (Exception exception) when (LuaEngine.IsTranslatedCallbackException(exception))
            {
                throw engine.TranslateCallbackException(exception);
            }
        }

        object ILuaObjectTypeDescriptor.GetClrObject(object storage)
        {
            return storage is ValueBox box ? box._value : storage;
        }

        bool IUserDataDescriptor.IsTypeCompatible(Type type, object obj)
        {
            return obj is ValueBox ? type.IsAssignableFrom(typeof(T)) : type.IsInstanceOfType(obj);
        }

        /// <summary>
        /// Reads a bound instance of <typeparamref name="T"/> from a generated userdata value.
        /// </summary>
        internal static bool TryGetBoundObject(LuaValue value, out T instance)
        {
            if (TryGetStorage(value, out object storage))
            {
                instance = GetInstance(storage);
                return true;
            }

            instance = default(T);
            return false;
        }

        private static bool TryGetStorage(LuaValue value, out object storage)
        {
            if (value.Type == DataType.UserData)
            {
                UserData userData = value.UserData;
                object obj = userData.Object;
                if (
                    userData.Descriptor is ILuaObjectTypeDescriptor
                    && (IsValueType ? obj is ValueBox : obj is T)
                )
                {
                    storage = obj;
                    return true;
                }
            }

            storage = null;
            return false;
        }

        private static ScriptRuntimeException BadArgument(
            string actual,
            int position,
            string name,
            string typeName
        )
        {
            return new ScriptRuntimeException(
                string.Concat(
                    "bad argument #",
                    position.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    " to '",
                    name,
                    "' (",
                    typeName,
                    " expected, got ",
                    actual,
                    ")"
                )
            );
        }

        private static LuaEngine GetEngine(Script script)
        {
            LuaEngine engine = script?.FacadeEngine;
            if (engine == null)
            {
                throw new InvalidOperationException(
                    "Bound CLR objects need a LuaEngine; create them with LuaEngine.CreateObject."
                );
            }

            return engine;
        }

        private LuaValue InvokeShared(
            in ScriptExecutionContext executionContext,
            int id,
            in CallbackArgumentsView args
        )
        {
            Script script = executionContext.Script;
            LuaEngine engine = GetEngine(script);
            LuaContext context = new LuaContext(engine);
            try
            {
                int count = args.Count;
                if (count == 0)
                {
                    return Invoke(context, id, ReadOnlySpan<LuaValue>.Empty).ToDynValue(script);
                }

                if (args.TryGetSpan(out ReadOnlySpan<LuaValue> span))
                {
                    return Invoke(context, id, span).ToDynValue(script);
                }

                using PooledResource<LuaValue[]> pooled = SystemArrayPool<LuaValue>.Get(
                    count,
                    out LuaValue[] values
                );
                for (int i = 0; i < count; i++)
                {
                    values[i] = args[i];
                }

                return Invoke(context, id, new ReadOnlySpan<LuaValue>(values, 0, count))
                    .ToDynValue(script);
            }
            catch (Exception exception) when (LuaEngine.IsTranslatedCallbackException(exception))
            {
                throw engine.TranslateCallbackException(exception);
            }
        }

        /// <summary>
        /// Holds a bound value-type copy, so members change the copy the Lua value exposes.
        /// </summary>
        private sealed class ValueBox
        {
            internal T _value;

            internal ValueBox(T value)
            {
                _value = value;
            }
        }
    }
}
