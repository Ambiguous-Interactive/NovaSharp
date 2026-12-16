namespace WallstopStudios.NovaSharp.Interpreter.CoreLib
{
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Modules;

    /// <summary>
    /// Standard-handle-only <c>io</c> module for limited platforms. It reuses the full
    /// <c>io</c> implementation for the three host streams and default-handle operations while
    /// omitting file-system and process entry points.
    /// </summary>
    [NovaSharpModule(Namespace = "io")]
    internal static class StdIoModule
    {
        /// <summary>
        /// Registers the io table metatable and host standard streams, using
        /// <see cref="System.IO.Stream.Null"/> for handles the host did not supply.
        /// </summary>
        public static void NovaSharpInit(Table globalTable, Table ioTable)
        {
            IoModule.Initialize(globalTable, ioTable, allowMissingHostStreams: true);
        }

        [NovaSharpModuleMethod(Name = "close")]
        private static LuaValue Close(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            return IoModule.Close(executionContext, args);
        }

        [NovaSharpModuleMethod(Name = "flush")]
        private static LuaValue Flush(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            return IoModule.Flush(executionContext, args);
        }

        [NovaSharpModuleMethod(Name = "input")]
        private static LuaValue Input(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            IoModule.RejectFilePathArgument(args, "input");
            return IoModule.Input(executionContext, args);
        }

        [NovaSharpModuleMethod(Name = "output")]
        private static LuaValue Output(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            IoModule.RejectFilePathArgument(args, "output");
            return IoModule.Output(executionContext, args);
        }

        [NovaSharpModuleMethod(Name = "lines")]
        private static LuaValue Lines(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            IoModule.RejectFilePathArgument(args, "lines");
            return IoModule.Lines(executionContext, args);
        }

        [NovaSharpModuleMethod(Name = "type")]
        private static LuaValue Type(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            return IoModule.Type(executionContext, args);
        }

        [NovaSharpModuleMethod(Name = "read")]
        private static LuaValue Read(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            return IoModule.Read(executionContext, args);
        }

        [NovaSharpModuleMethod(Name = "write")]
        private static LuaValue Write(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            return IoModule.Write(executionContext, args);
        }
    }
}
