namespace WallstopStudios.NovaSharp.Interpreter.Interop.StandardDescriptors.MemberDescriptors
{
    using System;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Interop.BasicDescriptors;
    using WallstopStudios.NovaSharp.Interpreter.Interop.Converters;

    /// <summary>
    /// Member descriptor for indexer of array types
    /// </summary>
    internal class ArrayMemberDescriptor : ObjectCallbackMemberDescriptor
    {
        private readonly bool _isSetter;

        /// <summary>
        /// Initializes a new instance of the <see cref="ArrayMemberDescriptor"/> class.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <param name="isSetter">if set to <c>true</c> is a setter indexer.</param>
        /// <param name="indexerParams">The indexer parameters.</param>
        public ArrayMemberDescriptor(
            string name,
            bool isSetter,
            ParameterDescriptor[] indexerParams
        )
            : base(
                name,
                isSetter
                    ? static (obj, ctx, args) => ArrayIndexerSet(obj, ctx, args)
                    : (Func<object, ScriptExecutionContext, CallbackArguments, object>)
                        ArrayIndexerGet,
                indexerParams
            )
        {
            _isSetter = isSetter;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="ArrayMemberDescriptor"/> class.
        /// </summary>
        /// <param name="name">The name.</param>
        /// <param name="isSetter">if set to <c>true</c> [is setter].</param>
        public ArrayMemberDescriptor(string name, bool isSetter)
            : base(
                name,
                isSetter
                    ? static (obj, ctx, args) => ArrayIndexerSet(obj, ctx, args)
                    : (Func<object, ScriptExecutionContext, CallbackArguments, object>)
                        ArrayIndexerGet
            )
        {
            _isSetter = isSetter;
        }

        /// <inheritdoc />
        public override LuaValue Execute(
            Script script,
            object obj,
            ScriptExecutionContext context,
            CallbackArguments args
        )
        {
            if (obj == null)
            {
                throw new ArgumentNullException(nameof(obj));
            }

            if (args == null)
            {
                throw new ArgumentNullException(nameof(args));
            }

            // Returning LuaValue through ObjectCallbackMemberDescriptor's object callback boxes the
            // readonly value. Setter results are already LuaValue.Void, so keep that hot path typed.
            return _isSetter
                ? ArrayIndexerSet(obj, context, args)
                : base.Execute(script, obj, context, args);
        }

        private static int[] BuildArrayIndices(CallbackArguments args, int count)
        {
            int[] indices = new int[count];

            for (int i = 0; i < count; i++)
            {
                indices[i] = args.AsInt(i, "userdata_array_indexer");
            }

            return indices;
        }

        private static LuaValue ArrayIndexerSet(
            object arrayObj,
            ScriptExecutionContext ctx,
            CallbackArguments args
        )
        {
            Array array = (Array)arrayObj;
            int indexCount = args.Count - 1;

            switch (indexCount)
            {
                case 1 when array.Rank == 1:
                {
                    int index0 = args.AsInt(0, "userdata_array_indexer");
                    LuaValue value = args[^1];
                    object objValue = ConvertArrayValue(array, value);
                    array.SetValue(objValue, index0);
                    break;
                }
                case 2 when array.Rank == 2:
                {
                    int index0 = args.AsInt(0, "userdata_array_indexer");
                    int index1 = args.AsInt(1, "userdata_array_indexer");
                    LuaValue value = args[^1];
                    object objValue = ConvertArrayValue(array, value);
                    array.SetValue(objValue, index0, index1);
                    break;
                }
                case 3 when array.Rank == 3:
                {
                    int index0 = args.AsInt(0, "userdata_array_indexer");
                    int index1 = args.AsInt(1, "userdata_array_indexer");
                    int index2 = args.AsInt(2, "userdata_array_indexer");
                    LuaValue value = args[^1];
                    object objValue = ConvertArrayValue(array, value);
                    array.SetValue(objValue, index0, index1, index2);
                    break;
                }
                default:
                {
                    int[] indices = BuildArrayIndices(args, indexCount);
                    LuaValue value = args[^1];
                    object objValue = ConvertArrayValue(array, value);
                    array.SetValue(objValue, indices);
                    break;
                }
            }

            return LuaValue.Void;
        }

        private static object ConvertArrayValue(Array array, LuaValue value)
        {
            Type elemType = array.GetType().GetElementType();

            return ScriptToClrConversions.DynValueToObjectOfType(value, elemType, null, false);
        }

        private static object ArrayIndexerGet(
            object arrayObj,
            ScriptExecutionContext ctx,
            CallbackArguments args
        )
        {
            Array array = (Array)arrayObj;

            switch (args.Count)
            {
                case 1 when array.Rank == 1:
                {
                    int index0 = args.AsInt(0, "userdata_array_indexer");
                    return array.GetValue(index0);
                }
                case 2 when array.Rank == 2:
                {
                    int index0 = args.AsInt(0, "userdata_array_indexer");
                    int index1 = args.AsInt(1, "userdata_array_indexer");
                    return array.GetValue(index0, index1);
                }
                case 3 when array.Rank == 3:
                {
                    int index0 = args.AsInt(0, "userdata_array_indexer");
                    int index1 = args.AsInt(1, "userdata_array_indexer");
                    int index2 = args.AsInt(2, "userdata_array_indexer");
                    return array.GetValue(index0, index1, index2);
                }
                default:
                    int[] indices = BuildArrayIndices(args, args.Count);
                    return array.GetValue(indices);
            }
        }
    }
}
