namespace WallstopStudios.NovaSharp.Interpreter.CoreLib.IO
{
    using System;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;

    /// <summary>
    /// The iterator function that <c>io.lines</c> and <c>file:lines</c> return, as reference
    /// Lua's <c>io_readline</c>: each call reads the iterator's formats from the file and
    /// returns their values, or no values at the end of the file.
    /// </summary>
    internal sealed class FileLineIterator
    {
        /// <summary>
        /// The name reference Lua 5.2 and later report for the iterator when a generic
        /// <c>for</c> calls it, which is where its format errors surface.
        /// </summary>
        private const string FunctionName = "for iterator";

        private readonly FileUserDataBase _file;
        private readonly LuaValue[] _formats;
        private readonly bool _closeAtEnd;

        private FileLineIterator(FileUserDataBase file, LuaValue[] formats, bool closeAtEnd)
        {
            _file = file;
            _formats = formats;
            _closeAtEnd = closeAtEnd;
        }

        /// <summary>
        /// Creates the iterator function that reads <paramref name="file"/>.
        /// </summary>
        /// <param name="script">The script that owns the function.</param>
        /// <param name="file">The file to read.</param>
        /// <param name="args">The <c>lines</c> call's arguments.</param>
        /// <param name="first">Index of the first format in <paramref name="args"/>.</param>
        /// <param name="closeAtEnd">
        /// Whether the iterator owns the file and closes it at the end of the file, as for
        /// <c>io.lines(filename)</c>. Files the iterator borrows stay open.
        /// </param>
        /// <returns>The iterator function.</returns>
        internal static LuaValue Create(
            Script script,
            FileUserDataBase file,
            in CallbackArgumentsView args,
            int first,
            bool closeAtEnd
        )
        {
            if (!file.IsOpen())
            {
                throw new ScriptRuntimeException("attempt to use a closed file");
            }

            // Lua 5.1 reads lines and ignores the formats.
            LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                script.CompatibilityVersion
            );
            if (version < LuaCompatibilityVersion.Lua52)
            {
                return LuaValue.NewCallbackView(
                    script,
                    new FileLineIterator(file, Array.Empty<LuaValue>(), closeAtEnd).Next,
                    FunctionName
                );
            }

            CheckFormatCount(version, args, first);
            LuaValue[] formats = args.GetArray(first);
            FileLineIterator iterator = new(file, formats, closeAtEnd);
            return LuaValue.NewCallbackView(script, iterator.Next, FunctionName);
        }

        /// <summary>
        /// Rejects more formats than reference Lua's iterator can hold: 17 on Lua 5.2
        /// (<c>LUA_MINSTACK - 3</c>) and 250 from 5.3 (<c>MAXARGLINE</c>). The error names a
        /// fixed argument number, one less when <c>lines</c> was called as a method.
        /// </summary>
        private static void CheckFormatCount(
            LuaCompatibilityVersion version,
            in CallbackArgumentsView args,
            int first
        )
        {
            bool legacy = version == LuaCompatibilityVersion.Lua52;
            int limit = legacy ? 17 : 250;
            if (args.Count - first <= limit)
            {
                return;
            }

            int argumentNumber = legacy ? 17 : 252;
            if (first > 0 && args.IsMethodCall)
            {
                argumentNumber--;
            }

            throw ScriptRuntimeException.BadArgument(
                argumentNumber - 1,
                "lines",
                legacy ? "too many options" : "too many arguments"
            );
        }

        private LuaValue Next(
            in ScriptExecutionContext executionContext,
            in CallbackArgumentsView args
        )
        {
            if (!_file.IsOpen())
            {
                throw new ScriptRuntimeException("file is already closed");
            }

            // As in io_readline, the formats follow the iterator's own first argument, so
            // errors report the first format as argument #2.
            LuaValue result = _file.ReadFormats(
                executionContext.Script,
                new CallbackArgumentsView(
                    new ReadOnlySpan<LuaValue>(_formats),
                    false,
                    executionContext.Script.CompatibilityVersion
                ),
                0,
                1,
                FunctionName
            );
            LuaValue firstResult = result.Type == DataType.Tuple ? result.Tuple[0] : result;
            if (firstResult.CastToBool())
            {
                return result;
            }

            // A failed read that carries a message is a read error, which the iterator raises.
            if (result.Type == DataType.Tuple && result.Tuple.Length > 1)
            {
                throw new ScriptRuntimeException(result.Tuple[1].ToPrintString());
            }

            if (_closeAtEnd)
            {
                _file.Close();
            }

            return LuaValue.Void;
        }
    }
}
