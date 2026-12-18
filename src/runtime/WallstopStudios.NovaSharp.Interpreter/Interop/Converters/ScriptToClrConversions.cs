namespace WallstopStudios.NovaSharp.Interpreter.Interop.Converters
{
    using System;
    using System.Globalization;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;

    /// <summary>
    /// Converts NovaSharp values back into CLR types.
    /// </summary>
    internal static class ScriptToClrConversions
    {
        /// <summary>
        /// Converts a LuaValue to a CLR object using its default representation.
        /// </summary>
        /// <param name="value">The Lua value.</param>
        /// <param name="allowThread">
        /// Exposes the coroutine identity for the CLR userdata equality fallback.
        /// </param>
        internal static object DynValueToObject(LuaValue value, bool allowThread = false)
        {
            switch (value.Type)
            {
                case DataType.Void:
                case DataType.Nil:
                    return null;
                case DataType.Boolean:
                    return value.Boolean;
                case DataType.Number:
                    // Preserve integer/float subtype distinction for Lua 5.3+ compliance
                    if (value.IsInteger)
                    {
                        return value.LuaNumber.AsInteger;
                    }
                    return value.Number;
                case DataType.String:
                    return value.String;
                case DataType.Function:
                    return value.Function;
                case DataType.Table:
                    return value.Table;
                case DataType.Tuple:
                    return value.Tuple;
                case DataType.UserData:
                    if (value.UserData.Object != null)
                    {
                        return value.UserData.Descriptor is ILuaObjectTypeDescriptor bound
                            ? bound.GetClrObject(value.UserData.Object)
                            : value.UserData.Object;
                    }
                    else if (value.UserData.Descriptor != null)
                    {
                        return value.UserData.Descriptor.Type;
                    }
                    else
                    {
                        return null;
                    }
                case DataType.ClrFunction:
                    return value.Callback;
                case DataType.Thread when allowThread:
                    return value.Coroutine;
                default:
                    throw ScriptRuntimeException.ConvertObjectFailed(value.Type);
            }
        }

        /// <summary>
        /// Converts a LuaValue to a CLR object of a specific type
        /// </summary>
        internal static object DynValueToObjectOfType(
            LuaValue value,
            Type desiredType,
            object defaultValue,
            bool isOptional
        )
        {
            if (desiredType.IsByRef)
            {
                desiredType = desiredType.GetElementType();
            }

            if (desiredType == typeof(LuaValue))
            {
                return value;
            }

            if (desiredType == typeof(object))
            {
                return DynValueToObject(value);
            }

            StringConversions.StringSubtype stringSubType = StringConversions.GetStringSubtype(
                desiredType
            );
            string str = null;

            Type nt = Nullable.GetUnderlyingType(desiredType);
            Type nullableType = null;

            if (nt != null)
            {
                nullableType = desiredType;
                desiredType = nt;
            }

            switch (value.Type)
            {
                case DataType.Void:
                    if (isOptional)
                    {
                        return defaultValue;
                    }
                    else if ((!Framework.Do.IsValueType(desiredType)) || (nullableType != null))
                    {
                        return null;
                    }

                    break;
                case DataType.Nil:
                    if (Framework.Do.IsValueType(desiredType))
                    {
                        if (nullableType != null)
                        {
                            return null;
                        }

                        if (isOptional)
                        {
                            return defaultValue;
                        }
                    }
                    else
                    {
                        return null;
                    }
                    break;
                case DataType.Boolean:
                    if (desiredType == typeof(bool))
                    {
                        return value.Boolean;
                    }

                    if (stringSubType != default)
                    {
                        str = value.Boolean.ToString();
                    }

                    break;
                case DataType.Number:
                    if (Framework.Do.IsEnum(desiredType))
                    { // number to enum conv
                        Type underType = Enum.GetUnderlyingType(desiredType);
                        // Use integer value for better precision with large enums
                        if (value.IsInteger && NumericConversions.IsIntegerType(underType))
                        {
                            return LuaNumberToIntegerType(underType, value.LuaNumber);
                        }
                        return NumericConversions.DoubleToType(underType, value.Number);
                    }
                    if (NumericConversions.NumericTypes.Contains(desiredType))
                    {
                        // For integer types, preserve precision by using integer value when available
                        if (value.IsInteger && NumericConversions.IsIntegerType(desiredType))
                        {
                            object intResult = LuaNumberToIntegerType(desiredType, value.LuaNumber);
                            if (intResult != null && intResult.GetType() == desiredType)
                            {
                                return intResult;
                            }
                        }

                        object d = NumericConversions.DoubleToType(desiredType, value.Number);
                        if (d.GetType() == desiredType)
                        {
                            return d;
                        }

                        break;
                    }
                    if (stringSubType != default)
                    {
                        str = value.Number.ToString(CultureInfo.InvariantCulture);
                    }

                    break;
                case DataType.String:
                    if (stringSubType != default)
                    {
                        str = value.String;
                    }

                    break;
                case DataType.Function:
                    if (desiredType == typeof(Closure))
                    {
                        return value.Function;
                    }
                    else if (desiredType == typeof(ScriptFunctionCallback))
                    {
                        return value.Function.GetDelegate();
                    }

                    break;
                case DataType.ClrFunction:
                    if (desiredType == typeof(CallbackFunction))
                    {
                        return value.Callback;
                    }
                    else if (
                        desiredType
                        == typeof(Func<ScriptExecutionContext, CallbackArguments, LuaValue>)
                    )
                    {
                        return value.Callback.ClrCallback;
                    }

                    break;
                case DataType.UserData:
                    if (value.UserData.Object != null)
                    {
                        object udObj = value.UserData.Object;
                        IUserDataDescriptor udDesc = value.UserData.Descriptor;

                        if (udDesc.IsTypeCompatible(desiredType, udObj))
                        {
                            return udDesc is ILuaObjectTypeDescriptor bound
                                ? bound.GetClrObject(udObj)
                                : udObj;
                        }

                        if (stringSubType != default)
                        {
                            str = udDesc.AsString(udObj);
                        }
                    }
                    break;
                case DataType.Table:
                    if (
                        desiredType == typeof(Table)
                        || Framework.Do.IsAssignableFrom(desiredType, typeof(Table))
                    )
                    {
                        return value.Table;
                    }
                    else
                    {
                        object o = TableConversions.ConvertTableToType(value.Table, desiredType);
                        if (o != null)
                        {
                            return o;
                        }
                    }
                    break;
                case DataType.Tuple:
                    break;
            }

            if (stringSubType != default && str != null)
            {
                return StringConversions.ConvertString(stringSubType, str, desiredType, value.Type);
            }

            throw ScriptRuntimeException.ConvertObjectFailed(value.Type, desiredType);
        }

        internal static T DynValueToObjectOfType<T>(LuaValue value, T defaultValue, bool isOptional)
        {
            object result = DynValueToObjectOfType(value, typeof(T), defaultValue, isOptional);

            if (result == null)
            {
                return defaultValue;
            }

            return (T)result;
        }

        internal static T DynValueToObjectOfType<T>(LuaValue value, bool isOptional)
        {
            return DynValueToObjectOfType(value, default(T), isOptional);
        }

        internal static T DynValueToObjectOfType<T>(LuaValue value)
        {
            return DynValueToObjectOfType(value, default(T), false);
        }

        /// <summary>
        /// Converts a LuaNumber (that is known to be an integer subtype) to a CLR integer type.
        /// This preserves full 64-bit integer precision that would be lost via double conversion.
        /// </summary>
        /// <param name="type">The target CLR integer type.</param>
        /// <param name="number">The LuaNumber value.</param>
        /// <returns>The converted value, or null if conversion fails.</returns>
        [System.Diagnostics.CodeAnalysis.SuppressMessage(
            "Performance",
            "CA1859:Use concrete types when possible for improved performance",
            Justification = "Method must return different numeric types (long, int, short, etc.) based on runtime type parameter; boxing is unavoidable."
        )]
        private static object LuaNumberToIntegerType(Type type, LuaNumber number)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            long value = number.AsInteger;

            try
            {
                if (type == typeof(long))
                {
                    return value;
                }

                if (type == typeof(int))
                {
                    return checked((int)value);
                }

                if (type == typeof(short))
                {
                    return checked((short)value);
                }

                if (type == typeof(sbyte))
                {
                    return checked((sbyte)value);
                }

                if (type == typeof(ulong))
                {
                    return checked((ulong)value);
                }

                if (type == typeof(uint))
                {
                    return checked((uint)value);
                }

                if (type == typeof(ushort))
                {
                    return checked((ushort)value);
                }

                if (type == typeof(byte))
                {
                    return checked((byte)value);
                }
            }
            catch (OverflowException)
            {
                // Value doesn't fit in the target type; fall back to double conversion.
            }

            return null;
        }
    }
}
