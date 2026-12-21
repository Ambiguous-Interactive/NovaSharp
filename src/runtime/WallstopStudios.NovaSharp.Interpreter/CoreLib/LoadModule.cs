namespace WallstopStudios.NovaSharp.Interpreter.CoreLib
{
    using System.IO;
    using System.Runtime.CompilerServices;
    using global::NovaSharp;
    using Cysharp.Text;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib.IO;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;
    using WallstopStudios.NovaSharp.Interpreter.Interop;
    using WallstopStudios.NovaSharp.Interpreter.Interop.Attributes;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Interpreter.Sandboxing;

    /// <summary>
    /// Implements Lua's core loading APIs (load, loadfile, dofile, require) per Lua 5.4 §4.6 so
    /// NovaSharp scripts can compile chunks from strings, files, and reader callbacks.
    /// </summary>
    [NovaSharpModule]
    internal static class LoadModule
    {
        private const string RegistryLoadedTableKey = "_LOADED";
        private const string RegistryPreloadTableKey = "_PRELOAD";
        private const string PreloadLoaderData = ":preload:";

        // Lua 5.1 stores a non-indexable sentinel while a loader is running so a recursive
        // require reports the module loop instead of growing the C stack. Cache one per script
        // outside Lua-visible state so scripts cannot replace it through debug.getregistry().
        // The outer script call consumes one synchronous entry, so the reachable require chain
        // is one shorter than the shared synchronous re-entry ceiling.
        private const int MaxRequireDepth = Processor.MaxSynchronousEntryDepth - 1;

        private static readonly IUserDataDescriptor RequireSentinelDescriptor =
            new OpaqueUserDataDescriptor("require sentinel", typeof(object));
        private static readonly ConditionalWeakTable<Script, RequireState> RequireStates = new();

        private sealed class RequireState
        {
            internal RequireState(LuaValue sentinel)
            {
                Sentinel = sentinel;
            }

            internal LuaValue Sentinel { get; }

            internal int Depth { get; set; }
        }

        private sealed class RequireBinding
        {
            internal RequireBinding(
                Table packageTable,
                bool isPrimaryGlobals,
                bool hasRegistryPreload
            )
            {
                PackageTable = packageTable;
                IsPrimaryGlobals = isPrimaryGlobals;
                HasRegistryPreload = hasRegistryPreload;
            }

            internal Table PackageTable { get; }

            internal bool IsPrimaryGlobals { get; }

            internal bool HasRegistryPreload { get; }

            internal LuaValue Invoke(
                ScriptExecutionContext executionContext,
                in CallbackArgumentsView args
            )
            {
                executionContext = ModuleArgumentValidation.RequireExecutionContext(
                    executionContext,
                    nameof(executionContext)
                );
                Script script = executionContext.Script;
                LuaValue moduleName = args.AsType(
                    executionContext,
                    0,
                    "require",
                    DataType.String,
                    false
                );
                RequireState requireState = GetRequireState(script);
                if (requireState.Depth >= MaxRequireDepth)
                {
                    throw ScriptRuntimeException.CStackOverflow();
                }

                requireState.Depth++;
                try
                {
                    return RequireCore(executionContext, script, moduleName, requireState, this);
                }
                finally
                {
                    requireState.Depth--;
                }
            }
        }

        /// <summary>
        /// Initializes the `package` table with platform-specific defaults (`package.config`) plus the
        /// registry-backed `loaded` and `preload` tables so the Lua loader pipeline matches reference Lua.
        /// </summary>
        /// <param name="globalTable">Lua global table exposed to scripts.</param>
        /// <param name="ioTable">IO table used by the bootstrapper (validated for completeness).</param>
        public static void NovaSharpInit(Table globalTable, Table ioTable)
        {
            globalTable = ModuleArgumentValidation.RequireTable(globalTable, nameof(globalTable));
            ioTable = ModuleArgumentValidation.RequireTable(ioTable, nameof(ioTable));

            LuaValue package = globalTable.Get("package");

            if (package.IsNil)
            {
                package = LuaValue.NewTable(globalTable.OwnerScript);
                globalTable["package"] = package;
            }
            else if (package.Type != DataType.Table)
            {
                throw new InternalErrorException(
                    "'package' global variable was found and it is not a table"
                );
            }

#if PCL || ENABLE_DOTNET || NETFX_CORE
            string cfg = "\\\n;\n?\n!\n-\n";
#else
            string cfg = System.IO.Path.DirectorySeparatorChar + "\n;\n?\n!\n-\n";
#endif

            package.Table.Set("config", LuaValue.NewString(cfg));

            Script ownerScript = globalTable.OwnerScript;
            Table primaryGlobals = ownerScript?.Globals;
            bool isPrimaryGlobals =
                ownerScript != null
                && (primaryGlobals == null || ReferenceEquals(globalTable, primaryGlobals));
            Table registry = isPrimaryGlobals ? ownerScript.Registry : null;
            LuaValue loaded = registry?.RawGet(RegistryLoadedTableKey) ?? LuaValue.Nil;

            if (loaded.Type != DataType.Table)
            {
                loaded = package.Table.RawGet("loaded");
                if (loaded.Type != DataType.Table)
                {
                    loaded = LuaValue.NewTable(ownerScript);
                }

                registry?.Set(RegistryLoadedTableKey, loaded);
            }

            package.Table.Set("loaded", loaded);

            LuaCompatibilityVersion configuredVersion =
                ownerScript != null
                    ? ownerScript.CompatibilityVersion
                    : LuaCompatibilityVersion.Latest;
            LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(configuredVersion);
            bool exposesRegistryPreload =
                registry != null && version >= LuaCompatibilityVersion.Lua52;
            LuaValue preload = exposesRegistryPreload
                ? registry.RawGet(RegistryPreloadTableKey)
                : LuaValue.Nil;

            if (preload.Type != DataType.Table)
            {
                preload = package.Table.RawGet("preload");
                if (preload.Type != DataType.Table)
                {
                    preload = LuaValue.NewTable(ownerScript);
                }

                if (exposesRegistryPreload)
                {
                    registry.Set(RegistryPreloadTableKey, preload);
                }
            }

            package.Table.Set("preload", preload);
        }

        /// <summary>
        /// Binds the <c>require</c> callback registered for <paramref name="globalTable"/> to that
        /// table's package state, preserving per-registration bindings when load methods are re-registered.
        /// </summary>
        /// <param name="globalTable">Global table whose load methods were just registered.</param>
        internal static void BindRequire(Table globalTable)
        {
            globalTable = ModuleArgumentValidation.RequireTable(globalTable, nameof(globalTable));
            Script ownerScript = globalTable.OwnerScript;
            LuaValue package = globalTable.Get("package");
            Table packageTable = package.Type == DataType.Table ? package.Table : null;
            Table primaryGlobals = ownerScript != null ? ownerScript.Globals : null;
            bool isPrimaryGlobals =
                ownerScript != null
                && (primaryGlobals == null || ReferenceEquals(globalTable, primaryGlobals));
            bool hasRegistryPreload =
                isPrimaryGlobals
                && ownerScript != null
                && LuaVersionDefaults.Resolve(ownerScript.CompatibilityVersion)
                    >= LuaCompatibilityVersion.Lua52
                && ownerScript.Registry.RawGet(RegistryPreloadTableKey).Type == DataType.Table;

            RequireBinding binding = new RequireBinding(
                packageTable,
                isPrimaryGlobals,
                hasRegistryPreload
            );
            CallbackFunction callback = CallbackFunction.FromArgumentView(
                ownerScript,
                binding.Invoke,
                "require"
            );
            globalTable.Set("require", LuaValue.NewCallback(callback));
        }

        /// <summary>
        /// Records a host-registered module in the package loaded table and in the registry
        /// loaded table that <c>require</c> reads, matching Lua's <c>luaL_requiref</c> behavior.
        /// </summary>
        internal static void RegisterLoadedModule(
            Table globalTable,
            Table loadedTable,
            string moduleName,
            LuaValue moduleValue
        )
        {
            if (loadedTable == null)
            {
                throw new System.ArgumentNullException(nameof(loadedTable));
            }

            loadedTable.Set(moduleName, moduleValue);

            Script ownerScript = globalTable?.OwnerScript;
            if (ownerScript == null)
            {
                return;
            }

            Table primaryGlobals = ownerScript.Globals;
            if (primaryGlobals != null && !ReferenceEquals(globalTable, primaryGlobals))
            {
                return;
            }

            Table registry = ownerScript.Registry;
            LuaValue registryLoaded = registry.RawGet(RegistryLoadedTableKey);
            if (registryLoaded.Type != DataType.Table)
            {
                registry.Set(RegistryLoadedTableKey, LuaValue.NewTable(loadedTable));
                return;
            }

            if (registryLoaded.Table != loadedTable)
            {
                registryLoaded.Table.Set(moduleName, moduleValue);
            }
        }

        /// <summary>
        /// Checks whether a function is restricted by the script's sandbox settings.
        /// Throws <see cref="SandboxViolationException"/> if access is denied.
        /// </summary>
        /// <param name="script">Script whose sandbox settings should be checked.</param>
        /// <param name="functionName">The function name to check.</param>
        private static void CheckFunctionAccess(Script script, string functionName)
        {
            if (script == null)
            {
                return;
            }

            SandboxOptions sandbox = script.Options.Sandbox;
            if (sandbox == null || !sandbox.IsFunctionRestricted(functionName))
            {
                return;
            }

            System.Func<Script, string, bool> callback = sandbox.OnFunctionAccessDenied;
            script.ReleaseDeferredValueStackSlots();
            if (callback == null || !callback(script, functionName))
            {
                throw new SandboxViolationException(
                    SandboxViolationType.FunctionAccessDenied,
                    functionName
                );
            }
        }

        /// <summary>
        /// Checks whether a module is restricted by the script's sandbox settings.
        /// Throws <see cref="SandboxViolationException"/> if access is denied.
        /// </summary>
        /// <param name="script">Script whose sandbox settings should be checked.</param>
        /// <param name="moduleName">The module name to check.</param>
        private static void CheckModuleAccess(Script script, string moduleName)
        {
            if (script == null)
            {
                return;
            }

            SandboxOptions sandbox = script.Options.Sandbox;
            if (sandbox == null || !sandbox.IsModuleRestricted(moduleName))
            {
                return;
            }

            System.Func<Script, string, bool> callback = sandbox.OnModuleAccessDenied;
            script.ReleaseDeferredValueStackSlots();
            if (callback == null || !callback(script, moduleName))
            {
                throw new SandboxViolationException(
                    SandboxViolationType.ModuleAccessDenied,
                    moduleName
                );
            }
        }

        // load (ld [, source [, mode [, env]]])
        // ----------------------------------------------------------------
        // Loads a chunk.
        //
        // If ld is a string, the chunk is this string.
        //
        // If there are no syntactic errors, returns the compiled chunk as a function;
        // otherwise, returns nil plus the error message.
        //
        // source is used as the source of the chunk for error messages and debug
        // information (see §4.9). When absent, it defaults to ld, if ld is a string,
        // or to "=(load)" otherwise.
        //
        // The string mode is ignored, and assumed to be "t";
        /// <summary>
        /// Lua `load` implementation that compiles a chunk from a string or reader function and
        /// returns the resulting function or an error tuple.
        /// </summary>
        /// <remarks>
        /// <para>
        /// In Lua 5.1, <c>load</c> only accepts a reader function. Strings must be loaded via
        /// <c>loadstring</c>. In Lua 5.2+, <c>load</c> accepts both strings and functions,
        /// and <c>loadstring</c> was removed.
        /// </para>
        /// </remarks>
        /// <param name="executionContext">Current script execution context.</param>
        /// <param name="args">
        /// Callback arguments following the Lua signature (<c>ld, source, mode, env</c>).
        /// </param>
        /// <returns>
        /// A <see cref="LuaValue"/> representing the compiled chunk or <c>(nil, errorMessage)</c> on
        /// failure.
        /// </returns>
        [NovaSharpModuleMethod(Name = "load")]
        public static LuaValue Load(ScriptExecutionContext executionContext, CallbackArguments args)
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            args = ModuleArgumentValidation.RequireArguments(args, nameof(args));

            CheckFunctionAccess(executionContext.Script, "load");

            // In Lua 5.1, load() only accepts functions, not strings (use loadstring for strings)
            // In Lua 5.2+, load() accepts both strings and functions
            LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                executionContext.Script.CompatibilityVersion
            );
            bool allowStrings = version >= LuaCompatibilityVersion.Lua52;

            return LoadCore(executionContext, args, null, allowStrings);
        }

        // loadsafe (ld [, source [, mode [, env]]])
        // ----------------------------------------------------------------
        // Same as load, except that "env" defaults to the current environment of the function
        // calling load, instead of the actual global environment.
        /// <summary>
        /// Variant of <see cref="Load"/> that defaults the environment parameter to the caller's
        /// current environment, mirroring Lua's <c>load</c> helper pattern.
        /// </summary>
        /// <param name="executionContext">Current script execution context.</param>
        /// <param name="args">Arguments matching the Lua <c>load</c> signature.</param>
        /// <returns>Compiled chunk or <c>(nil, errorMessage)</c> tuple.</returns>
        [NovaSharpModuleMethod(Name = "loadsafe")]
        public static LuaValue LoadSafe(
            ScriptExecutionContext executionContext,
            CallbackArguments args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            args = ModuleArgumentValidation.RequireArguments(args, nameof(args));

            // In Lua 5.1, load() only accepts functions, not strings (use loadstring for strings)
            // In Lua 5.2+, load() accepts both strings and functions
            LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                executionContext.Script.CompatibilityVersion
            );
            bool allowStrings = version >= LuaCompatibilityVersion.Lua52;

            return LoadCore(
                executionContext,
                args,
                GetSafeDefaultEnv(executionContext),
                allowStrings
            );
        }

        /// <summary>
        /// Shared loader implementation used by both `load` and `loadsafe`.
        /// </summary>
        /// <param name="executionContext">Current script execution context.</param>
        /// <param name="args">Loader arguments.</param>
        /// <param name="defaultEnv">Optional default environment when callers omit `env`.</param>
        /// <param name="allowStrings">Whether to accept strings as chunk sources (false for Lua 5.1 load).</param>
        /// <returns>Compiled chunk or <c>(nil, errorMessage)</c>.</returns>
        public static LuaValue LoadCore(
            ScriptExecutionContext executionContext,
            CallbackArguments args,
            Table defaultEnv,
            bool allowStrings = true
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            args = ModuleArgumentValidation.RequireArguments(args, nameof(args));

            try
            {
                Script s = executionContext.Script;
                LuaValue ld = args[0];
                string script = string.Empty;
                LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                    s.CompatibilityVersion
                );

                if (ld.Type == DataType.Function)
                {
                    string firstFragment = null;
                    bool hasFirstFragment = false;
                    bool hasBuilder = false;
                    Utf16ValueStringBuilder scriptBuilder = default;

                    try
                    {
                        while (true)
                        {
                            LuaValue ret = executionContext.Script.CallLibraryValues(ld).ToScalar();
                            if (ret.Type == DataType.String)
                            {
                                string fragment = ret.String;
                                if (
                                    fragment.Length == 0
                                    && version >= LuaCompatibilityVersion.Lua52
                                )
                                {
                                    break;
                                }

                                if (!hasFirstFragment)
                                {
                                    firstFragment = fragment;
                                    hasFirstFragment = true;
                                }
                                else
                                {
                                    if (!hasBuilder)
                                    {
                                        scriptBuilder = ZStringBuilder.Create();
                                        scriptBuilder.Append(firstFragment);
                                        hasBuilder = true;
                                    }

                                    scriptBuilder.Append(fragment);
                                }

                                continue;
                            }

                            if (ret.IsNil)
                            {
                                break;
                            }

                            return LuaValue.NewTuple(
                                LuaValue.Nil,
                                LuaValue.NewString("reader function must return a string")
                            );
                        }

                        script = hasBuilder
                            ? scriptBuilder.ToString()
                            : firstFragment ?? string.Empty;
                    }
                    finally
                    {
                        if (hasBuilder)
                        {
                            scriptBuilder.Dispose();
                        }
                    }
                }
                else if (ld.Type == DataType.String)
                {
                    if (!allowStrings)
                    {
                        // Lua 5.1's load() only accepts functions, not strings
                        // Use loadstring() for strings in Lua 5.1
                        args.AsType(0, "load", DataType.Function, false);
                    }
                    script = ld.String;
                }
                else if (ld.Type == DataType.Number && allowStrings)
                {
                    // Lua 5.2+: load() accepts numbers and converts them to strings
                    // Reference Lua behavior: load(123) tries to parse "123" as Lua code
                    script = ld.CastToString();
                }
                else
                {
                    args.AsType(0, "load", DataType.Function, false);
                }

                LuaValue source = args.AsType(executionContext, 1, "load", DataType.String, true);
                LuaValue env = args.AsType(3, "load", DataType.Table, true);

                LuaValue fn = s.LoadString(
                    script,
                    !env.IsNil ? env.Table : defaultEnv,
                    !source.IsNil ? source.String : "=(load)"
                );

                return fn;
            }
            catch (SyntaxErrorException ex)
            {
                return LuaValue.NewTuple(
                    LuaValue.Nil,
                    LuaValue.NewString(GetSyntaxErrorMessage(ex))
                );
            }
        }

        // loadstring (string [, chunkname])
        // ----------------------------------------------------------------
        // Lua 5.1 only: Loads a chunk from a string. In Lua 5.2+, this functionality was
        // merged into load() and loadstring was removed.
        //
        // If there are no syntactic errors, returns the compiled chunk as a function;
        // otherwise, returns nil plus the error message.
        //
        // chunkname is used as the name of the chunk for error messages and debug
        // information. When absent, it defaults to "=(loadstring)".
        /// <summary>
        /// Lua 5.1's <c>loadstring</c> implementation that compiles a chunk from a string and
        /// returns the resulting function or an error tuple.
        /// </summary>
        /// <remarks>
        /// <para>
        /// This function is available in Lua 5.1 and deprecated (but still present) in Lua 5.2.
        /// In Lua 5.3+, it was removed entirely - use <c>load</c> instead,
        /// which accepts both strings and reader functions.
        /// </para>
        /// </remarks>
        /// <param name="executionContext">Current script execution context.</param>
        /// <param name="args">
        /// Callback arguments following the Lua 5.1 signature (<c>string, chunkname</c>).
        /// </param>
        /// <returns>
        /// A <see cref="LuaValue"/> representing the compiled chunk or <c>(nil, errorMessage)</c> on
        /// failure.
        /// </returns>
        [LuaCompatibility(LuaCompatibilityVersion.Lua51, LuaCompatibilityVersion.Lua52)]
        [NovaSharpModuleMethod(Name = "loadstring")]
        public static LuaValue LoadString(
            ScriptExecutionContext executionContext,
            CallbackArguments args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            args = ModuleArgumentValidation.RequireArguments(args, nameof(args));

            CheckFunctionAccess(executionContext.Script, "loadstring");

            try
            {
                Script s = executionContext.Script;
                LuaValue stringArg = args.AsType(
                    executionContext,
                    0,
                    "loadstring",
                    DataType.String,
                    false
                );
                LuaValue chunkname = args.AsType(
                    executionContext,
                    1,
                    "loadstring",
                    DataType.String,
                    true
                );

                LuaValue fn = s.LoadString(
                    stringArg.String,
                    null,
                    !chunkname.IsNil ? chunkname.String : "=(loadstring)"
                );

                return fn;
            }
            catch (SyntaxErrorException ex)
            {
                return LuaValue.NewTuple(
                    LuaValue.Nil,
                    LuaValue.NewString(GetSyntaxErrorMessage(ex))
                );
            }
        }

        // loadfile ([filename [, mode [, env]]])
        // ----------------------------------------------------------------
        // Similar to load, but gets the chunk from file filename or from the standard input,
        // if no file name is given. INCOMPAT: stdin not supported, mode ignored
        /// <summary>
        /// Compiles and returns a chunk loaded from the specified file path (Lua `loadfile`).
        /// </summary>
        /// <param name="executionContext">Current script execution context.</param>
        /// <param name="args">Arguments (<c>filename, mode, env</c>).</param>
        /// <returns>Compiled chunk or <c>(nil, errorMessage)</c>.</returns>
        [NovaSharpModuleMethod(Name = "loadfile")]
        public static LuaValue LoadFile(
            ScriptExecutionContext executionContext,
            CallbackArguments args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            args = ModuleArgumentValidation.RequireArguments(args, nameof(args));

            CheckFunctionAccess(executionContext.Script, "loadfile");

            return LoadFileImpl(executionContext, args, null);
        }

        // loadfile ([filename [, mode [, env]]])
        // ----------------------------------------------------------------
        // Same as loadfile, except that "env" defaults to the current environment of the function
        // calling load, instead of the actual global environment.
        /// <summary>
        /// Variant of <see cref="LoadFile"/> that defaults the environment to the caller's current
        /// environment when not explicitly provided.
        /// </summary>
        /// <param name="executionContext">Current script execution context.</param>
        /// <param name="args">Arguments (<c>filename, mode, env</c>).</param>
        /// <returns>Compiled chunk or <c>(nil, errorMessage)</c>.</returns>
        [NovaSharpModuleMethod(Name = "loadfilesafe")]
        public static LuaValue LoadFileSafe(
            ScriptExecutionContext executionContext,
            CallbackArguments args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            args = ModuleArgumentValidation.RequireArguments(args, nameof(args));

            return LoadFileImpl(executionContext, args, GetSafeDefaultEnv(executionContext));
        }

        /// <summary>
        /// Shared implementation for `loadfile` and `loadfilesafe`.
        /// </summary>
        /// <param name="executionContext">Current script execution context.</param>
        /// <param name="args">Caller-supplied arguments.</param>
        /// <param name="defaultEnv">Optional environment to use when callers omit one.</param>
        /// <returns>Compiled chunk or <c>(nil, errorMessage)</c>.</returns>
        private static LuaValue LoadFileImpl(
            ScriptExecutionContext executionContext,
            CallbackArguments args,
            Table defaultEnv
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            args = ModuleArgumentValidation.RequireArguments(args, nameof(args));

            try
            {
                Script s = executionContext.Script;
                LuaValue env = args.AsType(2, "loadfile", DataType.Table, true);
                Table resolvedEnv = env.IsNil ? defaultEnv : env.Table;

                if (args.Count == 0 || args[0].IsNil)
                {
                    return LoadFromStandardInput(s, resolvedEnv);
                }

                LuaValue filename = args.AsType(
                    executionContext,
                    0,
                    "loadfile",
                    DataType.String,
                    false
                );
                LuaValue fn = s.LoadFile(filename.String, resolvedEnv);

                return fn;
            }
            catch (SyntaxErrorException ex)
            {
                return LuaValue.NewTuple(
                    LuaValue.Nil,
                    LuaValue.NewString(GetSyntaxErrorMessage(ex))
                );
            }
            catch (System.IO.FileNotFoundException ex)
            {
                // Per Lua spec: loadfile returns (nil, error_message) when file cannot be opened
                string errorMessage;
                if (ex.FileName != null)
                {
                    using Utf16ValueStringBuilder sb = ZStringBuilder.Create();
                    sb.Append("cannot open ");
                    sb.Append(ex.FileName);
                    sb.Append(": No such file or directory");
                    errorMessage = sb.ToString();
                }
                else
                {
                    errorMessage = ex.Message;
                }
                return LuaValue.NewTuple(LuaValue.Nil, LuaValue.NewString(errorMessage));
            }
            catch (System.IO.IOException ex)
            {
                // Per Lua spec: loadfile returns (nil, error_message) for IO errors
                return LuaValue.NewTuple(LuaValue.Nil, LuaValue.NewString(ex.Message));
            }
            catch (System.UnauthorizedAccessException ex)
            {
                // Per Lua spec: loadfile returns (nil, error_message) for permission errors
                return LuaValue.NewTuple(LuaValue.Nil, LuaValue.NewString(ex.Message));
            }
        }

        /// <summary>
        /// Extracts a human-friendly syntax error message from the provided exception.
        /// </summary>
        /// <param name="ex">Syntax exception thrown during compilation.</param>
        /// <returns>Decorated error message suitable for returning to Lua.</returns>
        internal static string GetSyntaxErrorMessage(SyntaxErrorException ex)
        {
            if (ex == null)
            {
                return string.Empty;
            }

            return ex.LuaDecoratedMessage ?? ex.Message;
        }

        /// <summary>
        /// Returns the caller's current environment table, throwing if it cannot be determined.
        /// </summary>
        /// <param name="executionContext">Current script execution context.</param>
        /// <returns>The active global environment.</returns>
        private static Table GetSafeDefaultEnv(ScriptExecutionContext executionContext)
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );

            Table env = executionContext.CurrentGlobalEnv;

            if (env == null)
            {
                throw new ScriptRuntimeException("current environment cannot be backtracked.");
            }

            return env;
        }

        //dofile ([filename])
        //--------------------------------------------------------------------------------------------------------------
        //Opens the named file and executes its contents as a Lua chunk. When called without arguments,
        //dofile executes the contents of the standard input (stdin). Returns all values returned by the chunk.
        //In case of errors, dofile propagates the error to its caller (that is, dofile does not run in protected mode).
        /// <summary>
        /// Executes a Lua chunk loaded from disk immediately (Lua `dofile`).
        /// </summary>
        /// <param name="executionContext">Current script execution context.</param>
        /// <param name="args">Arguments where index 0 is the file name.</param>
        /// <returns>Tail-call request that executes the loaded chunk.</returns>
        /// <exception cref="ScriptRuntimeException">Propagates syntax errors to the caller.</exception>
        [NovaSharpModuleMethod(Name = "dofile")]
        public static LuaValue DoFile(
            ScriptExecutionContext executionContext,
            CallbackArguments args
        )
        {
            executionContext = ModuleArgumentValidation.RequireExecutionContext(
                executionContext,
                nameof(executionContext)
            );
            args = ModuleArgumentValidation.RequireArguments(args, nameof(args));

            CheckFunctionAccess(executionContext.Script, "dofile");

            try
            {
                Script script = executionContext.Script;
                if (args.Count == 0 || args[0].IsNil)
                {
                    LuaValue stdinChunk = LoadFromStandardInput(script, null);
                    return LuaValue.NewTailCallReq(stdinChunk);
                }

                LuaValue fileArgument = args.AsType(
                    executionContext,
                    0,
                    "dofile",
                    DataType.String,
                    false
                );
                LuaValue fn = script.LoadFile(fileArgument.String);
                return LuaValue.NewTailCallReq(fn); // tail call to dofile
            }
            catch (SyntaxErrorException ex)
            {
                throw new ScriptRuntimeException(ex);
            }
            catch (System.IO.FileNotFoundException ex)
            {
                // Per Lua spec: dofile propagates errors - convert .NET exception to Lua error
                string errorMessage;
                if (ex.FileName != null)
                {
                    using Utf16ValueStringBuilder sb = ZStringBuilder.Create();
                    sb.Append("cannot open ");
                    sb.Append(ex.FileName);
                    sb.Append(": No such file or directory");
                    errorMessage = sb.ToString();
                }
                else
                {
                    errorMessage = ex.Message;
                }
                throw new ScriptRuntimeException(errorMessage);
            }
            catch (System.IO.IOException ex)
            {
                // Per Lua spec: dofile propagates errors - convert .NET exception to Lua error
                throw new ScriptRuntimeException(ex.Message);
            }
            catch (System.UnauthorizedAccessException ex)
            {
                // Per Lua spec: dofile propagates errors - convert .NET exception to Lua error
                throw new ScriptRuntimeException(ex.Message);
            }
        }

        //require (modname)
        //----------------------------------------------------------------------------------------------------------------
        //Loads the given module. Require reads the registry _LOADED table (the same table exposed
        //as package.loaded by NovaSharpInit) and returns a truthy cached entry. Otherwise it resolves
        //the module through the script loader, calls the returned chunk with the module name, and
        //stores the first result in _LOADED. Lua 5.1 keeps its load sentinel; 5.2+ substitute true
        //when the loader leaves the entry nil.
        /// <summary>
        /// Implements Lua's native <c>require</c>: resolves the loader through the script loader,
        /// invokes it with the module name, and caches the result in the registry loaded table.
        /// </summary>
        /// <param name="executionContext">Current script execution context.</param>
        /// <param name="args">Arguments where index 0 is the module name.</param>
        /// <returns>The cached or newly loaded module value.</returns>
        private static LuaValue RequireCore(
            ScriptExecutionContext executionContext,
            Script script,
            LuaValue moduleName,
            RequireState requireState,
            RequireBinding binding
        )
        {
            LuaCompatibilityVersion version = LuaVersionDefaults.Resolve(
                script.CompatibilityVersion
            );
            bool usesSentinel = version == LuaCompatibilityVersion.Lua51;
            bool passesLoaderData = version >= LuaCompatibilityVersion.Lua52;
            bool returnsLoaderData = version >= LuaCompatibilityVersion.Lua54;
            LuaValue sentinel = usesSentinel ? requireState.Sentinel : LuaValue.Nil;
            Processor processor = executionContext.NativeInstructionBudgetProcessor;

            Table environment = executionContext.CurrentGlobalEnv;
            bool useEnvironmentLoaded = false;
            LuaValue loaded = LuaValue.Nil;
            if (environment != null && !ReferenceEquals(environment, script.Globals))
            {
                LuaValue package = environment.Get("package");
                if (package.Type == DataType.Table)
                {
                    LuaValue environmentLoaded = package.Table.Get("loaded");
                    if (environmentLoaded.Type == DataType.Table)
                    {
                        loaded = environmentLoaded;
                        useEnvironmentLoaded = true;
                    }
                }
            }

            if (!useEnvironmentLoaded)
            {
                loaded = TableIndexAccess.GetStrict(
                    executionContext,
                    processor,
                    LuaValue.NewTable(script.Registry),
                    LuaValue.NewString(RegistryLoadedTableKey)
                );
            }

            LuaValue cached = TableIndexAccess.GetStrict(
                executionContext,
                processor,
                loaded,
                moduleName
            );
            if (cached.CastToBool())
            {
                if (usesSentinel && IsRequireSentinel(cached, sentinel))
                {
                    throw new ScriptRuntimeException(
                        "loop or previous error loading module '{0}'",
                        moduleName.String
                    );
                }

                return cached;
            }

            CheckModuleAccess(script, moduleName.String);

            LuaValue preloadLoader = GetPreloadLoader(
                executionContext,
                script,
                processor,
                version,
                binding,
                moduleName
            );
            LuaValue loader;
            LuaValue loaderData;
            if (preloadLoader.Type is DataType.Function or DataType.ClrFunction)
            {
                loader = preloadLoader;
                if (version == LuaCompatibilityVersion.Lua51)
                {
                    loaderData = LuaValue.Void;
                }
                else if (version >= LuaCompatibilityVersion.Lua54)
                {
                    loaderData = LuaValue.NewString(PreloadLoaderData);
                }
                else
                {
                    loaderData = LuaValue.Nil;
                }
            }
            else
            {
                string preloadSearcherMessage = GetPreloadSearcherMessage(version, preloadLoader);
                loader = script.RequireModuleWithData(
                    moduleName.String,
                    useEnvironmentLoaded ? environment : null,
                    out string resolvedFilename,
                    preloadSearcherMessage
                );
                loaderData = passesLoaderData
                    ? (
                        resolvedFilename != null
                            ? LuaValue.NewString(resolvedFilename)
                            : LuaValue.Nil
                    )
                    : LuaValue.Void;
            }

            if (usesSentinel)
            {
                TableIndexAccess.SetStrict(
                    executionContext,
                    processor,
                    loaded,
                    moduleName,
                    sentinel
                );
            }

            // Library-callback invocation keeps module work inside the caller's sandbox
            // instruction budget and prevents explicit yields across the C-call boundary.
            // Host AutoYieldCounter slicing intentionally does not apply to this nested module
            // body, matching the reference require call boundary.
            LuaValue result = script.CallLibraryCallback(loader, moduleName, loaderData).ToScalar();
            if (!result.IsNil)
            {
                TableIndexAccess.SetStrict(executionContext, processor, loaded, moduleName, result);
            }

            LuaValue loadedResult = TableIndexAccess.GetStrict(
                executionContext,
                processor,
                loaded,
                moduleName
            );
            if (usesSentinel)
            {
                if (IsRequireSentinel(loadedResult, sentinel))
                {
                    loadedResult = LuaValue.True;
                    TableIndexAccess.SetStrict(
                        executionContext,
                        processor,
                        loaded,
                        moduleName,
                        loadedResult
                    );
                }
            }
            else if (loadedResult.IsNil)
            {
                loadedResult = LuaValue.True;
                TableIndexAccess.SetStrict(
                    executionContext,
                    processor,
                    loaded,
                    moduleName,
                    loadedResult
                );
            }

            return returnsLoaderData
                ? LuaValue.NewTupleNested(loadedResult, loaderData)
                : loadedResult;
        }

        private static LuaValue GetPreloadLoader(
            ScriptExecutionContext executionContext,
            Script script,
            Processor processor,
            LuaCompatibilityVersion version,
            RequireBinding binding,
            LuaValue moduleName
        )
        {
            LuaValue preloadTable;
            if (
                version >= LuaCompatibilityVersion.Lua52
                && binding != null
                && binding.IsPrimaryGlobals
                && binding.HasRegistryPreload
            )
            {
                preloadTable = TableIndexAccess.GetStrict(
                    executionContext,
                    processor,
                    LuaValue.NewTable(script.Registry),
                    LuaValue.NewString(RegistryPreloadTableKey)
                );
            }
            else
            {
                Table packageTable = binding != null ? binding.PackageTable : null;
                if (packageTable == null)
                {
                    LuaValue package = script.Globals.Get("package");
                    if (package.Type == DataType.Table)
                    {
                        packageTable = package.Table;
                    }
                }

                if (packageTable == null)
                {
                    return LuaValue.Nil;
                }

                preloadTable = TableIndexAccess.GetStrict(
                    executionContext,
                    processor,
                    LuaValue.NewTable(packageTable),
                    LuaValue.NewString("preload")
                );
                if (preloadTable.Type != DataType.Table)
                {
                    throw new ScriptRuntimeException("'package.preload' must be a table");
                }
            }

            return TableIndexAccess.GetStrict(
                executionContext,
                processor,
                preloadTable,
                moduleName
            );
        }

        private static string GetPreloadSearcherMessage(
            LuaCompatibilityVersion version,
            LuaValue preloadLoader
        )
        {
            if (preloadLoader.IsNil)
            {
                return null;
            }

            if (preloadLoader.Type != DataType.String && preloadLoader.Type != DataType.Number)
            {
                return string.Empty;
            }

            string message = preloadLoader.ToPrintString(version);
            return version >= LuaCompatibilityVersion.Lua54 ? "\n\t" + message : message;
        }

        private static RequireState GetRequireState(Script script)
        {
            return RequireStates.GetValue(script, CreateRequireState);
        }

        private static RequireState CreateRequireState(Script script)
        {
            LuaValue sentinel = UserData.Create(script, new object(), RequireSentinelDescriptor);
            return new RequireState(sentinel);
        }

        private static bool IsRequireSentinel(LuaValue value, LuaValue sentinel)
        {
            return value.HasSameReferenceIdentity(sentinel);
        }

        private static LuaValue LoadFromStandardInput(Script script, Table globalContext)
        {
            Stream stdin = script.Options.Stdin;

            if (stdin == null)
            {
                try
                {
                    stdin = Script.GlobalOptions.Platform.GetStandardStream(
                        Platforms.StandardFileType.StdIn
                    );
                }
                catch (System.NotImplementedException)
                {
                    // Limited platforms reject platform stdio; report the missing stream as a
                    // catchable Lua error instead of leaking the accessor's .NET exception.
                    stdin = null;
                }
            }

            if (stdin == null)
            {
                throw new ScriptRuntimeException("stdin stream is not available.");
            }

            StreamFileUserDataBase bufferedInput = IoModule.GetStandardInputFile(script);
            bool synchronizeInput = false;
            if (bufferedInput != null)
            {
                Stream bufferedStream = bufferedInput.TryTakeBufferedInputAsStream();
                if (bufferedStream != null)
                {
                    stdin = bufferedStream;
                    synchronizeInput = true;
                }
                else if (bufferedInput.TryAlignBufferedInput())
                {
                    stdin = bufferedInput.UnderlyingStream ?? stdin;
                    synchronizeInput = true;
                }
                else if (bufferedInput.HasBufferedInput)
                {
                    // Fallback for a non-seekable handle created with an eager reader rather than
                    // the deferred standard-stream wrapper.
                    return script.LoadString(
                        bufferedInput.ReadRemainingText(),
                        globalContext,
                        "stdin"
                    );
                }
                else
                {
                    stdin = bufferedInput.UnderlyingStream ?? stdin;
                }
            }

            try
            {
                return script.LoadStream(stdin, globalContext, "stdin");
            }
            finally
            {
                if (synchronizeInput)
                {
                    bufferedInput.SynchronizeInputPosition();
                }
            }
        }
    }
}
