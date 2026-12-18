namespace WallstopStudios.NovaSharp.Interpreter.CoreLib
{
    using System;
    using System.IO;
    using System.Security;
    using System.Text;
    using global::NovaSharp;
    using Cysharp.Text;
    using IO;
    using Platforms;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Interop;
    using WallstopStudios.NovaSharp.Interpreter.Modules;

    /// <summary>
    /// Class implementing io Lua functions. Proper support requires a compatible IPlatformAccessor
    /// </summary>
    [NovaSharpModule(Namespace = "io")]
    internal static class IoModule
    {
        /// <summary>
        /// Initializes Lua's <c>io</c> module (§6.8) by registering the file userdata, wiring the
        /// module metatable, and snapshotting the host standard streams for the deferred
        /// <c>io.stdin</c>/<c>io.stdout</c>/<c>io.stderr</c> wrappers.
        /// </summary>
        /// <param name="globalTable">The global table that will expose the <c>io</c> helpers.</param>
        /// <param name="ioTable">The table representing the <c>io</c> namespace.</param>
        public static void NovaSharpInit(Table globalTable, Table ioTable)
        {
            Initialize(globalTable, ioTable, allowMissingHostStreams: false);
        }

        /// <summary>
        /// Shared initializer for the full <c>io</c> module and the limited-platform stdio-only
        /// module. When <paramref name="allowMissingHostStreams"/> is set, a standard stream the
        /// host did not supply is backed by <see cref="Stream.Null"/> instead of querying the
        /// platform accessor for a stream the limited platform does not provide.
        /// </summary>
        internal static void Initialize(
            Table globalTable,
            Table ioTable,
            bool allowMissingHostStreams
        )
        {
            globalTable = ModuleArgumentValidation.RequireTable(globalTable, nameof(globalTable));
            ioTable = ModuleArgumentValidation.RequireTable(ioTable, nameof(ioTable));
            Script ownerScript = ModuleArgumentValidation.RequireScript(
                globalTable.OwnerScript,
                nameof(globalTable)
            );

            Table meta = new(ioTable.OwnerScript);
            LuaValue index = LuaValue.NewCallback(
                CallbackFunction.FromArgumentView(
                    ioTable.OwnerScript,
                    __index_callback,
                    "__index_callback"
                )
            );
            meta.Set(Metamethods.Index, index);
            ioTable.MetaTable = meta;

            // Create the handles now, with the streams captured at module-open time. Only the
            // buffered reader/writer wrappers are deferred to first use.
            SetStandardFile(
                ownerScript,
                StandardFileType.StdIn,
                ownerScript.Options.Stdin,
                allowMissingHostStreams
            );
            SetStandardFile(
                ownerScript,
                StandardFileType.StdOut,
                ownerScript.Options.Stdout,
                allowMissingHostStreams
            );
            SetStandardFile(
                ownerScript,
                StandardFileType.StdErr,
                ownerScript.Options.Stderr,
                allowMissingHostStreams
            );
        }

        private static LuaValue __index_callback(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            string name = args[1].CastToString();

            if (name == "stdin")
            {
                return GetStandardFile(executionContext.Script, StandardFileType.StdIn);
            }
            else if (name == "stdout")
            {
                return GetStandardFile(executionContext.Script, StandardFileType.StdOut);
            }
            else if (name == "stderr")
            {
                return GetStandardFile(executionContext.Script, StandardFileType.StdErr);
            }
            else
            {
                return LuaValue.Nil;
            }
        }

        private static string GetStandardFileName(StandardFileType file)
        {
            if (Enum.IsDefined(typeof(StandardFileType), file))
            {
                return EnumStringCache<StandardFileType>.GetName(file);
            }

            // Public callers can pass invalid enum values; do not retain them in a cache.
#pragma warning disable RS0030 // Undefined StandardFileType values intentionally fall back to ToString().
            return file.ToString();
#pragma warning restore RS0030
        }

        private const string StandardFileRegistryPrefix = "853BEAAF298648839E2C99D005E1DF94_";

        private static string StandardFileKey(StandardFileType file)
        {
            return StandardFileRegistryPrefix + "STD_" + GetStandardFileName(file);
        }

        private static string DefaultFileKey(StandardFileType file)
        {
            return StandardFileRegistryPrefix + GetStandardFileName(file);
        }

        private static LuaValue GetStandardFile(Script s, StandardFileType file)
        {
            s = ModuleArgumentValidation.RequireScript(s, nameof(s));
            return s.Registry.Get(StandardFileKey(file));
        }

        /// <summary>
        /// Returns the script's <c>io.stdout</c> handle, or <see langword="null"/> when the
        /// <c>io</c> module is not loaded.
        /// </summary>
        /// <param name="script">Script whose handle is returned.</param>
        internal static StreamFileUserDataBase GetStandardOutputFile(Script script)
        {
            script = ModuleArgumentValidation.RequireScript(script, nameof(script));
            return AsFile(script.Registry.Get(StandardFileKey(StandardFileType.StdOut)))
                as StreamFileUserDataBase;
        }

        /// <summary>
        /// Returns the script's <c>io.stdin</c> handle, or <see langword="null"/> when the
        /// <c>io</c> module is not loaded.
        /// </summary>
        /// <param name="script">Script whose standard-input handle is returned.</param>
        internal static StreamFileUserDataBase GetStandardInputFile(Script script)
        {
            script = ModuleArgumentValidation.RequireScript(script, nameof(script));
            return AsFile(script.Registry.Get(StandardFileKey(StandardFileType.StdIn)))
                as StreamFileUserDataBase;
        }

        /// <summary>
        /// Returns the script's <c>io.stderr</c> handle, or <see langword="null"/> when the
        /// <c>io</c> module is not loaded.
        /// </summary>
        /// <param name="script">Script whose standard-error handle is returned.</param>
        internal static StreamFileUserDataBase GetStandardErrorFile(Script script)
        {
            script = ModuleArgumentValidation.RequireScript(script, nameof(script));
            return AsFile(script.Registry.Get(StandardFileKey(StandardFileType.StdErr)))
                as StreamFileUserDataBase;
        }

        /// <summary>
        /// Returns the active error output handle for diagnostics: a host-overridden default
        /// error handle when present, otherwise <c>io.stderr</c>.
        /// </summary>
        /// <param name="script">Script whose error output handle is returned.</param>
        internal static StreamFileUserDataBase GetErrorFile(Script script)
        {
            script = ModuleArgumentValidation.RequireScript(script, nameof(script));
            FileUserDataBase defaultFile = AsFile(
                script.Registry.Get(DefaultFileKey(StandardFileType.StdErr))
            );
            if (defaultFile is StreamFileUserDataBase stream && stream.IsOpen())
            {
                return stream;
            }

            return GetStandardErrorFile(script);
        }

        /// <summary>
        /// Flushes buffered diagnostic/error output before a host writes directly to standard
        /// error, preserving earlier Lua writes ahead of host diagnostics.
        /// </summary>
        /// <param name="script">Script whose error output handle is flushed.</param>
        internal static void FlushErrorFile(Script script)
        {
            script = ModuleArgumentValidation.RequireScript(script, nameof(script));
            GetErrorFile(script)?.FlushBufferedOutput();
        }

        /// <summary>
        /// Flushes text buffered in <c>io.stdout</c>, <c>io.stderr</c>, and the default output
        /// file, as reference Lua's C runtime does when the interpreter exits. Absent, closed, and
        /// unwritten handles are skipped, and a failing stream does not stop the others: stream
        /// failures are ignored, as they are when reference Lua exits.
        /// </summary>
        /// <param name="script">Script whose output files are flushed.</param>
        internal static void FlushOutputFiles(Script script)
        {
            script = ModuleArgumentValidation.RequireScript(script, nameof(script));
            Table r = script.Registry;
            FileUserDataBase stdout = AsFile(r.Get(StandardFileKey(StandardFileType.StdOut)));
            FileUserDataBase stderr = AsFile(r.Get(StandardFileKey(StandardFileType.StdErr)));
            FileUserDataBase output = AsFile(r.Get(DefaultFileKey(StandardFileType.StdOut)));

            FlushBuffered(stdout);
            FlushBuffered(stderr);
            if (!ReferenceEquals(output, stdout) && !ReferenceEquals(output, stderr))
            {
                FlushBuffered(output);
            }
        }

        private static FileUserDataBase AsFile(LuaValue value)
        {
            return value.Type == DataType.UserData
                ? value.UserData.Object as FileUserDataBase
                : null;
        }

        private static void FlushBuffered(FileUserDataBase file)
        {
            if (file is StreamFileUserDataBase stream)
            {
                stream.FlushBufferedOutput();
            }
        }

        private static void SetStandardFile(
            Script s,
            StandardFileType file,
            Stream optionsStream,
            bool allowMissingHostStreams
        )
        {
            s = ModuleArgumentValidation.RequireScript(s, nameof(s));
            Table r = s.Registry;

            if (optionsStream == null && !allowMissingHostStreams)
            {
                optionsStream = Script.GlobalOptions.Platform.GetStandardStream(file);
            }

            optionsStream ??= Stream.Null;

            FileUserDataBase udb =
                file == StandardFileType.StdIn
                    ? StandardIoFileUserDataBase.CreateInputStream(optionsStream)
                    : StandardIoFileUserDataBase.CreateOutputStream(optionsStream);

            r.Set(StandardFileKey(file), FileUserDataDescriptor.CreateValue(s, udb));
        }

        private static FileUserDataBase GetDefaultFile(
            ScriptExecutionContext executionContext,
            StandardFileType file
        )
        {
            return (FileUserDataBase)GetDefaultFileValue(executionContext, file).UserData.Object;
        }

        /// <summary>
        /// Returns the default input or output for <c>io.read</c>, <c>io.write</c>, and
        /// <c>io.flush</c>, as reference <c>getiofile</c> does: a closed default file raises
        /// "standard output file is closed" through Lua 5.3 and "default output file is closed"
        /// from 5.4, even when the call reads or writes nothing.
        /// </summary>
        private static LuaValue GetIoFileValue(
            ScriptExecutionContext executionContext,
            StandardFileType file
        )
        {
            LuaValue value = GetDefaultFileValue(executionContext, file);
            if (((FileUserDataBase)value.UserData.Object).IsOpen())
            {
                return value;
            }

            bool input = file == StandardFileType.StdIn;
            string message =
                LuaVersionDefaults.Resolve(executionContext.Script.CompatibilityVersion)
                >= LuaCompatibilityVersion.Lua54
                    ? input
                        ? "default input file is closed"
                        : "default output file is closed"
                    : input
                        ? "standard input file is closed"
                        : "standard output file is closed";
            throw new ScriptRuntimeException(message);
        }

        private static LuaValue GetDefaultFileValue(
            ScriptExecutionContext executionContext,
            StandardFileType file
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            Table r = executionContext.Script.Registry;

            LuaValue ff = r.Get(DefaultFileKey(file));

            if (ff.IsNil)
            {
                ff = GetStandardFile(executionContext.Script, file);
            }

            ff.CheckUserDataType<FileUserDataBase>(
                "getdefaultfile(" + GetStandardFileName(file) + ")"
            );
            return ff;
        }

        /// <summary>
        /// Stores the provided file handle as the default stream for the specified standard slot.
        /// </summary>
        /// <param name="executionContext">Execution context providing the owning script.</param>
        /// <param name="file">Which default stream (stdin/stdout/stderr) to update.</param>
        /// <param name="fileHandle">Userdata that becomes the new default handle.</param>
        private static void SetDefaultFile(
            ScriptExecutionContext executionContext,
            StandardFileType file,
            FileUserDataBase fileHandle
        )
        {
            SetDefaultFile(executionContext.Script, file, fileHandle);
        }

        /// <summary>
        /// Writes the provided userdata into the registry entry that tracks the active default stream.
        /// </summary>
        /// <param name="script">Script whose registry should be updated.</param>
        /// <param name="file">Target default stream slot.</param>
        /// <param name="fileHandle">Userdata representing the new default stream.</param>
        internal static void SetDefaultFile(
            Script script,
            StandardFileType file,
            FileUserDataBase fileHandle
        )
        {
            script = ModuleArgumentValidation.RequireScript(script, nameof(script));
            Table r = script.Registry;
            r.Set(DefaultFileKey(file), FileUserDataDescriptor.CreateValue(script, fileHandle));
        }

        /// <summary>
        /// Replaces one of the default <c>io</c> streams with a host <see cref="Stream"/>, wrapping it
        /// in a Lua-accessible <see cref="FileUserDataBase"/>.
        /// </summary>
        /// <param name="script">Script whose default stream should be overridden.</param>
        /// <param name="file">The standard stream slot to update.</param>
        /// <param name="stream">Host stream exposed to Lua.</param>
        public static void SetDefaultFile(Script script, StandardFileType file, Stream stream)
        {
            script = ModuleArgumentValidation.RequireScript(script, nameof(script));
            if (file == StandardFileType.StdIn)
            {
                SetDefaultFile(script, file, StandardIoFileUserDataBase.CreateInputStream(stream));
            }
            else
            {
                SetDefaultFile(script, file, StandardIoFileUserDataBase.CreateOutputStream(stream));
            }
        }

        /// <summary>
        /// Implements Lua's <c>io.close</c> (§6.8) by closing the provided handle or the default stdout stream.
        /// </summary>
        /// <param name="executionContext">Runtime context supplying the current script.</param>
        /// <param name="args">Optional userdata argument naming the file to close.</param>
        /// <returns><c>true</c> on success or <c>(nil, message, code)</c> for recoverable IO errors.</returns>
        [NovaSharpModuleMethod(Name = "close")]
        public static LuaValue Close(
            ScriptExecutionContext executionContext,
            CallbackArguments args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            args = ModuleArgumentValidation.RequireArguments(args, nameof(args));

            return Close(executionContext, new CallbackArgumentsView(args));
        }

        /// <summary>Argument-view implementation of Lua's <c>io.close</c>.</summary>
        [NovaSharpModuleMethod(Name = "close")]
        internal static LuaValue Close(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            // Only a missing argument means the default output; nil is a bad argument.
            return args.Count == 0
                ? CloseDefaultOutput(executionContext)
                : FileUserDataDescriptor.CheckFile(args[0], "close").Close();
        }

        /// <summary>
        /// Closes the default output file, as <c>io.close()</c> does without an argument.
        /// </summary>
        /// <param name="executionContext">Runtime context owning the default files.</param>
        /// <returns>The result of closing the file.</returns>
        internal static LuaValue CloseDefaultOutput(ScriptExecutionContext executionContext)
        {
            return GetDefaultFile(executionContext, StandardFileType.StdOut).Close();
        }

        /// <summary>
        /// Implements Lua's <c>io.flush</c>, which flushes the default output and ignores its
        /// arguments.
        /// </summary>
        /// <param name="executionContext">Runtime context for the current script.</param>
        /// <param name="args">Ignored, as in reference Lua.</param>
        /// <returns>Lua boolean true when the flush succeeds.</returns>
        [NovaSharpModuleMethod(Name = "flush")]
        public static LuaValue Flush(
            ScriptExecutionContext executionContext,
            CallbackArguments args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            args = ModuleArgumentValidation.RequireArguments(args, nameof(args));

            return Flush(executionContext, new CallbackArgumentsView(args));
        }

        /// <summary>Argument-view implementation of Lua's <c>io.flush</c>.</summary>
        [NovaSharpModuleMethod(Name = "flush")]
        internal static LuaValue Flush(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            // Reference io.flush ignores its arguments.
            (
                (FileUserDataBase)
                    GetIoFileValue(executionContext, StandardFileType.StdOut).UserData.Object
            ).Flush();
            return LuaValue.True;
        }

        /// <summary>
        /// Implements Lua's <c>io.input</c>, returning the current default stdin or rebinding it.
        /// </summary>
        /// <param name="executionContext">Runtime context supplying registry access.</param>
        /// <param name="args">Optional filename or userdata specifying the new default input handle.</param>
        /// <returns>The active stdin handle.</returns>
        [NovaSharpModuleMethod(Name = "input")]
        public static LuaValue Input(
            ScriptExecutionContext executionContext,
            CallbackArguments args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            args = ModuleArgumentValidation.RequireArguments(args, nameof(args));

            return Input(executionContext, new CallbackArgumentsView(args));
        }

        /// <summary>Argument-view implementation of Lua's <c>io.input</c>.</summary>
        [NovaSharpModuleMethod(Name = "input")]
        internal static LuaValue Input(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            return HandleDefaultStreamSetter(executionContext, args, StandardFileType.StdIn);
        }

        /// <summary>
        /// Implements Lua's <c>io.output</c>, returning the current default stdout or rebinding it.
        /// </summary>
        /// <param name="executionContext">Runtime context supplying registry access.</param>
        /// <param name="args">Optional filename or userdata specifying the new default output handle.</param>
        /// <returns>The active stdout handle.</returns>
        [NovaSharpModuleMethod(Name = "output")]
        public static LuaValue Output(
            ScriptExecutionContext executionContext,
            CallbackArguments args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            args = ModuleArgumentValidation.RequireArguments(args, nameof(args));

            return Output(executionContext, new CallbackArgumentsView(args));
        }

        /// <summary>Argument-view implementation of Lua's <c>io.output</c>.</summary>
        [NovaSharpModuleMethod(Name = "output")]
        internal static LuaValue Output(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            return HandleDefaultStreamSetter(executionContext, args, StandardFileType.StdOut);
        }

        /// <summary>
        /// Rejects file-name arguments on the limited-platform stdio-only module, where only
        /// host-supplied standard streams are reachable. Strings and numbers select a path in the
        /// full module, so they raise the platform restriction instead of reaching the file system.
        /// </summary>
        internal static void RejectFilePathArgument(CallbackArgumentsView args, string functionName)
        {
            if (args.Count == 0)
            {
                return;
            }

            DataType type = args[0].Type;
            if (type == DataType.String || type == DataType.Number)
            {
                throw new ScriptRuntimeException(
                    "io.{0} cannot open files on this platform.",
                    functionName
                );
            }
        }

        private static LuaValue HandleDefaultStreamSetter(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args,
            StandardFileType defaultFiles
        )
        {
            if (args.Count == 0 || args[0].IsNil)
            {
                FileUserDataBase file = GetDefaultFile(executionContext, defaultFiles);
                return CreateFileUserData(executionContext.Script, file);
            }

            FileUserDataBase inp;
            bool isInput = defaultFiles == StandardFileType.StdIn;
            string functionName = isInput ? "input" : "output";
            if (args[0].Type == DataType.String || args[0].Type == DataType.Number)
            {
                string fileName = args.AsType(
                    executionContext,
                    0,
                    functionName,
                    DataType.String,
                    false
                ).String;
                try
                {
                    inp = Open(
                        executionContext,
                        fileName,
                        GetUtf8Encoding(),
                        isInput ? "r" : "w",
                        isBinaryMode: false
                    );
                }
                catch (Exception ex) when (IsRecoverableIoOpenException(ex))
                {
                    throw CreateOpenFileError(
                        LuaVersionDefaults.Resolve(executionContext.Script.CompatibilityVersion),
                        ex,
                        fileName,
                        functionName
                    );
                }
            }
            else
            {
                inp = FileUserDataDescriptor.CheckFile(args[0], functionName);
            }

            SetDefaultFile(executionContext, defaultFiles, inp);

            return CreateFileUserData(executionContext.Script, inp);
        }

        private static UTF8Encoding GetUtf8Encoding()
        {
            return new UTF8Encoding(false);
        }

        /// <summary>
        /// Implements Lua's <c>io.lines</c> iterator (§6.8), which reads a file lazily with the
        /// formats that follow the file name (Lua 5.2 and later).
        /// </summary>
        /// <param name="executionContext">Runtime context owning the script and platform accessor.</param>
        /// <param name="args">
        /// The path to read, or <c>nil</c> or nothing for the default input, then the formats.
        /// </param>
        /// <returns>
        /// The iterator function. For a file name in Lua 5.4+, the quadruple
        /// <c>(iterator, nil, nil, file_handle)</c>, whose file handle can be a to-be-closed
        /// variable. The iterator closes a file it opened at the end of the file; it leaves the
        /// default input open.
        /// </returns>
        [NovaSharpModuleMethod(Name = "lines")]
        public static LuaValue Lines(
            ScriptExecutionContext executionContext,
            CallbackArguments args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            args = ModuleArgumentValidation.RequireArguments(args, nameof(args));

            return Lines(executionContext, new CallbackArgumentsView(args));
        }

        /// <summary>Argument-view implementation of Lua's <c>io.lines</c>.</summary>
        [NovaSharpModuleMethod(Name = "lines")]
        internal static LuaValue Lines(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            LuaValue name = args[0];
            if (name.IsNil)
            {
                // Lua 5.1 reads the default input only when the name is absent: its f_lines
                // checks argument 1, so an explicit nil is not a file.
                if (
                    name.Type == DataType.Nil
                    && LuaVersionDefaults.Resolve(executionContext.Script.CompatibilityVersion)
                        == LuaCompatibilityVersion.Lua51
                )
                {
                    throw ScriptRuntimeException.BadArgument(0, "lines", "FILE*", "nil", false);
                }

                FileUserDataBase defaultInput = GetDefaultFile(
                    executionContext,
                    StandardFileType.StdIn
                );
                return FileLineIterator.Create(
                    executionContext.Script,
                    defaultInput,
                    args,
                    1,
                    closeAtEnd: false
                );
            }

            string filename = args.AsType(
                executionContext,
                0,
                "lines",
                DataType.String,
                false
            ).String;

            LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                executionContext.Script.CompatibilityVersion
            );
            FileUserData fileHandle;
            try
            {
                fileHandle = Open(executionContext, filename, GetUtf8Encoding(), "r", false);
            }
            catch (Exception ex)
            {
                throw CreateOpenFileError(version, ex, filename, "lines");
            }

            LuaValue iterator;
            try
            {
                iterator = FileLineIterator.Create(
                    executionContext.Script,
                    fileHandle,
                    args,
                    1,
                    closeAtEnd: true
                );
            }
            catch (ScriptRuntimeException)
            {
                fileHandle.Close();
                throw;
            }

            // Lua 5.4+ also returns the file, so a generic for closes it as its to-be-closed
            // value when the loop ends early.
            if (version >= LuaCompatibilityVersion.Lua54)
            {
                return LuaValue.NewTuple(
                    iterator,
                    LuaValue.Nil,
                    LuaValue.Nil,
                    CreateFileUserData(executionContext.Script, fileHandle)
                );
            }

            return iterator;
        }

        /// <summary>
        /// Implements Lua's <c>io.open</c>, returning a userdata that wraps the requested file/mode/encoding.
        /// </summary>
        /// <param name="executionContext">Runtime context supplying the platform accessor.</param>
        /// <param name="args">Filename, mode, and encoding arguments from Lua.</param>
        /// <returns>The opened file userdata or <c>(nil, message)</c> on recoverable failure.</returns>
        [NovaSharpModuleMethod(Name = "open")]
        public static LuaValue Open(ScriptExecutionContext executionContext, CallbackArguments args)
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            args = ModuleArgumentValidation.RequireArguments(args, nameof(args));

            return Open(executionContext, new CallbackArgumentsView(args));
        }

        [NovaSharpModuleMethod(Name = "open")]
        private static LuaValue Open(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            string filename = args.AsType(
                executionContext,
                0,
                "open",
                DataType.String,
                false
            ).String;
            LuaValue vmode = args.AsType(executionContext, 1, "open", DataType.String, true);
            LuaValue vencoding = args.AsType(executionContext, 2, "open", DataType.String, true);

            string mode = vmode.IsNil ? "r" : vmode.String;

            // Version-specific handling for invalid mode:
            // Lua 5.1: Returns (nil, error_message) for invalid mode
            // Lua 5.2+: Throws "bad argument #2 to 'open' (invalid mode)"
            if (ContainsInvalidModeCharacters(mode))
            {
                LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                    executionContext.Script.CompatibilityVersion
                );
                if (version == LuaCompatibilityVersion.Lua51)
                {
                    return LuaValue.NewTuple(
                        LuaValue.Nil,
                        LuaValue.NewString(filename + ": invalid mode")
                    );
                }

                throw new ScriptRuntimeException("bad argument #2 to 'open' (invalid mode)");
            }

            try
            {
                string encoding = vencoding.IsNil ? null : vencoding.String;

                // list of codes: http://msdn.microsoft.com/en-us/library/vstudio/system.text.encoding%28v=vs.90%29.aspx.
                // In addition, "binary" is available.
                Encoding e = null;
                bool isBinary = Framework.Do.StringContainsChar(mode, 'b');

                if (encoding == "binary")
                {
                    isBinary = true;
                    e = new BinaryEncoding();
                }
                else if (encoding == null)
                {
                    if (!isBinary)
                    {
                        e = GetUtf8Encoding();
                    }
                    else
                    {
                        e = new BinaryEncoding();
                    }
                }
                else
                {
                    if (isBinary)
                    {
                        throw new ScriptRuntimeException(
                            "Can't specify encodings other than nil or 'binary' for binary streams."
                        );
                    }

                    e = Encoding.GetEncoding(encoding);
                }

                return CreateFileUserData(
                    executionContext.Script,
                    Open(executionContext, filename, e, mode, isBinary)
                );
            }
            catch (Exception ex) when (IsRecoverableIoOpenException(ex))
            {
                return CreateIoOpenFailure(ex, filename);
            }
        }

        /// <summary>
        /// Converts a host exception into a Lua-facing IO error string that mirrors the reference interpreter.
        /// </summary>
        /// <param name="ex">Exception raised during IO.</param>
        /// <param name="filename">Filename involved in the operation.</param>
        /// <returns>A normalized message suitable for tuples returned by <c>io</c> APIs.</returns>
        public static string IoExceptionToLuaMessage(Exception ex, string filename)
        {
            if (ex == null)
            {
                throw new ArgumentNullException(nameof(ex));
            }

            if (ex is FileNotFoundException || ex is DirectoryNotFoundException)
            {
                using Utf16ValueStringBuilder sb = ZStringBuilder.Create();
                sb.Append(filename);
                sb.Append(": No such file or directory");
                return sb.ToString();
            }
            else
            {
                return ex.Message;
            }
        }

        /// <summary>
        /// Creates the error <c>io.lines</c>, <c>io.input</c>, and <c>io.output</c> raise when
        /// they cannot open a named file: Lua 5.1 reports a bad argument holding the
        /// <c>io.open</c> message, and 5.2 and later raise <c>cannot open file 'name' (reason)</c>.
        /// </summary>
        private static ScriptRuntimeException CreateOpenFileError(
            LuaCompatibilityVersion version,
            Exception ex,
            string filename,
            string functionName
        )
        {
            string message = IoExceptionToLuaMessage(ex, filename);
            if (version == LuaCompatibilityVersion.Lua51)
            {
                return ScriptRuntimeException.BadArgument(0, functionName, message);
            }

            string prefix = filename + ": ";
            string reason = message.StartsWith(prefix, StringComparison.Ordinal)
                ? message.Substring(prefix.Length)
                : message;
            return new ScriptRuntimeException("cannot open file '{0}' ({1})", filename, reason);
        }

        /// <summary>
        /// Implements Lua's <c>io.type</c>, classifying userdata handles as <c>"file"</c>, <c>"closed file"</c>, or <c>nil</c>.
        /// </summary>
        /// <param name="executionContext">Runtime context used for validation.</param>
        /// <param name="args">Arguments supplied from Lua (the value to classify).</param>
        /// <returns>A string dynvalue or <c>nil</c> when the value is not a file userdata.</returns>
        [NovaSharpModuleMethod(Name = "type")]
        public static LuaValue Type(ScriptExecutionContext executionContext, CallbackArguments args)
        {
            ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            args = ModuleArgumentValidation.RequireArguments(args, nameof(args));

            return Type(executionContext, new CallbackArgumentsView(args));
        }

        /// <summary>Argument-view implementation of Lua's <c>io.type</c>.</summary>
        [NovaSharpModuleMethod(Name = "type")]
        internal static LuaValue Type(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            if (args[0].Type != DataType.UserData)
            {
                return LuaValue.Nil;
            }

            if (args[0].UserData.Object is not FileUserDataBase file)
            {
                return LuaValue.Nil;
            }
            else if (file.IsOpen())
            {
                return LuaValue.NewString("file");
            }
            else
            {
                return LuaValue.NewString("closed file");
            }
        }

        /// <summary>
        /// Implements Lua's <c>io.read</c>, delegating to the default stdin handle.
        /// </summary>
        /// <param name="executionContext">Runtime context used to locate stdin.</param>
        /// <param name="args">Format specifiers or byte counts passed from Lua.</param>
        /// <returns>The values produced by <c>file:read</c> on the default input.</returns>
        [NovaSharpModuleMethod(Name = "read")]
        public static LuaValue Read(ScriptExecutionContext executionContext, CallbackArguments args)
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            args = ModuleArgumentValidation.RequireArguments(args, nameof(args));

            return Read(executionContext, new CallbackArgumentsView(args));
        }

        /// <summary>Argument-view implementation of Lua's <c>io.read</c>.</summary>
        [NovaSharpModuleMethod(Name = "read")]
        internal static LuaValue Read(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            FileUserDataBase file = (FileUserDataBase)
                GetIoFileValue(executionContext, StandardFileType.StdIn).UserData.Object;
            return file.Read(executionContext, args, 0);
        }

        /// <summary>
        /// Implements Lua's <c>io.write</c>, delegating to the default stdout handle.
        /// </summary>
        /// <param name="executionContext">Runtime context used to locate stdout.</param>
        /// <param name="args">Values to write.</param>
        /// <returns>The stdout userdata for chaining.</returns>
        [NovaSharpModuleMethod(Name = "write")]
        public static LuaValue Write(
            ScriptExecutionContext executionContext,
            CallbackArguments args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            args = ModuleArgumentValidation.RequireArguments(args, nameof(args));

            return Write(executionContext, new CallbackArgumentsView(args));
        }

        /// <summary>Argument-view implementation of Lua's <c>io.write</c>.</summary>
        [NovaSharpModuleMethod(Name = "write")]
        internal static LuaValue Write(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            LuaValue handle = GetIoFileValue(executionContext, StandardFileType.StdOut);
            return ((FileUserDataBase)handle.UserData.Object).Write(
                executionContext,
                args,
                0,
                handle
            );
        }

        /// <summary>
        /// Implements Lua's <c>io.tmpfile</c> by creating an anonymous read/write file owned by the host platform.
        /// </summary>
        /// <param name="executionContext">Runtime context providing platform access.</param>
        /// <param name="args">Unused arguments; present for signature compatibility.</param>
        /// <returns>The userdata representing the temporary file.</returns>
        [NovaSharpModuleMethod(Name = "tmpfile")]
        public static LuaValue TmpFile(
            ScriptExecutionContext executionContext,
            CallbackArguments args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            ModuleArgumentValidation.RequireArguments(args, nameof(args));

            return TmpFile(executionContext, new CallbackArgumentsView(args));
        }

        [NovaSharpModuleMethod(Name = "tmpfile")]
        private static LuaValue TmpFile(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            string tmpfilename = Script.GlobalOptions.Platform.GetTempFileName();
            FileUserDataBase file = Open(
                executionContext,
                tmpfilename,
                GetUtf8Encoding(),
                "w+",
                isBinaryMode: true
            );
            return CreateFileUserData(executionContext.Script, file);
        }

        private static LuaValue CreateFileUserData(Script script, FileUserDataBase file)
        {
            return FileUserDataDescriptor.CreateValue(script, file);
        }

        /// <summary>
        /// Lua `io.popen` is intentionally unsupported for security/sandboxing reasons. Calling this
        /// helper mirrors the behaviour of the TAP suites by raising a descriptive error so callers
        /// can fall back to other mechanisms (§6.8).
        /// </summary>
        /// <param name="executionContext">Runtime context (unused).</param>
        /// <param name="args">Command/mode arguments (validated for signature compatibility).</param>
        /// <returns>Never returns—always throws.</returns>
        [NovaSharpModuleMethod(Name = "popen")]
        public static LuaValue Popen(
            ScriptExecutionContext executionContext,
            CallbackArguments args
        )
        {
            ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            ModuleArgumentValidation.RequireArguments(args, nameof(args));

            return Popen(executionContext, new CallbackArgumentsView(args));
        }

        [NovaSharpModuleMethod(Name = "popen")]
        private static LuaValue Popen(
            ScriptExecutionContext executionContext,
            CallbackArgumentsView args
        )
        {
            throw new ScriptRuntimeException("io.popen is not supported on this platform.");
        }

        private static FileUserData Open(
            ScriptExecutionContext executionContext,
            string filename,
            Encoding encoding,
            string mode,
            bool isBinaryMode
        )
        {
            return new FileUserData(
                executionContext.Script,
                filename,
                encoding,
                mode,
                isBinaryMode
            );
        }

        private static bool ContainsInvalidModeCharacters(string mode)
        {
            if (string.IsNullOrEmpty(mode))
            {
                return true;
            }

            foreach (char candidate in mode)
            {
                if (!IsAllowedModeCharacter(candidate))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsAllowedModeCharacter(char candidate)
        {
            return candidate switch
            {
                'r' => true,
                'a' => true,
                'w' => true,
                'b' => true,
                't' => true,
                '+' => true,
                _ => false,
            };
        }

        private static LuaValue CreateIoOpenFailure(Exception exception, string filename)
        {
            return LuaValue.NewTuple(
                LuaValue.Nil,
                LuaValue.NewString(IoExceptionToLuaMessage(exception, filename))
            );
        }

        private static bool IsRecoverableIoOpenException(Exception exception)
        {
            if (exception is null)
            {
                return false;
            }

            return exception
                is IOException
                    or UnauthorizedAccessException
                    or SecurityException
                    or NotSupportedException
                    or InvalidOperationException
                    or ArgumentException
                    or ScriptRuntimeException;
        }
    }
}
