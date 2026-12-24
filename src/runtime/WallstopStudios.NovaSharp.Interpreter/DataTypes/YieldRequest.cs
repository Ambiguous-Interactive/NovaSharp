namespace WallstopStudios.NovaSharp.Interpreter.DataTypes
{
    using System;
    using System.Runtime.CompilerServices;
    using System.Runtime.InteropServices;
    using global::NovaSharp;

    /// <summary>
    /// Class wrapping a request to yield a coroutine
    /// </summary>
    internal class YieldRequest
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
        internal LuaValue Load(in CallbackArgumentsView args)
        {
            int count = args.Count;
            if (_count == 0 && count <= 4 && args.TryGetSpan(out ReadOnlySpan<LuaValue> span))
            {
                _returnValues = null;
                Forced = false;
                _count = count;

                switch (count)
                {
                    case 0:
                        break;
                    case 1:
                        _arg0 = span[0];
                        break;
                    case 2:
                        _arg0 = span[0];
                        _arg1 = span[1];
                        break;
                    case 3:
                        _arg0 = span[0];
                        _arg1 = span[1];
                        _arg2 = span[2];
                        break;
                    default:
                        _arg0 = span[0];
                        _arg1 = span[1];
                        _arg2 = span[2];
                        _arg3 = span[3];
                        break;
                }

                return LuaValue.NewYieldRequest(this);
            }

            return LoadSlow(in args, count);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue LoadSlow(in CallbackArgumentsView args, int count)
        {
            int previousCount = _count;
            _returnValues = null;
            Forced = false;
            _count = count;

            if (!args.TryGetSpan(out ReadOnlySpan<LuaValue> span))
            {
                return LoadFromIndexedArguments(in args, count, previousCount);
            }

            if (previousCount == 0)
            {
                switch (count)
                {
                    case 0:
                        break;
                    case 1:
                        _arg0 = span[0];
                        break;
                    case 2:
                        _arg0 = span[0];
                        _arg1 = span[1];
                        break;
                    case 3:
                        _arg0 = span[0];
                        _arg1 = span[1];
                        _arg2 = span[2];
                        break;
                    case 4:
                        _arg0 = span[0];
                        _arg1 = span[1];
                        _arg2 = span[2];
                        _arg3 = span[3];
                        break;
                    default:
                        LuaValue[] initialValues = new LuaValue[count];
                        span.CopyTo(initialValues);
                        _returnValues = initialValues;
                        break;
                }

                return LuaValue.NewYieldRequest(this);
            }

            if (count > 0)
            {
                _arg0 = span[0];
            }
            else if (previousCount > 0)
            {
                _arg0 = default;
            }

            if (count > 1)
            {
                _arg1 = span[1];
            }
            else if (previousCount > 1)
            {
                _arg1 = default;
            }

            if (count > 2)
            {
                _arg2 = span[2];
            }
            else if (previousCount > 2)
            {
                _arg2 = default;
            }

            if (count > 3)
            {
                _arg3 = span[3];
            }
            else if (previousCount > 3)
            {
                _arg3 = default;
            }

            if (count > 4)
            {
                LuaValue[] returnValues = new LuaValue[count];
                span.CopyTo(returnValues);
                _returnValues = returnValues;
            }

            return LuaValue.NewYieldRequest(this);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue LoadFromIndexedArguments(
            in CallbackArgumentsView args,
            int count,
            int previousCount
        )
        {
            if (count > 0)
            {
                _arg0 = args[0];
            }
            else if (previousCount > 0)
            {
                _arg0 = default;
            }

            if (count > 1)
            {
                _arg1 = args[1];
            }
            else if (previousCount > 1)
            {
                _arg1 = default;
            }

            if (count > 2)
            {
                _arg2 = args[2];
            }
            else if (previousCount > 2)
            {
                _arg2 = default;
            }

            if (count > 3)
            {
                _arg3 = args[3];
            }
            else if (previousCount > 3)
            {
                _arg3 = default;
            }

            if (count > 4)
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
