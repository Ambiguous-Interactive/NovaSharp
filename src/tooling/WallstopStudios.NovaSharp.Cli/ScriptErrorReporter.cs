namespace WallstopStudios.NovaSharp.Cli
{
    using System;
    using System.IO;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib;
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
        private const int MaxNestedErrorDepth = 16;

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
            string message = FormatMessage(
                script,
                exception,
                out bool includeTraceback,
                out InterpreterException tracebackException
            );
            if (script != null)
            {
                IoModule.FlushErrorFile(script);
            }

            if (message == null)
            {
                return;
            }

            try
            {
                WriteReport(writer, script, message, includeTraceback, tracebackException);
            }
#pragma warning disable CA1031 // CLI error reporting must not throw when stderr is unavailable.
            catch (Exception)
#pragma warning restore CA1031
            {
                // The exit code was already set; there is nowhere else to report the failure.
            }
        }

        private static void WriteReport(
            TextWriter writer,
            Script script,
            string message,
            bool includeTraceback,
            InterpreterException tracebackException
        )
        {
            writer.Write(ProgramName);
            writer.Write(": ");
            writer.WriteLine(message);

            if (
                !includeTraceback
                || tracebackException.CallStack == null
                || tracebackException.CallStack.Count == 0
            )
            {
                writer.Flush();
                return;
            }

            writer.WriteLine("stack traceback:");
            foreach (WatchItem item in tracebackException.CallStack)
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

        private static string FormatMessage(
            Script script,
            InterpreterException exception,
            out bool includeTraceback,
            out InterpreterException tracebackException
        )
        {
            return FormatMessage(
                script,
                exception,
                0,
                out includeTraceback,
                out tracebackException
            );
        }

        private static string FormatMessage(
            Script script,
            InterpreterException exception,
            int depth,
            out bool includeTraceback,
            out InterpreterException tracebackException
        )
        {
            includeTraceback = true;
            tracebackException = exception;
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

                if (script != null)
                {
                    LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                        script.CompatibilityVersion
                    );
                    if (
                        errorValue.Type == DataType.Nil
                        && (
                            version == LuaCompatibilityVersion.Lua51
                            || version == LuaCompatibilityVersion.Lua52
                        )
                    )
                    {
                        includeTraceback = false;
                        return null;
                    }

                    if (
                        TryFormatErrorObjectWithMetamethod(
                            script,
                            version,
                            errorValue,
                            depth,
                            out string formatted,
                            out includeTraceback,
                            out InterpreterException nestedException
                        )
                    )
                    {
                        tracebackException = nestedException ?? tracebackException;
                        return formatted;
                    }

                    if (version == LuaCompatibilityVersion.Lua51)
                    {
                        includeTraceback = false;
                        return "(error object is not a string)";
                    }

                    if (version == LuaCompatibilityVersion.Lua52)
                    {
                        includeTraceback = false;
                        return "(no error message)";
                    }
                }

                return "(error object is a " + errorValue.Type.ToLuaTypeString() + " value)";
            }

            return exception.LuaDecoratedMessage ?? exception.DecoratedMessage ?? exception.Message;
        }

        private static bool TryFormatErrorObjectWithMetamethod(
            Script script,
            LuaCompatibilityVersion version,
            LuaValue errorValue,
            int depth,
            out string formatted,
            out bool includeTraceback,
            out InterpreterException nestedException
        )
        {
            formatted = null;
            includeTraceback = true;
            nestedException = null;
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
                LuaValue result = FirstResultValue(script.CallValues(metamethod, errorValue));
                if (result.Type == DataType.String)
                {
                    formatted = result.String;
                    includeTraceback = false;
                    return true;
                }

                if (result.Type == DataType.Number && version == LuaCompatibilityVersion.Lua52)
                {
                    formatted = result.ToPrintString(script.CompatibilityVersion);
                    includeTraceback = false;
                    return true;
                }

                if (version == LuaCompatibilityVersion.Lua52)
                {
                    includeTraceback = false;
                    formatted =
                        result.Type == DataType.Nil ? null : "(error object is not a string)";
                    return true;
                }
            }
            catch (InterpreterException ex)
            {
                if (depth < MaxNestedErrorDepth)
                {
                    formatted = FormatMessage(
                        script,
                        ex,
                        depth + 1,
                        out bool nestedIncludeTraceback,
                        out InterpreterException nestedTracebackException
                    );
                    includeTraceback = nestedIncludeTraceback;
                    nestedException = nestedTracebackException ?? ex;
                    return true;
                }

                formatted = ex.LuaDecoratedMessage ?? ex.Message;
                nestedException = ex;
                return true;
            }

            return false;
        }

        private static LuaValue FirstResultValue(LuaValue result)
        {
            if (result.Type != DataType.Tuple)
            {
                return result;
            }

            LuaValue[] values = result.Tuple;
            return values != null && values.Length > 0 ? values[0] : LuaValue.Nil;
        }
    }
}
