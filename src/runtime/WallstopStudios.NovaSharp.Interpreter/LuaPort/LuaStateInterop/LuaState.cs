// Disable warnings about XML documentation
namespace WallstopStudios.NovaSharp.Interpreter.LuaPort.LuaStateInterop
{
#pragma warning disable IDE1006 // Mirrors upstream Lua C API naming (snake_case preserved intentionally).

    using System;
    using System.Collections.Generic;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Execution;

    /// <summary>
    /// The emulated C stack a ported library function (<c>string.format</c>, <c>find</c>,
    /// <c>match</c>, <c>gmatch</c>, <c>gsub</c>) runs against for one call.
    /// </summary>
    internal class LuaState
    {
        /// <summary>
        /// Largest stack capacity a returned state keeps for reuse, so one call with many
        /// values does not pin a large buffer for the rest of the thread's life.
        /// </summary>
        private const int MaxRetainedStackCapacity = 64;

        /// <summary>
        /// One reusable state per thread. A nested call (a <c>__tostring</c> or <c>gsub</c>
        /// callback that calls another string function) finds the slot empty and allocates.
        /// </summary>
        [ThreadStatic]
        private static LuaState CachedState;

        private readonly List<LuaValue> _stack = new(16);

        public ScriptExecutionContext ExecutionContext { get; private set; }
        public string FunctionName { get; private set; }

        private LuaState() { }

        internal LuaState(
            ScriptExecutionContext executionContext,
            CallbackArguments args,
            string functionName
        )
        {
            ExecutionContext = executionContext;

            for (int i = 0; i < args.Count; i++)
            {
                _stack.Add(args[i]);
            }

            FunctionName = functionName;
        }

        /// <summary>
        /// Gets a state holding <paramref name="args"/> for one call; pass it to
        /// <see cref="Return"/> once the call's results have been read.
        /// </summary>
        internal static LuaState Rent(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args,
            string functionName
        )
        {
            LuaState state = CachedState;
            if (state == null)
            {
                state = new LuaState();
            }
            else
            {
                CachedState = null;
            }

            state.ExecutionContext = executionContext;
            state.FunctionName = functionName;
            for (int i = 0; i < args.Count; i++)
            {
                state._stack.Add(args[i]);
            }

            return state;
        }

        /// <summary>
        /// Clears a rented state and keeps it for the thread's next call.
        /// </summary>
        internal static void Return(LuaState state)
        {
            state._stack.Clear();
            state.ExecutionContext = default;
            state.FunctionName = null;
            if (state._stack.Capacity <= MaxRetainedStackCapacity)
            {
                CachedState = state;
            }
        }

        public LuaValue Top(int pos = 0)
        {
            return _stack[_stack.Count - 1 - pos];
        }

        public LuaValue At(int pos)
        {
            if (pos < 0)
            {
                pos = _stack.Count + pos + 1;
            }

            if (pos > _stack.Count)
            {
                return LuaValue.Void;
            }

            return _stack[pos - 1];
        }

        public int Count
        {
            get { return _stack.Count; }
        }

        public void Push(LuaValue v)
        {
            _stack.Add(v);
        }

        public LuaValue Pop()
        {
            LuaValue v = Top();
            _stack.RemoveAt(_stack.Count - 1);
            return v;
        }

        public LuaValue[] GetTopArray(int num)
        {
            LuaValue[] rets = new LuaValue[num];

            for (int i = 0; i < num; i++)
            {
                rets[num - i - 1] = Top(i);
            }

            return rets;
        }

        public LuaValue GetReturnValue(int retvals)
        {
            if (retvals == 0)
            {
                return LuaValue.Nil;
            }
            else if (retvals == 1)
            {
                return Top();
            }
            else
            {
                LuaValue[] rets = GetTopArray(retvals);
                return LuaValue.NewTupleNested(rets);
            }
        }

        public void Discard(int nargs)
        {
            for (int i = 0; i < nargs; i++)
            {
                _stack.RemoveAt(_stack.Count - 1);
            }
        }
    }
}
