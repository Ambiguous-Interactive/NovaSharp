namespace WallstopStudios.NovaSharp.Interpreter.DataTypes
{
    using System;
    using System.Runtime.InteropServices;
    using global::NovaSharp;

    /// <summary>
    /// Class wrapping a request to yield a coroutine
    /// </summary>
    public class YieldRequest
    {
        /// <summary>
        /// The return values of the coroutine
        /// </summary>
        private LuaValue[] _returnValues;
        private LuaValue _arg0;
        private LuaValue _arg1;
        private LuaValue _arg2;
        private LuaValue _arg3;
        private int _count;

        /// <summary>
        /// Gets the returned values as a read-only memory block.
        /// </summary>
        public ReadOnlyMemory<LuaValue> ReturnValues
        {
            get { return GetReturnValuesBuffer(); }
            internal set
            {
                _returnValues = ExtractBackingArray(value);
                _count = _returnValues.Length;
                _arg0 = default;
                _arg1 = default;
                _arg2 = default;
                _arg3 = default;
            }
        }

        /// <summary>
        /// Gets a span view over the return values for low-level consumers.
        /// </summary>
        internal ReadOnlySpan<LuaValue> ReturnValuesSpan => GetReturnValuesBuffer();

        /// <summary>
        /// Repopulates this request from a running coroutine's callback arguments so a processor
        /// can reuse one instance across yields.
        /// </summary>
        /// <param name="args">Arguments passed to <c>coroutine.yield</c>.</param>
        /// <returns>The request wrapped as a Lua value.</returns>
        internal LuaValue Load(CallbackArgumentsView args)
        {
            _returnValues = null;
            Forced = false;
            _count = args.Count;
            _arg0 = args.Count > 0 ? args[0] : default;
            _arg1 = args.Count > 1 ? args[1] : default;
            _arg2 = args.Count > 2 ? args[2] : default;
            _arg3 = args.Count > 3 ? args[3] : default;

            if (args.Count > 4)
            {
                _returnValues = args.GetArray();
                _count = _returnValues.Length;
            }

            return LuaValue.NewYieldRequest(this);
        }

        /// <summary>
        /// Clears the values retained by a processor-owned request after its result was converted.
        /// </summary>
        /// <remarks>
        /// The returned tuple owns any materialized array; only this request's references are
        /// cleared. Host-created requests are never released here.
        /// </remarks>
        internal void ReleaseConsumedValues()
        {
            _returnValues = null;
            _arg0 = default;
            _arg1 = default;
            _arg2 = default;
            _arg3 = default;
            _count = 0;
            Forced = false;
        }

        /// <summary>
        /// Creates a yield request storing one return value without allocating a return array.
        /// </summary>
        /// <param name="arg">The yielded return value.</param>
        /// <returns>A new <see cref="YieldRequest"/>.</returns>
        internal static YieldRequest New(LuaValue arg)
        {
            return new YieldRequest { _count = 1, _arg0 = arg };
        }

        /// <summary>
        /// Creates a yield request storing two return values without allocating a return array.
        /// </summary>
        /// <param name="arg0">The first yielded return value.</param>
        /// <param name="arg1">The second yielded return value.</param>
        /// <returns>A new <see cref="YieldRequest"/>.</returns>
        internal static YieldRequest New(LuaValue arg0, LuaValue arg1)
        {
            return new YieldRequest
            {
                _count = 2,
                _arg0 = arg0,
                _arg1 = arg1,
            };
        }

        /// <summary>
        /// Creates a yield request storing three return values without allocating a return array.
        /// </summary>
        /// <param name="arg0">The first yielded return value.</param>
        /// <param name="arg1">The second yielded return value.</param>
        /// <param name="arg2">The third yielded return value.</param>
        /// <returns>A new <see cref="YieldRequest"/>.</returns>
        internal static YieldRequest New(LuaValue arg0, LuaValue arg1, LuaValue arg2)
        {
            return new YieldRequest
            {
                _count = 3,
                _arg0 = arg0,
                _arg1 = arg1,
                _arg2 = arg2,
            };
        }

        /// <summary>
        /// Creates a yield request storing four return values without allocating a return array.
        /// </summary>
        /// <param name="arg0">The first yielded return value.</param>
        /// <param name="arg1">The second yielded return value.</param>
        /// <param name="arg2">The third yielded return value.</param>
        /// <param name="arg3">The fourth yielded return value.</param>
        /// <returns>A new <see cref="YieldRequest"/>.</returns>
        internal static YieldRequest New(LuaValue arg0, LuaValue arg1, LuaValue arg2, LuaValue arg3)
        {
            return new YieldRequest
            {
                _count = 4,
                _arg0 = arg0,
                _arg1 = arg1,
                _arg2 = arg2,
                _arg3 = arg3,
            };
        }

        /// <summary>
        /// Gets the number of values carried by this request.
        /// </summary>
        internal int Count
        {
            get { return _count; }
        }

        /// <summary>
        /// Gets whether any carried value is itself a tuple.
        /// </summary>
        internal bool ContainsTupleValue
        {
            get
            {
                if (_returnValues != null)
                {
                    for (int i = 0; i < _count; i++)
                    {
                        if (_returnValues[i].Type == DataType.Tuple)
                        {
                            return true;
                        }
                    }

                    return false;
                }

                return (_count > 0 && _arg0.Type == DataType.Tuple)
                    || (_count > 1 && _arg1.Type == DataType.Tuple)
                    || (_count > 2 && _arg2.Type == DataType.Tuple)
                    || (_count > 3 && _arg3.Type == DataType.Tuple);
            }
        }

        /// <summary>
        /// Copies the carried values into a destination buffer of at least <see cref="Count"/> slots.
        /// </summary>
        /// <param name="destination">Destination buffer.</param>
        internal void CopyValuesTo(LuaValue[] destination)
        {
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            if (destination.Length < _count)
            {
                throw new ArgumentException(
                    "The destination is smaller than the yield value count.",
                    nameof(destination)
                );
            }

            if (_returnValues != null)
            {
                for (int i = 0; i < _count; i++)
                {
                    destination[i] = _returnValues[i];
                }

                return;
            }

            if (_count > 0)
            {
                destination[0] = _arg0;
            }

            if (_count > 1)
            {
                destination[1] = _arg1;
            }

            if (_count > 2)
            {
                destination[2] = _arg2;
            }

            if (_count > 3)
            {
                destination[3] = _arg3;
            }
        }

        /// <summary>
        /// Exposes the underlying return-value buffer so coroutine machinery can reuse it without copying.
        /// </summary>
        internal LuaValue[] BorrowReturnValuesBuffer()
        {
            return GetReturnValuesBuffer();
        }

        /// <summary>
        /// Converts the yielded values into the tuple shape returned by coroutine resume.
        /// </summary>
        /// <returns>The yielded values as a scalar, tuple, or nil value.</returns>
        internal LuaValue ToTuple()
        {
            if (_returnValues != null)
            {
                if (_returnValues.Length == 0)
                {
                    return LuaValue.EmptyTuple;
                }

                return LuaValue.NewTuple(_returnValues);
            }

            switch (_count)
            {
                case 0:
                    return LuaValue.EmptyTuple;
                case 1:
                    return _arg0;
                case 2:
                case 3:
                case 4:
                    return LuaValue.NewTuple(GetReturnValuesBuffer());
                default:
                    return LuaValue.NewTuple(GetReturnValuesBuffer());
            }
        }

        private LuaValue[] GetReturnValuesBuffer()
        {
            if (_returnValues != null)
            {
                return _returnValues;
            }

            switch (_count)
            {
                case 0:
                    _returnValues = Array.Empty<LuaValue>();
                    break;
                case 1:
                    _returnValues = new[] { _arg0 };
                    break;
                case 2:
                    _returnValues = new[] { _arg0, _arg1 };
                    break;
                case 3:
                    _returnValues = new[] { _arg0, _arg1, _arg2 };
                    break;
                case 4:
                    _returnValues = new[] { _arg0, _arg1, _arg2, _arg3 };
                    break;
                default:
                    throw new InvalidOperationException("Invalid yield return value count.");
            }

            return _returnValues;
        }

        private static LuaValue[] ExtractBackingArray(ReadOnlyMemory<LuaValue> value)
        {
            if (value.IsEmpty)
            {
                return Array.Empty<LuaValue>();
            }

            if (
                MemoryMarshal.TryGetArray(value, out ArraySegment<LuaValue> segment)
                && segment.Array != null
                && segment.Offset == 0
                && segment.Count == segment.Array.Length
            )
            {
                return segment.Array;
            }

            return value.ToArray();
        }

        /// <summary>
        /// Gets or sets a value indicating whether this <see cref="YieldRequest"/> is a forced yield.
        /// </summary>
        public bool Forced { get; internal set; }
    }
}
