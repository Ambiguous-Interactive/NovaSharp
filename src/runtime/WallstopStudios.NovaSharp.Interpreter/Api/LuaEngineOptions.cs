namespace NovaSharp
{
    using System;
    using System.IO;
    using WallstopStudios.NovaSharp.Interpreter.Modules;

    /// <summary>
    /// Options used to create a <see cref="LuaEngine"/>.
    /// </summary>
    public sealed class LuaEngineOptions
    {
        /// <summary>
        /// Initializes a default options instance.
        /// </summary>
        public LuaEngineOptions()
        {
            Version = LuaVersion.Latest;
            Modules = (LuaCoreModules)CoreModulePresets.Default;
            Sandbox = LuaSandboxOptions.Unrestricted;
            EnableScriptCaching = true;
            ScriptCacheMaxEntries = 64;
        }

        /// <summary>
        /// Initializes an options instance by copying an existing instance.
        /// </summary>
        public LuaEngineOptions(LuaEngineOptions defaults)
        {
            if (defaults == null)
            {
                throw new ArgumentNullException(nameof(defaults));
            }

            Version = defaults.Version;
            Modules = defaults.Modules;
            Sandbox = defaults.Sandbox == null ? null : new LuaSandboxOptions(defaults.Sandbox);
            Loader = defaults.Loader;
            Time = defaults.Time;
            Random = defaults.Random;
            Print = defaults.Print;
            StandardInput = defaults.StandardInput;
            StandardOutput = defaults.StandardOutput;
            StandardError = defaults.StandardError;
            EnableScriptCaching = defaults.EnableScriptCaching;
            ScriptCacheMaxEntries = defaults.ScriptCacheMaxEntries;
        }

        /// <summary>
        /// Gets a new default options instance.
        /// </summary>
        public static LuaEngineOptions Default => new LuaEngineOptions();

        /// <summary>
        /// Gets a restrictive sandbox preset suitable as a starting point for untrusted scripts.
        /// </summary>
        public static LuaEngineOptions HardSandbox =>
            new LuaEngineOptions
            {
                Modules = (LuaCoreModules)CoreModulePresets.HardSandbox,
                Sandbox = LuaSandboxOptions.CreateRestrictive(),
            };

        /// <summary>
        /// Gets or sets the Lua compatibility version.
        /// </summary>
        public LuaVersion Version { get; set; }

        /// <summary>
        /// Gets or sets the core modules registered in the global table.
        /// </summary>
        public LuaCoreModules Modules { get; set; }

        /// <summary>
        /// Gets or sets the sandbox options.
        /// </summary>
        public LuaSandboxOptions Sandbox { get; set; }

        /// <summary>
        /// Gets or sets the script loader.
        /// </summary>
        public ILuaScriptLoader Loader { get; set; }

        /// <summary>
        /// Gets or sets the time provider.
        /// </summary>
        public ILuaTimeProvider Time { get; set; }

        /// <summary>
        /// Gets or sets the random number provider.
        /// </summary>
        public ILuaRandomProvider Random { get; set; }

        /// <summary>
        /// Gets or sets the print handler used by Lua print/debug output.
        /// </summary>
        /// <remarks>
        /// <see langword="null"/> writes <c>print</c> lines to <see cref="StandardOutput"/> when it
        /// is set, otherwise to the platform's default print output.
        /// </remarks>
        public Action<string> Print { get; set; }

        /// <summary>
        /// Gets or sets the stream that Lua reads as standard input (<c>io.stdin</c>,
        /// <c>io.read</c>, <c>debug.debug</c>, and <c>loadfile</c> or <c>dofile</c> without a
        /// file name).
        /// </summary>
        /// <remarks>
        /// <see langword="null"/> uses the platform's standard input. A non-null stream must be
        /// readable. The engine reads from the stream but never disposes it. On a limited platform
        /// where another host stream enables stdio-only <c>io</c>, an unsupplied input reads
        /// end-of-file.
        /// </remarks>
        public Stream StandardInput { get; set; }

        /// <summary>
        /// Gets or sets the stream that Lua writes as standard output (<c>io.stdout</c>,
        /// <c>io.write</c>, and <c>print</c> when <see cref="Print"/> is <see langword="null"/>).
        /// </summary>
        /// <remarks>
        /// <see langword="null"/> uses the platform's standard output. A non-null stream must be
        /// writable. <c>print</c> writes through the <c>io.stdout</c> handle, so it stays in order
        /// with writes to <c>io.stdout</c>; in Lua 5.2+ each <c>print</c> line flushes the stream,
        /// as in reference Lua. Text a script buffered with <c>setvbuf</c> is flushed when the
        /// engine is disposed. The engine writes to the stream but never disposes it. On a limited
        /// platform where another host stream enables stdio-only <c>io</c>, an unsupplied output
        /// discards writes.
        /// </remarks>
        public Stream StandardOutput { get; set; }

        /// <summary>
        /// Gets or sets the stream that Lua writes as standard error (<c>io.stderr</c>,
        /// Lua 5.4+ <c>warn</c> output once a script enables it with <c>warn("@on")</c> and no
        /// <c>_WARN</c> handler is set, NovaSharp compatibility diagnostics, and
        /// <c>debug.debug</c> prompt and error output).
        /// </summary>
        /// <remarks>
        /// <see langword="null"/> uses the platform's standard error. A non-null stream must be
        /// writable. The engine writes to the stream but never disposes it. On a limited platform
        /// where another host stream enables stdio-only <c>io</c>, an unsupplied error stream
        /// discards writes.
        /// </remarks>
        public Stream StandardError { get; set; }

        /// <summary>
        /// Gets or sets whether per-engine script compilation caching is enabled.
        /// </summary>
        public bool EnableScriptCaching { get; set; }

        /// <summary>
        /// Gets or sets the maximum number of cached script entries per engine.
        /// </summary>
        public int ScriptCacheMaxEntries { get; set; }
    }
}
