namespace NovaSharp
{
    using System;
    using System.IO;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;

    /// <summary>
    /// Compiled Lua chunk wrapper.
    /// </summary>
    public sealed class LuaChunk
    {
        private readonly Script _script;
        private readonly CompiledScript _compiled;

        internal LuaChunk(Script script, CompiledScript compiled)
        {
            _script = script ?? throw new ArgumentNullException(nameof(script));
            _compiled = compiled;
        }

        /// <summary>
        /// Serializes this compiled chunk in the versioned NovaSharp precompiled chunk format.
        /// </summary>
        /// <param name="destination">Destination stream; it is not closed by this call.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="destination"/> is null.</exception>
        /// <exception cref="ArgumentException">Thrown when <paramref name="destination"/> is not writable.</exception>
        public void Dump(Stream destination)
        {
            _script.ThrowIfDisposed();
            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            if (!destination.CanWrite)
            {
                throw new ArgumentException("Stream is not writable.", nameof(destination));
            }

            try
            {
                _script.Dump(_compiled.Function, destination);
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Executes the chunk with no arguments.
        /// </summary>
        public LuaValue Run()
        {
            _script.ThrowIfDisposed();
            try
            {
                return LuaValue.WrapResult(_script, _compiled.Execute());
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Executes the chunk with one argument.
        /// </summary>
        public LuaValue Run(LuaValue arg0)
        {
            _script.ThrowIfDisposed();
            try
            {
                return LuaValue.WrapResult(
                    _script,
                    _compiled.ExecuteValues(arg0.ToDynValue(_script))
                );
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Executes the chunk with two arguments.
        /// </summary>
        public LuaValue Run(LuaValue arg0, LuaValue arg1)
        {
            _script.ThrowIfDisposed();
            try
            {
                return LuaValue.WrapResult(
                    _script,
                    _compiled.ExecuteValues(arg0.ToDynValue(_script), arg1.ToDynValue(_script))
                );
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Executes the chunk with three arguments.
        /// </summary>
        public LuaValue Run(LuaValue arg0, LuaValue arg1, LuaValue arg2)
        {
            _script.ThrowIfDisposed();
            try
            {
                return LuaValue.WrapResult(
                    _script,
                    _compiled.ExecuteValues(
                        arg0.ToDynValue(_script),
                        arg1.ToDynValue(_script),
                        arg2.ToDynValue(_script)
                    )
                );
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }

        /// <summary>
        /// Executes the chunk with caller-owned contiguous arguments.
        /// </summary>
        public LuaValue Run(ReadOnlySpan<LuaValue> args)
        {
            _script.ThrowIfDisposed();
            try
            {
                if (args.Length == 0)
                {
                    return LuaValue.WrapResult(_script, _compiled.Execute());
                }

                for (int i = 0; i < args.Length; i++)
                {
                    args[i].ToDynValue(_script);
                }

                return LuaValue.WrapResult(_script, _compiled.Execute(args));
            }
            catch (InterpreterException exception)
            {
                throw LuaException.Wrap(exception, _script);
            }
        }
    }
}
