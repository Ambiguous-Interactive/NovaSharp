namespace WallstopStudios.NovaSharp.Cli
{
    using System;
    using System.IO;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Debugging;
    using WallstopStudios.NovaSharp.Interpreter.Errors;

    /// <summary>
    /// Formats uncaught Lua errors and tracebacks for the command-line runner.
    /// </summary>
    internal static class ScriptErrorReporter
    {
        /// <summary>
        /// Program name used to prefix uncaught script errors, as reference Lua prefixes them
        /// with the interpreter's argv[0].
        /// </summary>
        internal const string ProgramName = "NovaSharp";

        /// <summary>
        /// Writes an uncaught script error and its Lua-style traceback to the supplied writer.
        /// </summary>
        /// <param name="writer">Error output, normally standard error.</param>
        /// <param name="script">Script that produced the error, used to format source locations.</param>
        /// <param name="exception">Interpreter failure to report.</param>
        internal static void Report(
            TextWriter writer,
            Script script,
            InterpreterException exception
        )
        {
            writer.Write(ProgramName);
            writer.Write(": ");
            writer.WriteLine(FormatMessage(script, exception));

            if (exception.CallStack == null || exception.CallStack.Count == 0)
            {
                writer.Flush();
                return;
            }

            writer.WriteLine("stack traceback:");
            foreach (WatchItem item in exception.CallStack)
            {
                if (item == null)
                {
                    continue;
                }

                string name =
                    item.Name == null
                        ? item.RetAddress < 0
                            ? "main chunk"
                            : "?"
                        : "function '" + item.Name + "'";
                string location =
                    item.IsIteratorMetamethodDispatcher || item.IsClrFunction ? "[C]"
                    : item.Location != null && script != null
                        ? item.Location.FormatLocation(script, forceClassicFormat: true)
                    : "[clr]";
                writer.Write('\t');
                writer.Write(location);
                writer.Write(": in ");
                writer.WriteLine(name);
            }

            writer.Flush();
        }

        private static string FormatMessage(Script script, InterpreterException exception)
        {
            if (exception is ScriptRuntimeException runtime && runtime.HasErrorValue)
            {
                LuaValue errorValue = runtime.GetErrorObject();
                if (errorValue.Type == DataType.String)
                {
                    return errorValue.String;
                }

                if (errorValue.Type == DataType.Number && script != null)
                {
                    return errorValue.ToPrintString(script.CompatibilityVersion);
                }

                if (
                    script != null
                    && TryFormatErrorObjectWithMetamethod(script, errorValue, out string formatted)
                )
                {
                    return formatted;
                }

                if (
                    script != null
                    && LuaVersionDefaults.Resolve(script.CompatibilityVersion)
                        == LuaCompatibilityVersion.Lua51
                )
                {
                    return "(error object is not a string)";
                }

                return "(error object is a " + errorValue.Type.ToLuaTypeString() + " value)";
            }

            return exception.LuaDecoratedMessage ?? exception.DecoratedMessage ?? exception.Message;
        }

        private static bool TryFormatErrorObjectWithMetamethod(
            Script script,
            LuaValue errorValue,
            out string formatted
        )
        {
            formatted = null;
            LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                script.CompatibilityVersion
            );
            if (
                version == LuaCompatibilityVersion.Lua51
                || !script.TryGetMetamethod(
                    errorValue,
                    Metamethods.ToStringMeta,
                    out LuaValue metamethod
                )
                || metamethod.IsNil
            )
            {
                return false;
            }

            try
            {
                LuaValue result = script.CallValues(metamethod, errorValue);
                if (result.Type == DataType.String)
                {
                    formatted = result.String;
                    return true;
                }

                if (result.Type == DataType.Number && version == LuaCompatibilityVersion.Lua52)
                {
                    formatted = result.ToPrintString(script.CompatibilityVersion);
                    return true;
                }
            }
            catch (InterpreterException ex)
            {
                formatted = ex.LuaDecoratedMessage ?? ex.Message;
                return true;
            }

            return false;
        }
    }
}
