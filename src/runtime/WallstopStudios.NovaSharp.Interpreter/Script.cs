namespace WallstopStudios.NovaSharp.Interpreter
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using System.Threading;
    using global::NovaSharp;
    using CoreLib;
    using Cysharp.Text;
    using Debugging;
    using Diagnostics;
    using Platforms;
    using Tree.Expressions;
    using Tree.FastInterface;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Execution.Scopes;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;
    using WallstopStudios.NovaSharp.Interpreter.Infrastructure;
    using WallstopStudios.NovaSharp.Interpreter.Infrastructure.IO;
    using WallstopStudios.NovaSharp.Interpreter.Loaders;
    using WallstopStudios.NovaSharp.Interpreter.Modules;

    /// <summary>
    /// This class implements a NovaSharp scripting session. Multiple Script objects can coexist in the same program but cannot share
    /// data among themselves unless some mechanism is put in place.
    /// </summary>
    internal class Script : IScriptPrivateResource
    {
        /// <summary>
        /// The version of the NovaSharp engine
        /// </summary>
        public const string VERSION = "2.0.0.0";

        /// <summary>
        /// The default Lua version targeted by NovaSharp.
        /// </summary>
        public const string LuaVersion = "5.4";

        private const OpCodeMetadataType IteratorDispatcherMetadata = (OpCodeMetadataType)(-1);
        private const OpCodeMetadataType HiddenMetamethodDispatcherMetadata = (OpCodeMetadataType)(
            -2
        );
        private static readonly ConditionalWeakTable<Script, Closure> CloseMetamethodDispatchers =
            new();
        private static readonly ConditionalWeakTable<Script, Closure> LibraryCallbackDispatchers =
            new();

        private readonly Processor _mainProcessor;
        private readonly ByteCode _byteCode;
        private readonly List<SourceCode> _sources = new();
        private readonly List<WeakReference<Coroutine>> _coroutinesForMemoryStatistics = new();
        private readonly object _coroutinesForMemoryStatisticsSyncRoot = new();
        private const int CoroutineMemoryStatisticsPruneInterval = 256;
        private int _nextCoroutineMemoryStatisticsPruneCount =
            CoroutineMemoryStatisticsPruneInterval;
        private long _peakEstimatedRetainedBytes;
        private readonly Table _globalTable;
        private IDebugger _debugger;
        private readonly Table[] _typeMetatables = new Table[(int)LuaTypeExtensions.MaxMetaTypes];
        private Table _threadTypeMetatable;
        private readonly ITimeProvider _timeProvider;
        private readonly IRandomProvider _randomProvider;
        private readonly DateTime _startTimeUtc;
        private readonly Sandboxing.AllocationTracker _allocationTracker;
        private readonly Execution.ScriptCompilationCache _compilationCache;
        private int _facadeLifetimeInvalidated;
        private const int OpenFilePruneInterval = 16;
        private const int DefaultGlobalTableRecordCapacity = 128;
        private List<WeakReference> _openFiles;
        private int _nextOpenFilePruneCount = OpenFilePruneInterval;
        private bool _bit32CompatibilityWarningEmitted;
        private bool _warningOutputEnabled;
        private static ScriptGlobalOptions GlobalOptionsSnapshot;
        private static readonly AsyncLocal<GlobalOptionsScope> ScopedGlobalOptions = new();
        private static readonly ConcurrentDictionary<
            Type,
            MethodInfo
        > LegacyResolveFileNameMethods = new();
        private static readonly Func<LoadStringGuardState, LuaValue> LoadStringGuardAction =
            static state =>
                state.Script.LoadStringCore(
                    state.Code,
                    state.GlobalTable,
                    state.CodeFriendlyName,
                    state.SkipCompilationCacheLookup
                );
        private static readonly Func<LoadStreamGuardState, LuaValue> LoadStreamGuardAction =
            static state =>
                state.Script.LoadStreamCore(
                    state.Stream,
                    state.GlobalTable,
                    state.CodeFriendlyName
                );
        private static readonly Func<LoadStreamGuardState, LuaValue> LoadBinaryGuardAction =
            static state =>
                state.Script.LoadBinaryStreamCore(
                    state.Stream,
                    state.GlobalTable,
                    state.CodeFriendlyName
                );

        /// <summary>
        /// Carries state through the compatibility guard for string loads without capturing a closure.
        /// </summary>
        private readonly struct LoadStringGuardState
        {
            /// <summary>
            /// Initializes a new string load guard state.
            /// </summary>
            /// <param name="script">Script instance that owns the load operation.</param>
            /// <param name="code">Lua source text to load.</param>
            /// <param name="globalTable">Optional environment table for the loaded closure.</param>
            /// <param name="codeFriendlyName">Optional debugger-facing chunk name.</param>
            /// <param name="skipCompilationCacheLookup">Whether to skip the compilation cache lookup before compiling.</param>
            public LoadStringGuardState(
                Script script,
                string code,
                Table globalTable,
                string codeFriendlyName,
                bool skipCompilationCacheLookup
            )
            {
                Script = script;
                Code = code;
                GlobalTable = globalTable;
                CodeFriendlyName = codeFriendlyName;
                SkipCompilationCacheLookup = skipCompilationCacheLookup;
            }

            /// <summary>
            /// Gets the script instance that owns the load operation.
            /// </summary>
            public Script Script { get; }

            /// <summary>
            /// Gets the Lua source text to load.
            /// </summary>
            public string Code { get; }

            /// <summary>
            /// Gets the optional environment table for the loaded closure.
            /// </summary>
            public Table GlobalTable { get; }

            /// <summary>
            /// Gets the optional debugger-facing chunk name.
            /// </summary>
            public string CodeFriendlyName { get; }

            /// <summary>
            /// Gets whether to skip the compilation cache lookup before compiling.
            /// </summary>
            public bool SkipCompilationCacheLookup { get; }
        }

        /// <summary>
        /// Carries state through the compatibility guard for stream loads without capturing a closure.
        /// </summary>
        private readonly struct LoadStreamGuardState
        {
            /// <summary>
            /// Initializes a new stream load guard state.
            /// </summary>
            /// <param name="script">Script instance that owns the load operation.</param>
            /// <param name="stream">Stream containing Lua source or dumped bytecode.</param>
            /// <param name="globalTable">Optional environment table for the loaded closure.</param>
            /// <param name="codeFriendlyName">Optional debugger-facing chunk name.</param>
            public LoadStreamGuardState(
                Script script,
                Stream stream,
                Table globalTable,
                string codeFriendlyName
            )
            {
                Script = script;
                Stream = stream;
                GlobalTable = globalTable;
                CodeFriendlyName = codeFriendlyName;
            }

            /// <summary>
            /// Gets the script instance that owns the load operation.
            /// </summary>
            public Script Script { get; }

            /// <summary>
            /// Gets the stream containing Lua source or dumped bytecode.
            /// </summary>
            public Stream Stream { get; }

            /// <summary>
            /// Gets the optional environment table for the loaded closure.
            /// </summary>
            public Table GlobalTable { get; }

            /// <summary>
            /// Gets the optional debugger-facing chunk name.
            /// </summary>
            public string CodeFriendlyName { get; }
        }

        private readonly struct FixedChainedCallArguments
        {
            private readonly LuaValue _arg0;
            private readonly LuaValue _arg1;
            private readonly LuaValue _arg2;
            private readonly LuaValue _arg3;
            private readonly LuaValue _arg4;
            private readonly LuaValue _arg5;
            private readonly LuaValue _arg6;

            internal FixedChainedCallArguments(LuaValue arg0)
            {
                _arg0 = arg0;
                _arg1 = default;
                _arg2 = default;
                _arg3 = default;
                _arg4 = default;
                _arg5 = default;
                _arg6 = default;
                Count = 1;
            }

            internal FixedChainedCallArguments(LuaValue arg0, LuaValue arg1)
            {
                _arg0 = arg0;
                _arg1 = arg1;
                _arg2 = default;
                _arg3 = default;
                _arg4 = default;
                _arg5 = default;
                _arg6 = default;
                Count = 2;
            }

            internal FixedChainedCallArguments(LuaValue arg0, LuaValue arg1, LuaValue arg2)
            {
                _arg0 = arg0;
                _arg1 = arg1;
                _arg2 = arg2;
                _arg3 = default;
                _arg4 = default;
                _arg5 = default;
                _arg6 = default;
                Count = 3;
            }

            internal FixedChainedCallArguments(
                LuaValue arg0,
                LuaValue arg1,
                LuaValue arg2,
                LuaValue arg3
            )
            {
                _arg0 = arg0;
                _arg1 = arg1;
                _arg2 = arg2;
                _arg3 = arg3;
                _arg4 = default;
                _arg5 = default;
                _arg6 = default;
                Count = 4;
            }

            internal FixedChainedCallArguments(
                LuaValue arg0,
                LuaValue arg1,
                LuaValue arg2,
                LuaValue arg3,
                LuaValue arg4
            )
            {
                _arg0 = arg0;
                _arg1 = arg1;
                _arg2 = arg2;
                _arg3 = arg3;
                _arg4 = arg4;
                _arg5 = default;
                _arg6 = default;
                Count = 5;
            }

            internal FixedChainedCallArguments(
                LuaValue arg0,
                LuaValue arg1,
                LuaValue arg2,
                LuaValue arg3,
                LuaValue arg4,
                LuaValue arg5
            )
            {
                _arg0 = arg0;
                _arg1 = arg1;
                _arg2 = arg2;
                _arg3 = arg3;
                _arg4 = arg4;
                _arg5 = arg5;
                _arg6 = default;
                Count = 6;
            }

            internal FixedChainedCallArguments(
                LuaValue arg0,
                LuaValue arg1,
                LuaValue arg2,
                LuaValue arg3,
                LuaValue arg4,
                LuaValue arg5,
                LuaValue arg6
            )
            {
                _arg0 = arg0;
                _arg1 = arg1;
                _arg2 = arg2;
                _arg3 = arg3;
                _arg4 = arg4;
                _arg5 = arg5;
                _arg6 = arg6;
                Count = 7;
            }

            /// <summary>
            /// Gets the number of fixed arguments currently stored.
            /// </summary>
            internal int Count { get; }

            /// <summary>
            /// Gets a fixed argument by zero-based index.
            /// </summary>
            internal LuaValue this[int index]
            {
                get
                {
                    return index switch
                    {
                        0 => _arg0,
                        1 => _arg1,
                        2 => _arg2,
                        3 => _arg3,
                        4 => _arg4,
                        5 => _arg5,
                        6 => _arg6,
                        _ => throw new ArgumentOutOfRangeException(nameof(index)),
                    };
                }
            }

            /// <summary>
            /// Prepends a callable self value when the fixed argument buffer has capacity.
            /// </summary>
            internal bool TryPrepend(LuaValue value, out FixedChainedCallArguments args)
            {
                switch (Count)
                {
                    case 1:
                        args = new FixedChainedCallArguments(value, _arg0);
                        return true;
                    case 2:
                        args = new FixedChainedCallArguments(value, _arg0, _arg1);
                        return true;
                    case 3:
                        args = new FixedChainedCallArguments(value, _arg0, _arg1, _arg2);
                        return true;
                    case 4:
                        args = new FixedChainedCallArguments(value, _arg0, _arg1, _arg2, _arg3);
                        return true;
                    case 5:
                        args = new FixedChainedCallArguments(
                            value,
                            _arg0,
                            _arg1,
                            _arg2,
                            _arg3,
                            _arg4
                        );
                        return true;
                    case 6:
                        args = new FixedChainedCallArguments(
                            value,
                            _arg0,
                            _arg1,
                            _arg2,
                            _arg3,
                            _arg4,
                            _arg5
                        );
                        return true;
                    default:
                        args = default;
                        return false;
                }
            }

            /// <summary>
            /// Copies the fixed arguments into an existing argument buffer.
            /// </summary>
            internal void CopyTo(LuaValue[] destination, int destinationIndex)
            {
                for (int i = 0; i < Count; i++)
                {
                    destination[destinationIndex + i] = this[i];
                }
            }
        }

        /// <summary>
        /// Initializes the <see cref="Script"/> class.
        /// </summary>
        static Script()
        {
            GlobalOptions = new ScriptGlobalOptions();

            DefaultOptions = new ScriptOptions()
            {
                DebugPrint = s =>
                {
                    GlobalOptions.Platform.DefaultPrint(s);
                },
                DebugInput = s =>
                {
                    return GlobalOptions.Platform.DefaultInput(s);
                },
                CheckThreadAccess = true,
                ScriptLoader = PlatformAutoDetector.GetDefaultScriptLoader(),
                TailCallOptimizationThreshold = 65536,
            };
            DefaultOptions.CompatibilityVersion = GlobalOptions.CompatibilityVersion;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="Script"/> class with default modules
        /// and the Lua version from <see cref="GlobalOptions"/>.
        /// </summary>
        /// <remarks>
        /// Uses <see cref="CoreModulePresets.Default"/> and inherits <see cref="ScriptGlobalOptions.CompatibilityVersion"/>
        /// from <see cref="GlobalOptions"/>. For explicit version control, use <see cref="Script(LuaCompatibilityVersion)"/>
        /// or <see cref="Script(LuaCompatibilityVersion, CoreModules)"/>.
        /// </remarks>
        public Script()
            : this(CoreModulePresets.Default, null) { }

        /// <summary>
        /// Initializes a new instance of the <see cref="Script"/> class with the specified Lua version
        /// and default modules.
        /// </summary>
        /// <param name="version">The Lua compatibility version to target.</param>
        /// <remarks>
        /// Uses <see cref="CoreModulePresets.Default"/>. This is the recommended constructor when you need
        /// explicit version control without custom modules.
        /// </remarks>
        public Script(LuaCompatibilityVersion version)
            : this(version, CoreModulePresets.Default) { }

        /// <summary>
        /// Initializes a new instance of the <see cref="Script"/> class with the specified Lua version
        /// and core modules.
        /// </summary>
        /// <param name="version">The Lua compatibility version to target.</param>
        /// <param name="coreModules">The core modules to be pre-registered in the default global table.</param>
        /// <remarks>
        /// This is the recommended constructor for explicit control over both version and modules.
        /// </remarks>
        public Script(LuaCompatibilityVersion version, CoreModules coreModules)
            : this(coreModules, CreateOptionsForVersion(version)) { }

        /// <summary>
        /// Initializes a new instance of the <see cref="Script"/> class with the specified core modules
        /// and the Lua version from <see cref="GlobalOptions"/>.
        /// </summary>
        /// <param name="coreModules">The core modules to be pre-registered in the default global table.</param>
        /// <remarks>
        /// Inherits <see cref="ScriptGlobalOptions.CompatibilityVersion"/> from <see cref="GlobalOptions"/>.
        /// For explicit version control, use <see cref="Script(LuaCompatibilityVersion, CoreModules)"/>.
        /// </remarks>
        public Script(CoreModules coreModules)
            : this(coreModules, null) { }

        /// <summary>
        /// Initializes a new instance using a custom options snapshot with default modules.
        /// </summary>
        /// <param name="options">
        /// The options to use. The <see cref="ScriptOptions.CompatibilityVersion"/> from these options
        /// is used as-is (unlike the parameterless constructor which inherits from <see cref="GlobalOptions"/>).
        /// </param>
        /// <remarks>
        /// Uses <see cref="CoreModulePresets.Default"/>. Note that if you create a fresh <see cref="ScriptOptions"/>
        /// without copying from <see cref="DefaultOptions"/>, the version defaults to <see cref="LuaCompatibilityVersion.Latest"/>.
        /// </remarks>
        public Script(ScriptOptions options)
            : this(CoreModulePresets.Default, options) { }

        /// <summary>
        /// Initializes a new instance with the specified modules and options.
        /// </summary>
        /// <param name="coreModules">The core modules to be pre-registered in the default global table.</param>
        /// <param name="options">
        /// The options to use, or <c>null</c> to use <see cref="DefaultOptions"/> with
        /// <see cref="ScriptGlobalOptions.CompatibilityVersion"/> from <see cref="GlobalOptions"/>.
        /// </param>
        /// <remarks>
        /// This is the most flexible constructor. When <paramref name="options"/> is <c>null</c>,
        /// the script inherits <see cref="ScriptGlobalOptions.CompatibilityVersion"/> from <see cref="GlobalOptions"/>.
        /// When <paramref name="options"/> is provided, its <see cref="ScriptOptions.CompatibilityVersion"/> is used as-is.
        /// </remarks>
        public Script(CoreModules coreModules, ScriptOptions options)
        {
            Options = new ScriptOptions(options ?? DefaultOptions);

            if (options == null)
            {
                Options.CompatibilityVersion = GlobalOptions.CompatibilityVersion;
            }

            _timeProvider = Options.TimeProvider ?? SystemTimeProvider.Instance;
            _randomProvider = Options.RandomProvider
                ?? CreateDefaultRandomProvider(Options.CompatibilityVersion);
            _startTimeUtc = _timeProvider.GetUtcNow().UtcDateTime;

            // Initialize allocation tracker if memory or coroutine limits are configured
            if (Options.Sandbox.HasMemoryLimit || Options.Sandbox.HasCoroutineLimit)
            {
                _allocationTracker = new Sandboxing.AllocationTracker();
            }

            // Initialize compilation cache if enabled
            if (Options.EnableScriptCaching)
            {
                if (Options.ScriptCacheMaxEntries < 0)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(options),
                        Options.ScriptCacheMaxEntries,
                        "ScriptOptions.ScriptCacheMaxEntries cannot be negative."
                    );
                }

                _compilationCache = new Execution.ScriptCompilationCache(
                    Options.ScriptCacheMaxEntries
                );
            }

            PerformanceStats = new PerformanceStatistics(
                Options.HighResolutionClock ?? SystemHighResolutionClock.Instance
            );
            Registry = new Table(this);

            _byteCode = new ByteCode(this);
            _mainProcessor = new Processor(this, _globalTable, _byteCode);
            // The default/complete global table adds 89 entries across the built-in modules,
            // which lands at a 128-slot hash capacity. Presizing skips the intermediate
            // 4/8/16/32/64 rehash copies while retaining that same final capacity.
            int globalRecordHint =
                coreModules == CoreModulePresets.Default
                || coreModules == CoreModulePresets.Complete
                    ? DefaultGlobalTableRecordCapacity
                    : 0;
            _globalTable = new Table(this, 0, globalRecordHint).RegisterCoreModules(coreModules);
            BuiltInTostringFunction = _globalTable.RawGet("tostring");
        }

        /// <summary>
        /// Creates the default random provider based on the Lua compatibility version.
        /// Lua 5.4+ uses xoshiro256** (via <see cref="LuaRandomProvider"/>),
        /// while Lua 5.1-5.3 use a Linear Congruential Generator (via <see cref="Lua51RandomProvider"/>).
        /// </summary>
        /// <param name="version">The Lua compatibility version.</param>
        /// <returns>The appropriate random provider for the version.</returns>
        private static IRandomProvider CreateDefaultRandomProvider(LuaCompatibilityVersion version)
        {
            // Resolve Latest to the current default version
            LuaCompatibilityVersion effectiveVersion = LuaVersionDefaults.Resolve(version);

            // Lua 5.4+ uses xoshiro256** (our LuaRandomProvider)
            // Lua 5.1-5.3 used C library rand() which we emulate with LCG (Lua51RandomProvider)
            if (effectiveVersion >= LuaCompatibilityVersion.Lua54)
            {
                return new LuaRandomProvider();
            }

            return new Lua51RandomProvider();
        }

        /// <summary>
        /// Creates a <see cref="ScriptOptions"/> instance configured for the specified Lua version.
        /// </summary>
        /// <param name="version">The Lua compatibility version to target.</param>
        /// <returns>A new <see cref="ScriptOptions"/> with the specified version.</returns>
        private static ScriptOptions CreateOptionsForVersion(LuaCompatibilityVersion version)
        {
            return new ScriptOptions(DefaultOptions) { CompatibilityVersion = version };
        }

        /// <summary>
        /// Gets or sets the script loader which will be used as the value of the
        /// ScriptLoader property for all newly created scripts.
        /// </summary>
        public static ScriptOptions DefaultOptions { get; private set; }

        /// <summary>
        /// Gets access to the script options.
        /// </summary>
        public ScriptOptions Options { get; private set; }

        /// <summary>
        /// Gets the global options, that is options which cannot be customized per-script.
        /// </summary>
        public static ScriptGlobalOptions GlobalOptions
        {
            get { return ScopedGlobalOptions.Value?.Options ?? GlobalOptionsSnapshot; }
            internal set
            {
                if (ScopedGlobalOptions.Value != null)
                {
                    ScopedGlobalOptions.Value.Options = value
                        ?? throw new ArgumentNullException(nameof(value));
                }
                else
                {
                    GlobalOptionsSnapshot = value ?? throw new ArgumentNullException(nameof(value));
                }
            }
        }

        /// <summary>
        /// Gets the effective Lua compatibility version for this script.
        /// </summary>
        public LuaCompatibilityVersion CompatibilityVersion
        {
            get { return Options.CompatibilityVersion; }
        }

        // A host renewal callback can enter another processor belonging to this script.
        internal bool IsRenewingSandboxInstructionBudget { get; set; }

        /// <summary>
        /// Gets the derived compatibility profile describing the selected Lua feature set.
        /// </summary>
        public LuaCompatibilityProfile CompatibilityProfile =>
            LuaCompatibilityProfile.ForVersion(CompatibilityVersion);

        /// <summary>
        /// Captures the current global options and returns a scope that restores them when disposed.
        /// </summary>
        /// <returns>An <see cref="IDisposable"/> that reverts <see cref="GlobalOptions"/> to its previous value.</returns>
        internal static IDisposable BeginGlobalOptionsScope()
        {
            GlobalOptionsScope scope = new(GlobalOptions.Clone(), ScopedGlobalOptions.Value);
            ScopedGlobalOptions.Value = scope;
            return scope;
        }

        internal static IDisposable BeginDefaultOptionsScope()
        {
            return new DefaultOptionsScope(DefaultOptions);
        }

        /// <summary>
        /// Gets access to performance statistics.
        /// </summary>
        public PerformanceStatistics PerformanceStats { get; internal set; }

        /// <summary>
        /// Gets the allocation tracker for this script, or <c>null</c> if memory tracking is not enabled.
        /// Memory tracking is enabled when <see cref="ScriptOptions.Sandbox"/> has a non-zero <see cref="Sandboxing.SandboxOptions.MaxMemoryBytes"/>.
        /// </summary>
        public Sandboxing.AllocationTracker AllocationTracker => _allocationTracker;

        /// <summary>
        /// Gets the time provider associated with this script.
        /// </summary>
        public ITimeProvider TimeProvider => _timeProvider;

        /// <summary>
        /// Gets the random number provider associated with this script.
        /// Used by <c>math.random</c> and <c>math.randomseed</c>.
        /// </summary>
        public IRandomProvider RandomProvider => _randomProvider;

        /// <summary>
        /// Gets the UTC timestamp captured from <see cref="TimeProvider"/> when the script was constructed.
        /// </summary>
        internal DateTime StartTimeUtc => _startTimeUtc;

        /// <summary>
        /// Gets the approximate number of compiled chunks and standalone function bodies currently
        /// in the cache.
        /// Returns 0 if caching is disabled via <see cref="ScriptOptions.EnableScriptCaching"/>.
        /// </summary>
        public int CompilationCacheCount => _compilationCache?.ApproximateCount ?? 0;

        /// <summary>
        /// Clears the script compilation cache, forcing subsequent <see cref="LoadString"/> and
        /// <see cref="LoadFunction"/> calls to perform full compilation. Has no effect if caching
        /// is disabled.
        /// </summary>
        public void ClearCompilationCache()
        {
            _compilationCache?.Clear();
        }

        /// <summary>
        /// Trims process-wide NovaSharp-owned shared pools and reclaimable per-script cache metadata.
        /// </summary>
        internal PoolTrimResult TrimMemory(PoolTrimLevel level)
        {
            if (level == PoolTrimLevel.MemoryPressure || level == PoolTrimLevel.Critical)
            {
                if (_compilationCache != null)
                {
                    _compilationCache.Clear();
                }
            }

            _mainProcessor.TrimRetainedCallFrames();
            TrimCoroutineRetainedCallFrames();

            return SharedPoolRegistry.Trim(level);
        }

        private void TrimCoroutineRetainedCallFrames()
        {
            lock (_coroutinesForMemoryStatisticsSyncRoot)
            {
                for (int i = _coroutinesForMemoryStatistics.Count - 1; i >= 0; i--)
                {
                    WeakReference<Coroutine> reference = _coroutinesForMemoryStatistics[i];
                    if (reference.TryGetTarget(out Coroutine coroutine))
                    {
                        coroutine.TrimRetainedCallFramesForMemoryStatistics();
                    }
                    else
                    {
                        _coroutinesForMemoryStatistics.RemoveAt(i);
                    }
                }
            }
        }

        /// <summary>
        /// Gets approximate retained-memory statistics for process-wide shared pools and this script's metadata.
        /// </summary>
        internal global::NovaSharp.LuaMemoryStatistics GetMemoryStatistics()
        {
            PoolStatistics sharedPoolStatistics = SharedPoolRegistry.GetStatistics();
            long scriptRetainedBytes = EstimateScriptRetainedBytes();
            long estimatedRetainedBytes =
                sharedPoolStatistics.EstimatedRetainedBytes + scriptRetainedBytes;
            long peakEstimatedRetainedBytes = UpdatePeakEstimatedRetainedBytes(
                estimatedRetainedBytes
            );

            return new global::NovaSharp.LuaMemoryStatistics(
                sharedPoolStatistics.RetainedCount,
                estimatedRetainedBytes,
                peakEstimatedRetainedBytes,
                sharedPoolStatistics.TrimCount,
                sharedPoolStatistics.DroppedCount,
                CompilationCacheCount
            );
        }

        private long EstimateScriptRetainedBytes()
        {
            long bytes = _mainProcessor.GetEstimatedRetainedStackBytesForMemoryStatistics();
            bytes += EstimateCoroutineRetainedBytes();
            bytes += _byteCode.Code.GetEstimatedRetainedBytes();

            for (int i = 0; i < _sources.Count; i++)
            {
                SourceCode source = _sources[i];
                bytes += EstimateStringBytes(source.Name);
                bytes += EstimateStringBytes(source.Code);
                if (source.Refs != null)
                {
                    bytes += IntPtr.Size + ((long)source.Refs.Capacity * 32L);
                }
            }

            return bytes;
        }

        internal void RegisterCoroutineForMemoryStatistics(Coroutine coroutine)
        {
            if (coroutine == null)
            {
                throw new ArgumentNullException(nameof(coroutine));
            }

            lock (_coroutinesForMemoryStatisticsSyncRoot)
            {
                if (
                    _coroutinesForMemoryStatistics.Count >= _nextCoroutineMemoryStatisticsPruneCount
                )
                {
                    PruneDeadCoroutineReferencesLocked();
                    ScheduleNextCoroutineReferencePruneLocked();
                }

                _coroutinesForMemoryStatistics.Add(new WeakReference<Coroutine>(coroutine));
            }
        }

        /// <summary>
        /// Invalidates public facade handles backed by this script.
        /// </summary>
        internal bool InvalidateFacadeLifetime()
        {
            if (Interlocked.Exchange(ref _facadeLifetimeInvalidated, 1) != 0)
            {
                return false;
            }

            _compilationCache?.Clear();
            return true;
        }

        /// <summary>
        /// Adds a script-opened file to the weak list that engine disposal closes without
        /// preventing the host GC from collecting an abandoned handle.
        /// </summary>
        /// <param name="file">File handle opened by this script.</param>
        internal void RegisterOpenFile(CoreLib.IO.FileUserDataBase file)
        {
            if (_openFiles == null)
            {
                _openFiles = new List<WeakReference>(4);
                _nextOpenFilePruneCount = OpenFilePruneInterval;
            }
            else if (_openFiles.Count >= _nextOpenFilePruneCount)
            {
                PruneDeadOpenFiles();
                if (_openFiles == null)
                {
                    _openFiles = new List<WeakReference>(4);
                    _nextOpenFilePruneCount = OpenFilePruneInterval;
                }
                else
                {
                    int currentCount = Math.Max(_openFiles.Count, OpenFilePruneInterval);
                    _nextOpenFilePruneCount =
                        currentCount > int.MaxValue / 2 ? int.MaxValue : currentCount * 2;
                }
            }

            file.OpenFileIndex = _openFiles.Count;
            _openFiles.Add(new WeakReference(file, trackResurrection: true));
        }

        /// <summary>
        /// Removes a file handle from the weak list of script-opened files.
        /// </summary>
        /// <param name="file">File handle that closed or is being removed.</param>
        internal void UnregisterOpenFile(CoreLib.IO.FileUserDataBase file)
        {
            List<WeakReference> openFiles = _openFiles;
            int index = file.OpenFileIndex;
            file.OpenFileIndex = -1;
            if (openFiles == null || (uint)index >= (uint)openFiles.Count)
            {
                return;
            }

            int lastIndex = openFiles.Count - 1;
            if (index != lastIndex)
            {
                openFiles[index] = openFiles[lastIndex];
                if (openFiles[index].Target is CoreLib.IO.FileUserDataBase moved)
                {
                    moved.OpenFileIndex = index;
                }
            }

            openFiles.RemoveAt(lastIndex);
            if (openFiles.Count == 0)
            {
                _openFiles = null;
                _nextOpenFilePruneCount = OpenFilePruneInterval;
            }
        }

        /// <summary>
        /// Gets the number of live script-opened file handles that are still tracked.
        /// </summary>
        internal int OpenFileCount
        {
            get
            {
                if (_openFiles == null)
                {
                    return 0;
                }

                PruneDeadOpenFiles();
                return _openFiles?.Count ?? 0;
            }
        }

        /// <summary>
        /// Closes every live file handle this script opened, flushing buffered output as
        /// reference Lua does when it closes the state. Host-supplied standard streams are not
        /// tracked and stay open; stream failures are ignored.
        /// </summary>
        internal void CloseOpenFiles()
        {
            List<WeakReference> openFiles = _openFiles;
            _openFiles = null;
            if (openFiles == null)
            {
                return;
            }

            for (int index = openFiles.Count - 1; index >= 0; index--)
            {
                if (openFiles[index].Target is not CoreLib.IO.FileUserDataBase file)
                {
                    continue;
                }

                file.DetachOpenFileTracking();
                try
                {
                    file.CloseForEngineDisposal();
                }
#pragma warning disable CA1031 // Engine disposal must close every remaining handle even if a host stream fails.
                catch (Exception)
#pragma warning restore CA1031
                {
                    // Engine disposal must close every remaining handle even if a host stream fails.
                }
            }
        }

        private void PruneDeadOpenFiles()
        {
            List<WeakReference> openFiles = _openFiles;
            if (openFiles == null)
            {
                return;
            }

            int writeIndex = 0;
            for (int readIndex = 0; readIndex < openFiles.Count; readIndex++)
            {
                WeakReference reference = openFiles[readIndex];
                if (reference.Target is not CoreLib.IO.FileUserDataBase file)
                {
                    continue;
                }

                if (writeIndex != readIndex)
                {
                    openFiles[writeIndex] = reference;
                }

                file.OpenFileIndex = writeIndex;
                writeIndex++;
            }

            if (writeIndex < openFiles.Count)
            {
                openFiles.RemoveRange(writeIndex, openFiles.Count - writeIndex);
            }

            if (openFiles.Count == 0)
            {
                _openFiles = null;
            }
        }

        /// <summary>
        /// Routes <c>debug.debug</c> prompts to the script's active standard error handle and
        /// reads commands from its standard input handle.
        /// </summary>
        internal void UseStandardStreamDebugInput()
        {
            Options.DebugInput = prompt =>
            {
                StandardStreamOutput.WritePrompt(this, prompt);
                return ReadDebugInputLine();
            };
        }

        /// <summary>
        /// Reads one line for <c>debug.debug</c> from the script's standard input handle.
        /// </summary>
        /// <returns>The next line without its terminator, or <c>null</c> at end of input.</returns>
        internal string ReadDebugInputLine()
        {
            CoreLib.IO.FileUserDataBase input = IoModule.GetStandardInputFile(this);
            if (input != null)
            {
                return input.ReadLineForDebug();
            }

            Stream stdin = Options.Stdin;
            if (stdin == null)
            {
                try
                {
                    stdin = GlobalOptions.Platform.GetStandardStream(StandardFileType.StdIn);
                }
#pragma warning disable CA1031 // Debug input must degrade to EOF when the host stream cannot be opened.
                catch (Exception)
#pragma warning restore CA1031
                {
                    stdin = null;
                }
            }

            if (stdin == null)
            {
                return null;
            }

            return ReadUnbufferedDebugLine(stdin);
        }

        private static string ReadUnbufferedDebugLine(Stream stream)
        {
            using MemoryStream buffer = new();
            while (true)
            {
                int value;
                try
                {
                    value = stream.ReadByte();
                }
#pragma warning disable CA1031 // Debug input must degrade to EOF when the host stream fails.
                catch (Exception)
#pragma warning restore CA1031
                {
                    return null;
                }

                if (value < 0)
                {
                    if (buffer.Length == 0)
                    {
                        return null;
                    }

                    break;
                }

                if (value == '\n')
                {
                    break;
                }

                buffer.WriteByte((byte)value);
            }

            byte[] bytes = buffer.ToArray();
            int length = bytes.Length;
            if (length > 0 && bytes[length - 1] == '\r')
            {
                length--;
            }

            return System.Text.Encoding.UTF8.GetString(bytes, 0, length);
        }

        /// <summary>
        /// Gets or sets the <see cref="global::NovaSharp.LuaEngine"/> that wraps this script, which
        /// shared <c>[LuaObject]</c> callbacks use to recover their engine.
        /// </summary>
        internal global::NovaSharp.LuaEngine FacadeEngine { get; set; }

        /// <summary>
        /// Gets or sets this script's function values for the <c>io</c> library's file methods,
        /// which <see cref="CoreLib.IO.FileUserDataDescriptor"/> creates on first use.
        /// </summary>
        internal LuaValue[] FileMethods { get; set; }

        /// <summary>
        /// Throws when the public facade lifetime associated with this script has ended.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal void ThrowIfDisposed()
        {
            if (Volatile.Read(ref _facadeLifetimeInvalidated) != 0)
            {
                throw new ObjectDisposedException("LuaEngine");
            }
        }

        private long EstimateCoroutineRetainedBytes()
        {
            long bytes = 0L;

            lock (_coroutinesForMemoryStatisticsSyncRoot)
            {
                for (int i = _coroutinesForMemoryStatistics.Count - 1; i >= 0; i--)
                {
                    WeakReference<Coroutine> reference = _coroutinesForMemoryStatistics[i];
                    if (!reference.TryGetTarget(out Coroutine coroutine))
                    {
                        _coroutinesForMemoryStatistics.RemoveAt(i);
                        continue;
                    }

                    bytes += coroutine.GetEstimatedRetainedBytesForMemoryStatistics();
                }

                ScheduleNextCoroutineReferencePruneLocked();
            }

            return bytes;
        }

        private void PruneDeadCoroutineReferencesLocked()
        {
            for (int i = _coroutinesForMemoryStatistics.Count - 1; i >= 0; i--)
            {
                if (!_coroutinesForMemoryStatistics[i].TryGetTarget(out _))
                {
                    _coroutinesForMemoryStatistics.RemoveAt(i);
                }
            }
        }

        private void ScheduleNextCoroutineReferencePruneLocked()
        {
            int currentCount = Math.Max(
                _coroutinesForMemoryStatistics.Count,
                CoroutineMemoryStatisticsPruneInterval
            );
            _nextCoroutineMemoryStatisticsPruneCount =
                currentCount > int.MaxValue - CoroutineMemoryStatisticsPruneInterval
                    ? int.MaxValue
                    : currentCount + CoroutineMemoryStatisticsPruneInterval;
        }

        private static long EstimateStringBytes(string value)
        {
            if (value == null)
            {
                return 0L;
            }

            return IntPtr.Size + ((long)value.Length * sizeof(char));
        }

        private long UpdatePeakEstimatedRetainedBytes(long value)
        {
            long snapshot;
            do
            {
                snapshot = Volatile.Read(ref _peakEstimatedRetainedBytes);
                if (value <= snapshot)
                {
                    return snapshot;
                }
            } while (
                Interlocked.CompareExchange(ref _peakEstimatedRetainedBytes, value, snapshot)
                != snapshot
            );

            return value;
        }

        /// <summary>
        /// Gets the default global table for this script. Unless a different table is intentionally passed (or setfenv has been used)
        /// execution uses this table.
        /// </summary>
        public Table Globals
        {
            get { return _globalTable; }
        }

        /// <summary>
        /// Gets the core <c>tostring</c> callback captured before user code can replace the
        /// global, or nil when the Basic module is not registered. Library helpers use this
        /// identity to distinguish the built-in from a user override.
        /// </summary>
        internal LuaValue BuiltInTostringFunction { get; }

        /// <summary>
        /// Loads a string containing a Lua/NovaSharp function.
        /// </summary>
        /// <param name="code">The code.</param>
        /// <param name="globalTable">The global table to bind to this chunk.</param>
        /// <param name="funcFriendlyName">Name of the function used to report errors, etc.</param>
        /// <returns>
        /// A LuaValue containing a function which will execute the loaded code.
        /// </returns>
        public LuaValue LoadFunction(
            string code,
            Table globalTable = null,
            string funcFriendlyName = null
        )
        {
            return LoadFunctionCore(
                code,
                globalTable,
                funcFriendlyName,
                skipCompilationCache: false
            );
        }

        /// <summary>
        /// Loads a Lua/NovaSharp function without participating in the public compilation cache.
        /// </summary>
        /// <param name="code">The function source code.</param>
        /// <param name="globalTable">The global table to bind to this function.</param>
        /// <param name="funcFriendlyName">Name of the function used for diagnostics.</param>
        /// <returns>A LuaValue containing the loaded function.</returns>
        internal LuaValue LoadFunctionWithoutCompilationCache(
            string code,
            Table globalTable = null,
            string funcFriendlyName = null
        )
        {
            return LoadFunctionCore(
                code,
                globalTable,
                funcFriendlyName,
                skipCompilationCache: true
            );
        }

        private LuaValue LoadFunctionCore(
            string code,
            Table globalTable,
            string funcFriendlyName,
            bool skipCompilationCache
        )
        {
            if (code == null)
            {
                throw new ArgumentNullException(nameof(code));
            }

            this.CheckScriptOwnership(globalTable);

            LuaCompatibilityVersion compatibilityVersion = Options.CompatibilityVersion;
            bool usesGlobalEnvironment = globalTable != null || _globalTable != null;

            if (
                !skipCompilationCache
                && _compilationCache != null
                && _compilationCache.TryGet(
                    code,
                    compatibilityVersion,
                    funcFriendlyName,
                    Execution.ScriptCompilationUnitKind.Function,
                    usesGlobalEnvironment,
                    out Execution.CachedChunk cached
                )
            )
            {
                return MakeClosure(cached._entryPointAddress, globalTable ?? _globalTable);
            }

            string chunkName = ZString.Concat(
                "libfunc_",
                funcFriendlyName ?? _sources.Count.ToString(CultureInfo.InvariantCulture)
            );

            SourceCode source = new(chunkName, code, _sources.Count, this);

            _sources.Add(source);

            int address = LoaderFast.LoadFunction(this, source, _byteCode, usesGlobalEnvironment);

            SignalSourceCodeChange(source);
            SignalByteCodeChange();

            if (!skipCompilationCache && _compilationCache != null)
            {
                _compilationCache.Store(
                    code,
                    compatibilityVersion,
                    funcFriendlyName,
                    Execution.ScriptCompilationUnitKind.Function,
                    usesGlobalEnvironment,
                    address,
                    source.SourceId
                );
            }

            return MakeClosure(address, globalTable ?? _globalTable);
        }

        /// <summary>
        /// Compiles a string containing a Lua/NovaSharp function and returns an executable handle.
        /// </summary>
        /// <param name="code">The code.</param>
        /// <param name="globalTable">The global table to bind to this function.</param>
        /// <param name="funcFriendlyName">Name of the function used to report errors, etc.</param>
        /// <returns>A compiled handle that can be executed repeatedly without source text.</returns>
        public CompiledScript CompileFunction(
            string code,
            Table globalTable = null,
            string funcFriendlyName = null
        )
        {
            return new CompiledScript(this, LoadFunction(code, globalTable, funcFriendlyName));
        }

        /// <summary>
        /// Prepares a string containing a Lua/NovaSharp function for repeated execution.
        /// </summary>
        /// <param name="code">The code.</param>
        /// <param name="globalTable">The global table to bind to this function.</param>
        /// <param name="funcFriendlyName">Name of the function used to report errors, etc.</param>
        /// <returns>A prepared handle that can be executed repeatedly without source text.</returns>
        public CompiledScript PrepareFunction(
            string code,
            Table globalTable = null,
            string funcFriendlyName = null
        )
        {
            return CompileFunction(code, globalTable, funcFriendlyName);
        }

        private void SignalByteCodeChange()
        {
            if (_debugger != null)
            {
                int instructionCount = _byteCode.Code.Count;
                string[] instructions = new string[instructionCount];

                for (int i = 0; i < instructionCount; i++)
                {
                    instructions[i] = _byteCode.GetInstructionText(i);
                }

                _debugger.SetByteCode(instructions);
            }
        }

        private void SignalSourceCodeChange(SourceCode source)
        {
            if (_debugger != null)
            {
                _debugger.SetSourceCode(source);
            }
        }

        /// <summary>
        /// Loads a string containing a Lua/NovaSharp script.
        /// </summary>
        /// <param name="code">The code.</param>
        /// <param name="globalTable">The global table to bind to this chunk.</param>
        /// <param name="codeFriendlyName">Name of the code - used to report errors, etc. Also used by debuggers to locate the original source file.</param>
        /// <returns>
        /// A LuaValue containing a function which will execute the loaded code.
        /// </returns>
        public LuaValue LoadString(
            string code,
            Table globalTable = null,
            string codeFriendlyName = null
        )
        {
            LoadStringGuardState state = new(
                this,
                code,
                globalTable,
                codeFriendlyName,
                skipCompilationCacheLookup: false
            );
            return ExecuteWithCompatibilityGuard(state, LoadStringGuardAction);
        }

        private LuaValue LoadStringSkippingCompilationCacheLookup(
            string code,
            Table globalTable = null,
            string codeFriendlyName = null
        )
        {
            LoadStringGuardState state = new(
                this,
                code,
                globalTable,
                codeFriendlyName,
                skipCompilationCacheLookup: true
            );
            return ExecuteWithCompatibilityGuard(state, LoadStringGuardAction);
        }

        /// <summary>
        /// Compiles a string containing a Lua/NovaSharp script and returns an executable handle.
        /// </summary>
        /// <param name="code">The code.</param>
        /// <param name="globalTable">The global table to bind to this chunk.</param>
        /// <param name="codeFriendlyName">Name of the code - used to report errors, etc. Also used by debuggers to locate the original source file.</param>
        /// <returns>A compiled handle that can be executed repeatedly without source text.</returns>
        public CompiledScript CompileString(
            string code,
            Table globalTable = null,
            string codeFriendlyName = null
        )
        {
            return new CompiledScript(this, LoadString(code, globalTable, codeFriendlyName));
        }

        /// <summary>
        /// Prepares a string containing a Lua/NovaSharp script for repeated execution.
        /// </summary>
        /// <param name="code">The code.</param>
        /// <param name="globalTable">The global table to bind to this chunk.</param>
        /// <param name="codeFriendlyName">Name of the code - used to report errors, etc. Also used by debuggers to locate the original source file.</param>
        /// <returns>A prepared handle that can be executed repeatedly without source text.</returns>
        public CompiledScript PrepareString(
            string code,
            Table globalTable = null,
            string codeFriendlyName = null
        )
        {
            return CompileString(code, globalTable, codeFriendlyName);
        }

        /// <summary>
        /// Creates an executable handle for a function or callable value that has already been
        /// resolved for this script.
        /// </summary>
        /// <param name="function">The function or callable value to bind.</param>
        /// <returns>An executable handle that can be called repeatedly without resolving the value again.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="function"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="function"/> is not directly callable and has no callable
        /// <c>__call</c> metamethod.
        /// </exception>
        public CompiledScript BindFunction(LuaValue function)
        {
            return new CompiledScript(this, function);
        }

        /// <summary>
        /// Prepares a function or callable value that has already been resolved for this script.
        /// </summary>
        /// <param name="function">The function or callable value to prepare.</param>
        /// <returns>An executable handle that can be called repeatedly without resolving the value again.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="function"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="function"/> is not directly callable and has no callable
        /// <c>__call</c> metamethod.
        /// </exception>
        public CompiledScript PrepareCallable(LuaValue function)
        {
            return BindFunction(function);
        }

        /// <summary>
        /// Resolves a global function once and returns an executable handle for repeated calls.
        /// </summary>
        /// <param name="name">The global function name.</param>
        /// <returns>An executable handle for the current global value.</returns>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="name"/> is null or empty, or when the global value is not
        /// callable.
        /// </exception>
        public CompiledScript BindGlobalFunction(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                throw new ArgumentException(
                    "Global function name cannot be null or empty.",
                    nameof(name)
                );
            }

            return BindFunction(Globals.Get(name));
        }

        /// <summary>
        /// Prepares a global function once and returns an executable handle for repeated calls.
        /// </summary>
        /// <param name="name">The global function name.</param>
        /// <returns>An executable handle for the current global value.</returns>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="name"/> is null or empty, or when the global value is not
        /// callable.
        /// </exception>
        public CompiledScript PrepareGlobalFunction(string name)
        {
            return BindGlobalFunction(name);
        }

        /// <summary>
        /// Resolves a nested global function once and returns an executable handle for repeated calls.
        /// </summary>
        /// <param name="key1">The key used to locate the nested table.</param>
        /// <param name="key2">The key used to resolve the callable value in the nested table.</param>
        /// <returns>An executable handle for the current nested global value.</returns>
        /// <exception cref="ArgumentException">
        /// Thrown when the resolved nested global value is not callable.
        /// </exception>
        public CompiledScript BindGlobalFunction(object key1, object key2)
        {
            return BindFunction(Globals.Get(key1, key2));
        }

        /// <summary>
        /// Prepares a nested global function once and returns an executable handle for repeated calls.
        /// </summary>
        /// <param name="key1">The key used to locate the nested table.</param>
        /// <param name="key2">The key used to resolve the callable value in the nested table.</param>
        /// <returns>An executable handle for the current nested global value.</returns>
        /// <exception cref="ArgumentException">
        /// Thrown when the resolved nested global value is not callable.
        /// </exception>
        public CompiledScript PrepareGlobalFunction(object key1, object key2)
        {
            return BindGlobalFunction(key1, key2);
        }

        /// <summary>
        /// Resolves a nested global function once and returns an executable handle for repeated calls.
        /// </summary>
        /// <param name="key1">The first key used to locate the nested table.</param>
        /// <param name="key2">The second key used to locate the nested table.</param>
        /// <param name="key3">The key used to resolve the callable value in the nested table.</param>
        /// <returns>An executable handle for the current nested global value.</returns>
        /// <exception cref="ArgumentException">
        /// Thrown when the resolved nested global value is not callable.
        /// </exception>
        public CompiledScript BindGlobalFunction(object key1, object key2, object key3)
        {
            return BindFunction(Globals.Get(key1, key2, key3));
        }

        /// <summary>
        /// Prepares a nested global function once and returns an executable handle for repeated calls.
        /// </summary>
        /// <param name="key1">The first key used to locate the nested table.</param>
        /// <param name="key2">The second key used to locate the nested table.</param>
        /// <param name="key3">The key used to resolve the callable value in the nested table.</param>
        /// <returns>An executable handle for the current nested global value.</returns>
        /// <exception cref="ArgumentException">
        /// Thrown when the resolved nested global value is not callable.
        /// </exception>
        public CompiledScript PrepareGlobalFunction(object key1, object key2, object key3)
        {
            return BindGlobalFunction(key1, key2, key3);
        }

        /// <summary>
        /// Resolves a nested global function path once and returns an executable handle for repeated calls.
        /// </summary>
        /// <param name="keys">The global-table key path to resolve.</param>
        /// <returns>An executable handle for the current nested global value.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="keys"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="keys"/> is empty or when the resolved value is not callable.
        /// </exception>
        public CompiledScript BindGlobalFunctionPath(object[] keys)
        {
            if (keys == null)
            {
                throw new ArgumentNullException(nameof(keys));
            }

            return BindGlobalFunctionPath(keys.AsSpan());
        }

        /// <summary>
        /// Prepares a nested global function path once and returns an executable handle for repeated calls.
        /// </summary>
        /// <param name="keys">The global-table key path to resolve.</param>
        /// <returns>An executable handle for the current nested global value.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="keys"/> is null.</exception>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="keys"/> is empty or when the resolved value is not callable.
        /// </exception>
        public CompiledScript PrepareGlobalFunctionPath(object[] keys)
        {
            return BindGlobalFunctionPath(keys);
        }

        /// <summary>
        /// Resolves a caller-owned nested global function path once and returns an executable handle
        /// for repeated calls.
        /// </summary>
        /// <param name="keys">The global-table key path to resolve.</param>
        /// <returns>An executable handle for the current nested global value.</returns>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="keys"/> is empty or when the resolved value is not callable.
        /// </exception>
        public CompiledScript BindGlobalFunctionPath(ReadOnlySpan<object> keys)
        {
            if (keys.Length == 0)
            {
                throw new ArgumentException("Global function path cannot be empty.", nameof(keys));
            }

            return BindFunction(Globals.Get(keys));
        }

        /// <summary>
        /// Prepares a caller-owned nested global function path once and returns an executable handle
        /// for repeated calls.
        /// </summary>
        /// <param name="keys">The global-table key path to resolve.</param>
        /// <returns>An executable handle for the current nested global value.</returns>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="keys"/> is empty or when the resolved value is not callable.
        /// </exception>
        public CompiledScript PrepareGlobalFunctionPath(ReadOnlySpan<object> keys)
        {
            return BindGlobalFunctionPath(keys);
        }

        /// <summary>
        /// Validates that a compiled handle target belongs to this script and can be called.
        /// </summary>
        /// <param name="function">The function or callable value to validate.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="function"/> is null.
        /// </exception>
        /// <exception cref="ArgumentException">
        /// Thrown when <paramref name="function"/> is not directly callable and has no callable
        /// <c>__call</c> metamethod.
        /// </exception>
        internal void ValidateCompiledScriptTarget(LuaValue function)
        {
            this.CheckScriptOwnership(function);

            if (!IsDirectCallTarget(function))
            {
                try
                {
                    _ = GetCallableMetamethodOrThrow(function);
                }
                catch (ScriptRuntimeException ex)
                {
                    throw new ArgumentException(
                        "function is not a function and has no __call metamethod.",
                        nameof(function),
                        ex
                    );
                }
            }
        }

        /// <summary>
        /// Executes a resolved callable handle without re-running the public call dispatcher when
        /// the handle is a Lua function.
        /// </summary>
        internal LuaValue ExecuteCompiledFunction(LuaValue function)
        {
            this.CheckScriptOwnership(function);
            return ExecuteTrustedCompiledFunction(function);
        }

        /// <summary>
        /// Executes a resolved callable handle with one argument.
        /// </summary>
        internal LuaValue ExecuteCompiledFunction(LuaValue function, LuaValue arg)
        {
            this.CheckScriptOwnership(function);
            return ExecuteTrustedCompiledFunction(function, arg);
        }

        /// <summary>
        /// Executes a resolved callable handle with two arguments.
        /// </summary>
        internal LuaValue ExecuteCompiledFunction(LuaValue function, LuaValue arg1, LuaValue arg2)
        {
            this.CheckScriptOwnership(function);
            return ExecuteTrustedCompiledFunction(function, arg1, arg2);
        }

        /// <summary>
        /// Executes a resolved callable handle with three arguments.
        /// </summary>
        internal LuaValue ExecuteCompiledFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3
        )
        {
            this.CheckScriptOwnership(function);
            return ExecuteTrustedCompiledFunction(function, arg1, arg2, arg3);
        }

        /// <summary>
        /// Executes a resolved callable handle with four arguments.
        /// </summary>
        internal LuaValue ExecuteCompiledFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4
        )
        {
            this.CheckScriptOwnership(function);
            return ExecuteTrustedCompiledFunction(function, arg1, arg2, arg3, arg4);
        }

        /// <summary>
        /// Executes a resolved callable handle with five arguments.
        /// </summary>
        internal LuaValue ExecuteCompiledFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5
        )
        {
            this.CheckScriptOwnership(function);
            return ExecuteTrustedCompiledFunction(function, arg1, arg2, arg3, arg4, arg5);
        }

        /// <summary>
        /// Executes a resolved callable handle with six arguments.
        /// </summary>
        internal LuaValue ExecuteCompiledFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6
        )
        {
            this.CheckScriptOwnership(function);
            return ExecuteTrustedCompiledFunction(function, arg1, arg2, arg3, arg4, arg5, arg6);
        }

        /// <summary>
        /// Executes a resolved callable handle with seven arguments.
        /// </summary>
        internal LuaValue ExecuteCompiledFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6,
            LuaValue arg7
        )
        {
            this.CheckScriptOwnership(function);
            return ExecuteTrustedCompiledFunction(
                function,
                arg1,
                arg2,
                arg3,
                arg4,
                arg5,
                arg6,
                arg7
            );
        }

        /// <summary>
        /// Executes a resolved callable handle with caller-owned contiguous arguments.
        /// </summary>
        internal LuaValue ExecuteCompiledFunction(LuaValue function, ReadOnlySpan<LuaValue> args)
        {
            this.CheckScriptOwnership(function);
            return ExecuteTrustedCompiledFunction(function, args);
        }

        /// <summary>
        /// Executes a resolved callable handle with caller-owned contiguous CLR object arguments.
        /// </summary>
        internal LuaValue ExecuteCompiledFunction(LuaValue function, ReadOnlySpan<object> args)
        {
            this.CheckScriptOwnership(function);
            return ExecuteTrustedCompiledFunction(function, args);
        }

        /// <summary>
        /// Executes a handle-created callable after the handle creation path has already validated
        /// the stored function's ownership and callability.
        /// </summary>
        internal LuaValue ExecuteTrustedCompiledFunction(LuaValue function)
        {
            if (function.Type != DataType.Function)
            {
                return CallValues(function);
            }

            return ExecuteLuaFunctionWithoutArguments(function);
        }

        private LuaValue ExecuteLuaFunctionWithoutArguments(LuaValue function)
        {
            return _mainProcessor.CallFunctionWithoutArguments(function);
        }

        /// <summary>
        /// Executes a trusted handle-created callable with one caller-provided argument.
        /// </summary>
        internal LuaValue ExecuteTrustedCompiledFunction(LuaValue function, LuaValue arg)
        {
            this.CheckScriptOwnership(arg);

            if (function.Type != DataType.Function)
            {
                return CallValues(function, arg);
            }

            return _mainProcessor.Call(function, arg);
        }

        /// <summary>
        /// Executes a trusted handle-created callable with two caller-provided arguments.
        /// </summary>
        internal LuaValue ExecuteTrustedCompiledFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2
        )
        {
            this.CheckScriptOwnership(arg1);
            this.CheckScriptOwnership(arg2);

            if (function.Type != DataType.Function)
            {
                return CallValues(function, arg1, arg2);
            }

            return _mainProcessor.Call(function, arg1, arg2);
        }

        /// <summary>
        /// Executes a trusted handle-created callable with three caller-provided arguments.
        /// </summary>
        internal LuaValue ExecuteTrustedCompiledFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3
        )
        {
            this.CheckScriptOwnership(arg1);
            this.CheckScriptOwnership(arg2);
            this.CheckScriptOwnership(arg3);

            if (function.Type != DataType.Function)
            {
                return CallValues(function, arg1, arg2, arg3);
            }

            return _mainProcessor.Call(function, arg1, arg2, arg3);
        }

        /// <summary>
        /// Executes a trusted handle-created callable with four caller-provided arguments.
        /// </summary>
        internal LuaValue ExecuteTrustedCompiledFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4
        )
        {
            this.CheckScriptOwnership(arg1);
            this.CheckScriptOwnership(arg2);
            this.CheckScriptOwnership(arg3);
            this.CheckScriptOwnership(arg4);

            if (function.Type != DataType.Function)
            {
                return CallValues(function, arg1, arg2, arg3, arg4);
            }

            return _mainProcessor.Call(function, arg1, arg2, arg3, arg4);
        }

        /// <summary>
        /// Executes a trusted handle-created callable with five caller-provided arguments.
        /// </summary>
        internal LuaValue ExecuteTrustedCompiledFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5
        )
        {
            this.CheckScriptOwnership(arg1);
            this.CheckScriptOwnership(arg2);
            this.CheckScriptOwnership(arg3);
            this.CheckScriptOwnership(arg4);
            this.CheckScriptOwnership(arg5);

            if (function.Type != DataType.Function)
            {
                return CallValues(function, arg1, arg2, arg3, arg4, arg5);
            }

            return _mainProcessor.Call(function, arg1, arg2, arg3, arg4, arg5);
        }

        /// <summary>
        /// Executes a trusted handle-created callable with six caller-provided arguments.
        /// </summary>
        internal LuaValue ExecuteTrustedCompiledFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6
        )
        {
            this.CheckScriptOwnership(arg1);
            this.CheckScriptOwnership(arg2);
            this.CheckScriptOwnership(arg3);
            this.CheckScriptOwnership(arg4);
            this.CheckScriptOwnership(arg5);
            this.CheckScriptOwnership(arg6);

            if (function.Type != DataType.Function)
            {
                return CallValues(function, arg1, arg2, arg3, arg4, arg5, arg6);
            }

            return _mainProcessor.Call(function, arg1, arg2, arg3, arg4, arg5, arg6);
        }

        /// <summary>
        /// Executes a trusted handle-created callable with seven caller-provided arguments.
        /// </summary>
        internal LuaValue ExecuteTrustedCompiledFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6,
            LuaValue arg7
        )
        {
            this.CheckScriptOwnership(arg1);
            this.CheckScriptOwnership(arg2);
            this.CheckScriptOwnership(arg3);
            this.CheckScriptOwnership(arg4);
            this.CheckScriptOwnership(arg5);
            this.CheckScriptOwnership(arg6);
            this.CheckScriptOwnership(arg7);

            if (function.Type != DataType.Function)
            {
                return CallValues(function, arg1, arg2, arg3, arg4, arg5, arg6, arg7);
            }

            return _mainProcessor.Call(function, arg1, arg2, arg3, arg4, arg5, arg6, arg7);
        }

        /// <summary>
        /// Executes a trusted handle-created callable with caller-owned contiguous arguments.
        /// </summary>
        internal LuaValue ExecuteTrustedCompiledFunction(
            LuaValue function,
            ReadOnlySpan<LuaValue> args
        )
        {
            this.CheckScriptOwnership(args);

            if (function.Type != DataType.Function)
            {
                return CallValues(function, args);
            }

            switch (args.Length)
            {
                case 0:
                    return ExecuteTrustedCompiledFunction(function);
                case 1:
                    return _mainProcessor.Call(function, args[0]);
                case 2:
                    return _mainProcessor.Call(function, args[0], args[1]);
                case 3:
                    return _mainProcessor.Call(function, args[0], args[1], args[2]);
                case 4:
                    return _mainProcessor.Call(function, args[0], args[1], args[2], args[3]);
                case 5:
                    return _mainProcessor.Call(
                        function,
                        args[0],
                        args[1],
                        args[2],
                        args[3],
                        args[4]
                    );
                case 6:
                    return _mainProcessor.Call(
                        function,
                        args[0],
                        args[1],
                        args[2],
                        args[3],
                        args[4],
                        args[5]
                    );
                case 7:
                    return _mainProcessor.Call(
                        function,
                        args[0],
                        args[1],
                        args[2],
                        args[3],
                        args[4],
                        args[5],
                        args[6]
                    );
                default:
                    return _mainProcessor.Call(function, args);
            }
        }

        /// <summary>
        /// Executes a trusted handle-created callable with caller-owned contiguous CLR object arguments.
        /// </summary>
        internal LuaValue ExecuteTrustedCompiledFunction(
            LuaValue function,
            ReadOnlySpan<object> args
        )
        {
            if (function.Type != DataType.Function)
            {
                return CallObjectArguments(function, args);
            }

            switch (args.Length)
            {
                case 0:
                    return ExecuteTrustedCompiledFunction(function);
                case 1:
                    return ExecuteTrustedCompiledFunction(
                        function,
                        LuaValue.FromObject(this, args[0])
                    );
                case 2:
                    return ExecuteTrustedCompiledFunction(
                        function,
                        LuaValue.FromObject(this, args[0]),
                        LuaValue.FromObject(this, args[1])
                    );
                case 3:
                    return ExecuteTrustedCompiledFunction(
                        function,
                        LuaValue.FromObject(this, args[0]),
                        LuaValue.FromObject(this, args[1]),
                        LuaValue.FromObject(this, args[2])
                    );
                case 4:
                    return ExecuteTrustedCompiledFunction(
                        function,
                        LuaValue.FromObject(this, args[0]),
                        LuaValue.FromObject(this, args[1]),
                        LuaValue.FromObject(this, args[2]),
                        LuaValue.FromObject(this, args[3])
                    );
                case 5:
                    return ExecuteTrustedCompiledFunction(
                        function,
                        LuaValue.FromObject(this, args[0]),
                        LuaValue.FromObject(this, args[1]),
                        LuaValue.FromObject(this, args[2]),
                        LuaValue.FromObject(this, args[3]),
                        LuaValue.FromObject(this, args[4])
                    );
                case 6:
                    return ExecuteTrustedCompiledFunction(
                        function,
                        LuaValue.FromObject(this, args[0]),
                        LuaValue.FromObject(this, args[1]),
                        LuaValue.FromObject(this, args[2]),
                        LuaValue.FromObject(this, args[3]),
                        LuaValue.FromObject(this, args[4]),
                        LuaValue.FromObject(this, args[5])
                    );
                case 7:
                    return ExecuteTrustedCompiledFunction(
                        function,
                        LuaValue.FromObject(this, args[0]),
                        LuaValue.FromObject(this, args[1]),
                        LuaValue.FromObject(this, args[2]),
                        LuaValue.FromObject(this, args[3]),
                        LuaValue.FromObject(this, args[4]),
                        LuaValue.FromObject(this, args[5]),
                        LuaValue.FromObject(this, args[6])
                    );
            }

            using PooledResource<LuaValue[]> pooled = DynValueArrayPool.Get(
                args.Length,
                out LuaValue[] convertedArgs
            );
            for (int i = 0; i < args.Length; i++)
            {
                convertedArgs[i] = LuaValue.FromObject(this, args[i]);
            }

            return ExecuteTrustedCompiledFunction(function, convertedArgs.AsSpan(0, args.Length));
        }

        private LuaValue LoadStringCore(
            string code,
            Table globalTable = null,
            string codeFriendlyName = null,
            bool skipCompilationCacheLookup = false
        )
        {
            if (code == null)
            {
                throw new ArgumentNullException(nameof(code));
            }

            this.CheckScriptOwnership(globalTable);

            if (code.StartsWith(StringModule.Base64DumpHeader, StringComparison.Ordinal))
            {
                CheckBinaryChunkAccess();
                code = code.Substring(StringModule.Base64DumpHeader.Length);
                byte[] data = Convert.FromBase64String(code);
                using MemoryStream ms = new(data);
                return LoadStream(ms, globalTable, codeFriendlyName);
            }

            LuaCompatibilityVersion compatibilityVersion = Options.CompatibilityVersion;

            // Try to use cached compilation if available. Named chunks must match by name
            // because emitted bytecode stores SourceRef instances for diagnostics.
            if (
                !skipCompilationCacheLookup
                && _compilationCache != null
                && _compilationCache.TryGet(
                    code,
                    compatibilityVersion,
                    codeFriendlyName,
                    out Execution.CachedChunk cached
                )
            )
            {
                // Cache hit: reuse the previously compiled bytecode
                // The SourceCode is already in _sources at cached.SourceId
                // Just create a new closure pointing to the cached entry point
                return MakeClosure(cached._entryPointAddress, globalTable ?? _globalTable);
            }

            string chunkName = codeFriendlyName
                ?? ZString.Concat("chunk_", _sources.Count.ToString(CultureInfo.InvariantCulture));

            SourceCode source = new(codeFriendlyName ?? chunkName, code, _sources.Count, this);

            _sources.Add(source);

            int address = LoaderFast.LoadChunk(this, source, _byteCode);

            SignalSourceCodeChange(source);
            SignalByteCodeChange();

            // Store in cache for future reuse. Anonymous chunks use a null name key so
            // repeated anonymous loads continue to share the generated first source.
            if (_compilationCache != null)
            {
                _compilationCache.Store(
                    code,
                    compatibilityVersion,
                    codeFriendlyName,
                    address,
                    source.SourceId
                );
            }

            return MakeClosure(address, globalTable ?? _globalTable);
        }

        /// <summary>
        /// Loads a Lua/NovaSharp script from a System.IO.Stream. NOTE: This will *NOT* close the stream!
        /// </summary>
        /// <param name="stream">The stream containing code.</param>
        /// <param name="globalTable">The global table to bind to this chunk.</param>
        /// <param name="codeFriendlyName">Name of the code - used to report errors, etc.</param>
        /// <returns>
        /// A LuaValue containing a function which will execute the loaded code.
        /// </returns>
        public LuaValue LoadStream(
            Stream stream,
            Table globalTable = null,
            string codeFriendlyName = null
        )
        {
            LoadStreamGuardState state = new(this, stream, globalTable, codeFriendlyName);
            return ExecuteWithCompatibilityGuard(state, LoadStreamGuardAction);
        }

        /// <summary>
        /// Compiles a Lua/NovaSharp script from a System.IO.Stream and returns an executable handle.
        /// NOTE: This will *NOT* close the stream!
        /// </summary>
        /// <param name="stream">The stream containing code.</param>
        /// <param name="globalTable">The global table to bind to this chunk.</param>
        /// <param name="codeFriendlyName">Name of the code - used to report errors, etc.</param>
        /// <returns>A compiled handle that can be executed repeatedly without retaining the stream.</returns>
        public CompiledScript CompileStream(
            Stream stream,
            Table globalTable = null,
            string codeFriendlyName = null
        )
        {
            return new CompiledScript(this, LoadStream(stream, globalTable, codeFriendlyName));
        }

        /// <summary>
        /// Prepares a Lua/NovaSharp script from a System.IO.Stream for repeated execution.
        /// NOTE: This will *NOT* close the stream!
        /// </summary>
        /// <param name="stream">The stream containing code.</param>
        /// <param name="globalTable">The global table to bind to this chunk.</param>
        /// <param name="codeFriendlyName">Name of the code - used to report errors, etc.</param>
        /// <returns>A prepared handle that can be executed repeatedly without retaining the stream.</returns>
        public CompiledScript PrepareStream(
            Stream stream,
            Table globalTable = null,
            string codeFriendlyName = null
        )
        {
            return CompileStream(stream, globalTable, codeFriendlyName);
        }

        private LuaValue LoadStreamCore(
            Stream stream,
            Table globalTable = null,
            string codeFriendlyName = null
        )
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            this.CheckScriptOwnership(globalTable);

            using UndisposableStream codeStream = new(stream);

            if (!Processor.IsDumpStream(codeStream))
            {
                using StreamReader sr = new(codeStream);
                string scriptCode = sr.ReadToEnd();
                return LoadString(scriptCode, globalTable, codeFriendlyName);
            }

            CheckBinaryChunkAccess();
            return LoadDumpStreamCore(
                codeStream,
                globalTable,
                codeFriendlyName,
                requireExactEnd: false
            );
        }

        /// <summary>
        /// Loads a precompiled binary chunk from a stream and returns its root closure.
        /// </summary>
        internal LuaValue LoadBinaryStream(
            Stream stream,
            Table globalTable = null,
            string codeFriendlyName = null
        )
        {
            LoadStreamGuardState state = new(this, stream, globalTable, codeFriendlyName);
            return ExecuteWithCompatibilityGuard(state, LoadBinaryGuardAction);
        }

        /// <summary>
        /// Compiles a precompiled binary chunk into a reusable executable handle.
        /// </summary>
        internal CompiledScript CompileBinaryStream(Stream stream, string codeFriendlyName = null)
        {
            return new CompiledScript(this, LoadBinaryStream(stream, null, codeFriendlyName));
        }

        private LuaValue LoadBinaryStreamCore(
            Stream stream,
            Table globalTable = null,
            string codeFriendlyName = null
        )
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            this.CheckScriptOwnership(globalTable);
            CheckBinaryChunkAccess();

            using UndisposableStream codeStream = new(stream);

            if (!Processor.IsDumpStream(codeStream))
            {
                throw new SyntaxErrorException("Not a NovaSharp chunk");
            }

            return LoadDumpStreamCore(
                codeStream,
                globalTable,
                codeFriendlyName,
                requireExactEnd: true
            );
        }

        private LuaValue LoadDumpStreamCore(
            Stream codeStream,
            Table globalTable,
            string codeFriendlyName,
            bool requireExactEnd
        )
        {
            int sourceId = _sources.Count;
            string chunkName = codeFriendlyName
                ?? ZString.Concat("dump_", sourceId.ToString(CultureInfo.InvariantCulture));

            SourceCode source = new(
                codeFriendlyName ?? chunkName,
                ZString.Concat("-- This script was decoded from a binary dump - dump_", sourceId),
                sourceId,
                this
            );

            int address;
            bool hasUpValues = false;
            try
            {
                address = _mainProcessor.Undump(
                    codeStream,
                    sourceId,
                    globalTable ?? _globalTable,
                    out hasUpValues,
                    requireExactEnd
                );
            }
            catch (EndOfStreamException ex)
            {
                throw new SyntaxErrorException("Truncated NovaSharp chunk.", ex);
            }
            catch (IOException ex)
            {
                throw new SyntaxErrorException(
                    ZString.Concat("Invalid NovaSharp chunk: ", ex.Message),
                    ex
                );
            }
            catch (ArgumentException ex)
            {
                throw new SyntaxErrorException(ex.Message, ex);
            }

            _sources.Add(source);
            SignalSourceCodeChange(source);
            SignalByteCodeChange();

            if (hasUpValues)
            {
                return MakeClosure(address, globalTable ?? _globalTable);
            }

            return MakeClosure(address);
        }

        /// <summary>
        /// Throws when sandbox options deny loading precompiled binary chunks.
        /// </summary>
        internal void CheckBinaryChunkAccess()
        {
            Sandboxing.SandboxOptions sandbox = Options.Sandbox;
            if (sandbox == null || sandbox.AllowBinaryChunks)
            {
                return;
            }

            ReleaseDeferredValueStackSlots();
            throw new Sandboxing.SandboxViolationException(
                Sandboxing.SandboxViolationType.FunctionAccessDenied,
                "load"
            );
        }

        /// <summary>
        /// Dumps on the specified stream.
        /// </summary>
        /// <param name="function">The function.</param>
        /// <param name="stream">The stream.</param>
        /// <exception cref="System.ArgumentException">
        /// function arg is not a function!
        /// or
        /// stream is readonly!
        /// or
        /// function arg has upvalues other than _ENV
        /// </exception>
        public void Dump(LuaValue function, Stream stream)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            this.CheckScriptOwnership(function);

            if (function.Type != DataType.Function)
            {
                throw new ArgumentException("function arg is not a function!");
            }

            if (!stream.CanWrite)
            {
                throw new ArgumentException("stream is readonly!");
            }

            Closure.UpValuesType upvaluesType = function.Function.CapturedUpValuesType;

            if (upvaluesType == Closure.UpValuesType.Closure)
            {
                throw new ArgumentException("function arg has upvalues other than _ENV");
            }

            using (UndisposableStream outStream = new(stream))
            {
                _mainProcessor.Dump(
                    outStream,
                    function.Function.EntryPointByteCodeLocation,
                    upvaluesType == Closure.UpValuesType.Environment
                );
            }
        }

        /// <summary>
        /// Loads a string containing a Lua/NovaSharp script.
        /// </summary>
        /// <param name="filename">The code.</param>
        /// <param name="globalContext">The global table to bind to this chunk.</param>
        /// <param name="friendlyFilename">The filename to be used in error messages.</param>
        /// <returns>
        /// A LuaValue containing a function which will execute the loaded code.
        /// </returns>
        public LuaValue LoadFile(
            string filename,
            Table globalContext = null,
            string friendlyFilename = null
        )
        {
            object code = LoadFileContent(filename, globalContext, out string resolvedFilename);
            string chunkName = friendlyFilename ?? resolvedFilename;

            return LoadFileContent(code, globalContext, chunkName);
        }

        private object LoadFileContent(
            string filename,
            Table globalContext,
            out string resolvedFilename
        )
        {
            if (filename == null)
            {
                throw new ArgumentNullException(nameof(filename));
            }

            this.CheckScriptOwnership(globalContext);

            Table globals = globalContext ?? _globalTable;
            ReleaseDeferredValueStackSlots();
            resolvedFilename = ResolveFileNameWithLegacyFallback(
                Options.ScriptLoader,
                filename,
                globals
            );

            ReleaseDeferredValueStackSlots();
            return Options.ScriptLoader.LoadFile(resolvedFilename, globals);
        }

        private LuaValue LoadFileContent(object code, Table globalContext, string chunkName)
        {
            if (code is string s)
            {
                return LoadString(s, globalContext, chunkName);
            }
            else if (code is byte[] bytes)
            {
                using MemoryStream ms = new(bytes);
                return LoadStream(ms, globalContext, chunkName);
            }
            else if (code is Stream stream)
            {
                try
                {
                    return LoadStream(stream, globalContext, chunkName);
                }
                finally
                {
                    stream.Dispose();
                }
            }
            else
            {
                if (code == null)
                {
                    throw new InvalidCastException("Unexpected null from IScriptLoader.LoadFile");
                }
                else
                {
                    throw new InvalidCastException(
                        ZString.Concat(
                            "Unsupported return type from IScriptLoader.LoadFile : ",
                            code.GetType()
                        )
                    );
                }
            }
        }

        /// <summary>
        /// Compiles a Lua/NovaSharp script from a file and returns an executable handle.
        /// </summary>
        /// <param name="filename">The filename.</param>
        /// <param name="globalContext">The global table to bind to this chunk.</param>
        /// <param name="friendlyFilename">The filename to be used in error messages.</param>
        /// <returns>A compiled handle that can be executed repeatedly without reloading the file.</returns>
        public CompiledScript CompileFile(
            string filename,
            Table globalContext = null,
            string friendlyFilename = null
        )
        {
            return new CompiledScript(this, LoadFile(filename, globalContext, friendlyFilename));
        }

        /// <summary>
        /// Prepares a Lua/NovaSharp script from a file for repeated execution.
        /// </summary>
        /// <param name="filename">The filename.</param>
        /// <param name="globalContext">The global table to bind to this chunk.</param>
        /// <param name="friendlyFilename">The filename to be used in error messages.</param>
        /// <returns>A prepared handle that can be executed repeatedly without reloading the file.</returns>
        public CompiledScript PrepareFile(
            string filename,
            Table globalContext = null,
            string friendlyFilename = null
        )
        {
            return CompileFile(filename, globalContext, friendlyFilename);
        }

        /// <summary>
        /// Loads and executes a string containing a Lua/NovaSharp script.
        /// </summary>
        /// <param name="code">The code.</param>
        /// <param name="globalContext">The global context.</param>
        /// <param name="codeFriendlyName">Name of the code - used to report errors, etc. Also used by debuggers to locate the original source file.</param>
        /// <returns>
        /// A LuaValue containing the result of the processing of the loaded chunk.
        /// </returns>
        public LuaValue DoString(
            string code,
            Table globalContext = null,
            string codeFriendlyName = null
        )
        {
            if (TryExecuteCachedString(code, globalContext, codeFriendlyName, out LuaValue result))
            {
                return result;
            }

            LuaValue func = LoadString(code, globalContext, codeFriendlyName);
            return CallValues(func);
        }

        private bool TryExecuteCachedString(
            string code,
            Table globalContext,
            string codeFriendlyName,
            out LuaValue result
        )
        {
            result = LuaValue.Nil;

            if (_compilationCache == null)
            {
                return false;
            }

            if (code == null)
            {
                throw new ArgumentNullException(nameof(code));
            }

            this.CheckScriptOwnership(globalContext);

            if (code.StartsWith(StringModule.Base64DumpHeader, StringComparison.Ordinal))
            {
                return false;
            }

            if (
                !_compilationCache.TryGet(
                    code,
                    Options.CompatibilityVersion,
                    codeFriendlyName,
                    out Execution.CachedChunk cached
                )
            )
            {
                return false;
            }

            Table environment = globalContext ?? _globalTable;
            ClosureContext closureScope = new(LuaValue.FromTable(environment));

            result = _mainProcessor.CallChunk(cached._entryPointAddress, closureScope);
            return true;
        }

        /// <summary>
        /// Loads and executes a stream containing a Lua/NovaSharp script.
        /// </summary>
        /// <param name="stream">The stream.</param>
        /// <param name="globalContext">The global context.</param>
        /// <param name="codeFriendlyName">Name of the code - used to report errors, etc. Also used by debuggers to locate the original source file.</param>
        /// <returns>
        /// A LuaValue containing the result of the processing of the loaded chunk.
        /// </returns>
        public LuaValue DoStream(
            Stream stream,
            Table globalContext = null,
            string codeFriendlyName = null
        )
        {
            LuaValue func = LoadStream(stream, globalContext, codeFriendlyName);
            return CallValues(func);
        }

        /// <summary>
        /// Loads and executes a file containing a Lua/NovaSharp script.
        /// </summary>
        /// <param name="filename">The filename.</param>
        /// <param name="globalContext">The global context.</param>
        /// <param name="codeFriendlyName">Name of the code - used to report errors, etc. Also used by debuggers to locate the original source file.</param>
        /// <returns>
        /// A LuaValue containing the result of the processing of the loaded chunk.
        /// </returns>
        public LuaValue DoFile(
            string filename,
            Table globalContext = null,
            string codeFriendlyName = null
        )
        {
            object code = LoadFileContent(filename, globalContext, out string resolvedFilename);
            string chunkName = codeFriendlyName ?? resolvedFilename;

            if (code is string source)
            {
                if (TryExecuteCachedString(source, globalContext, chunkName, out LuaValue result))
                {
                    return result;
                }

                LuaValue stringFunc = LoadStringSkippingCompilationCacheLookup(
                    source,
                    globalContext,
                    chunkName
                );
                return CallValues(stringFunc);
            }

            LuaValue func = LoadFileContent(code, globalContext, chunkName);
            return CallValues(func);
        }

        /// <summary>
        /// Runs the specified file with all possible defaults for quick experimenting.
        /// </summary>
        /// <param name="filename">The filename.</param>
        /// A LuaValue containing the result of the processing of the executed script.
        public static LuaValue RunFile(string filename)
        {
            Script s = new();
            return s.DoFile(filename);
        }

        /// <summary>
        /// Runs the specified code with all possible defaults for quick experimenting.
        /// </summary>
        /// <param name="code">The Lua/NovaSharp code.</param>
        /// A LuaValue containing the result of the processing of the executed script.
        public static LuaValue RunString(string code)
        {
            Script s = new();
            return s.DoString(code);
        }

        /// <summary>
        /// Executes an action with compatibility guard - wraps exceptions with compatibility context.
        /// </summary>
        private T ExecuteWithCompatibilityGuard<T>(Func<T> action)
        {
            try
            {
                return action();
            }
            catch (InterpreterException ex) when (Processor.IsOutermostSynchronousEntry)
            {
                ex.AppendCompatibilityContext(this);
                throw;
            }
        }

        /// <summary>
        /// Executes an action with compatibility guard and state - avoids closure allocation.
        /// </summary>
        private TResult ExecuteWithCompatibilityGuard<TState, TResult>(
            TState state,
            Func<TState, TResult> action
        )
        {
            try
            {
                return action(state);
            }
            catch (InterpreterException ex) when (Processor.IsOutermostSynchronousEntry)
            {
                ex.AppendCompatibilityContext(this);
                throw;
            }
        }

        private void ExecuteWithCompatibilityGuard(Action action)
        {
            ExecuteWithCompatibilityGuard(() =>
            {
                action();
                return 0;
            });
        }

        /// <summary>
        /// Builds the Lua frame that calls an iterator metamethod and adjusts its results.
        /// </summary>
        internal Closure CreateIteratorMetamethodDispatcher()
        {
            const string name = "iterator metamethod";
            using (_byteCode.EnterSource(SourceRef.GetClrLocation()))
            {
                SymbolRef metamethod = SymbolRef.Local("metamethod", 0);
                SymbolRef subject = SymbolRef.Local(
                    "subject",
                    CallStackItem.IteratorDispatcherSubjectSlot
                );
                SymbolRef normalize = SymbolRef.Local("normalize", 2);
                SymbolRef origin = SymbolRef.Local(
                    "origin",
                    CallStackItem.IteratorDispatcherOriginSlot
                );
                RuntimeScopeFrame scope = new()
                {
                    ToFirstBlock = CallStackItem.IteratorDispatcherOriginSlot,
                };
                scope.DebugSymbols.Add(metamethod);
                scope.DebugSymbols.Add(subject);
                scope.DebugSymbols.Add(normalize);
                scope.DebugSymbols.Add(origin);

                InstructionRef meta = _byteCode.EmitMeta(name, IteratorDispatcherMetadata);
                int entryPoint = _byteCode.GetJumpPointForNextInstruction();
                _byteCode.EmitBeginFn(scope);
                _byteCode.EmitArgs(metamethod, subject, normalize, origin);
                _byteCode.EmitLoad(normalize);
                _byteCode.EmitLoad(metamethod);
                _byteCode.EmitLoad(subject);
                _byteCode.EmitCall(1, debugName: null);
                _byteCode.EmitCall(1, debugName: null);
                _byteCode.EmitRet(1);
                meta.NumVal = _byteCode.GetJumpPointForNextInstruction() - entryPoint;

                SignalByteCodeChange();
                return MakeClosure(entryPoint).Function;
            }
        }

        /// <summary>
        /// Gets a VM frame that executes a closer and its tail requests before discarding results.
        /// </summary>
        internal LuaValue GetCloseMetamethodDispatcher()
        {
            return LuaValue.NewClosure(
                CloseMetamethodDispatchers.GetValue(this, static script =>
                    script.CreateMetamethodDispatcher(Metamethods.Close, resultCount: 0)
                )
            );
        }

        /// <summary>
        /// Invokes a two-argument Lua standard library callback synchronously. CLR callbacks run
        /// through a VM frame so protected calls and continuations complete before the result is
        /// consumed.
        /// </summary>
        internal LuaValue CallLibraryCallback(
            in LuaValue function,
            in LuaValue first,
            in LuaValue second
        )
        {
            ValidateLibraryCallbackOwnership(function, first, second);
            if (function.Type == DataType.Function)
            {
                return _mainProcessor.CallLibraryFunction(function, first, second);
            }

            return CallLibraryCallbackChained(function, first, second);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallLibraryCallbackChained(
            in LuaValue function,
            in LuaValue first,
            in LuaValue second
        )
        {
            LuaValue closure = LuaValue.NewClosure(
                LibraryCallbackDispatchers.GetValue(this, static script =>
                    script.CreateMetamethodDispatcher("library callback", resultCount: 1)
                )
            );
            return _mainProcessor.CallLibraryFunction(closure, function, first, second);
        }

        /// <summary>
        /// Invokes a three-argument Lua standard library callback synchronously. CLR callbacks run
        /// through a VM frame so protected calls and continuations complete before the result is
        /// consumed.
        /// </summary>
        internal LuaValue CallLibraryCallback(
            in LuaValue function,
            in LuaValue first,
            in LuaValue second,
            in LuaValue third
        )
        {
            ValidateLibraryCallbackOwnership(function, first, second, third);
            if (function.Type == DataType.Function)
            {
                return _mainProcessor.CallLibraryFunction(function, first, second, third);
            }

            return CallLibraryCallbackChained(function, first, second, third);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallLibraryCallbackChained(
            in LuaValue function,
            in LuaValue first,
            in LuaValue second,
            in LuaValue third
        )
        {
            LuaValue closure = LuaValue.NewClosure(
                LibraryCallbackDispatchers.GetValue(this, static script =>
                    script.CreateMetamethodDispatcher("library callback", resultCount: 1)
                )
            );
            return _mainProcessor.CallLibraryFunction(closure, function, first, second, third);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ValidateLibraryCallbackOwnership(
            in LuaValue function,
            in LuaValue first,
            in LuaValue second
        )
        {
            this.CheckScriptOwnership(function);
            this.CheckScriptOwnership(first);
            this.CheckScriptOwnership(second);
        }

        /// <summary>
        /// Validates that the arguments handed to a classic-library callback belong to this script.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void ValidateLibraryCallOwnership(in LuaValue function, in LuaValue arg)
        {
            this.CheckScriptOwnership(function);
            this.CheckScriptOwnership(arg);
        }

        /// <summary>
        /// Validates that the arguments handed to a classic-library callback belong to this script.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void ValidateLibraryCallOwnership(
            in LuaValue function,
            in LuaValue arg1,
            in LuaValue arg2
        )
        {
            this.CheckScriptOwnership(function);
            this.CheckScriptOwnership(arg1);
            this.CheckScriptOwnership(arg2);
        }

        /// <summary>
        /// Validates that the arguments handed to a classic-library callback belong to this script.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void ValidateLibraryCallOwnership(
            in LuaValue function,
            in LuaValue arg1,
            in LuaValue arg2,
            in LuaValue arg3
        )
        {
            this.CheckScriptOwnership(function);
            this.CheckScriptOwnership(arg1);
            this.CheckScriptOwnership(arg2);
            this.CheckScriptOwnership(arg3);
        }

        /// <summary>
        /// Validates that the arguments handed to a classic-library callback belong to this script.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void ValidateLibraryCallOwnership(
            in LuaValue function,
            in LuaValue arg1,
            in LuaValue arg2,
            in LuaValue arg3,
            in LuaValue arg4
        )
        {
            this.CheckScriptOwnership(function);
            this.CheckScriptOwnership(arg1);
            this.CheckScriptOwnership(arg2);
            this.CheckScriptOwnership(arg3);
            this.CheckScriptOwnership(arg4);
        }

        /// <summary>
        /// Validates that the arguments handed to a classic-library callback belong to this script.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void ValidateLibraryCallOwnership(
            in LuaValue function,
            ReadOnlySpan<LuaValue> args
        )
        {
            this.CheckScriptOwnership(function);
            this.CheckScriptOwnership(args);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private void ValidateLibraryCallbackOwnership(
            in LuaValue function,
            in LuaValue first,
            in LuaValue second,
            in LuaValue third
        )
        {
            this.CheckScriptOwnership(function);
            this.CheckScriptOwnership(first);
            this.CheckScriptOwnership(second);
            this.CheckScriptOwnership(third);
        }

        private Closure CreateMetamethodDispatcher(string name, int resultCount)
        {
            using (_byteCode.EnterSource(SourceRef.GetClrLocation()))
            {
                SymbolRef metamethod = SymbolRef.Local("metamethod", 0);
                SymbolRef arguments = SymbolRef.Local(WellKnownSymbols.VARARGS, 1);
                RuntimeScopeFrame scope = new() { ToFirstBlock = 1 };
                scope.DebugSymbols.Add(metamethod);
                scope.DebugSymbols.Add(arguments);

                InstructionRef meta = _byteCode.EmitMeta(name, HiddenMetamethodDispatcherMetadata);
                int entryPoint = _byteCode.GetJumpPointForNextInstruction();
                _byteCode.EmitBeginFn(scope);
                _byteCode.EmitArgs(metamethod, arguments);
                _byteCode.EmitLoad(metamethod);
                _byteCode.EmitLoad(arguments);
                _byteCode.EmitCall(1, debugName: null);
                _byteCode.EmitRet(resultCount);
                meta.NumVal = _byteCode.GetJumpPointForNextInstruction() - entryPoint;

                SignalByteCodeChange();
                return MakeClosure(entryPoint).Function;
            }
        }

        internal bool IsIteratorMetamethodDispatcher(int entryPoint) =>
            HasDispatcherMetadata(entryPoint, IteratorDispatcherMetadata);

        internal bool IsHiddenMetamethodDispatcher(int entryPoint) =>
            HasDispatcherMetadata(entryPoint, HiddenMetamethodDispatcherMetadata);

        private bool HasDispatcherMetadata(int entryPoint, OpCodeMetadataType kind)
        {
            int metadataPoint = entryPoint - 1;
            if ((uint)metadataPoint >= (uint)_byteCode.Code.Count)
            {
                return false;
            }

            Instruction metadata = _byteCode.Code[metadataPoint];
            return metadata.OpCode == OpCode.Meta
                && metadata.NumVal2 == (int)kind
                && metadata.SourceCodeRef == SourceRef.GetClrLocation();
        }

        private LuaValue MakeClosure(int address, Table envTable = null)
        {
            this.CheckScriptOwnership(envTable);
            Closure c;

            if (envTable == null)
            {
                bool hasMeta = _mainProcessor.TryFindMeta(ref address, out Instruction meta);

                // if we find the meta for a new chunk, we use the value in the meta for the _ENV upvalue
                if (hasMeta && (meta.NumVal2 == (int)OpCodeMetadataType.ChunkEntrypoint))
                {
                    c = new Closure(this, address, _byteCode.GetInstructionValue(address));
                }
                else
                {
                    c = new Closure(
                        this,
                        address,
                        Array.Empty<SymbolRef>(),
                        Array.Empty<Execution.Scopes.UpvalueCell>()
                    );
                }
            }
            else
            {
                c = new Closure(this, address, LuaValue.FromTable(envTable));
            }

            return LuaValue.NewClosure(c);
        }

        /// <summary>
        /// Calls the specified function.
        /// </summary>
        /// <summary>
        /// Calls a function from a classic-library callback. Errors from the call stay inside the
        /// running Lua callback chain, so coroutine close handlers remain deferred.
        /// </summary>
        internal LuaValue CallLibraryValues(in LuaValue function)
        {
            if (!CallableResolvesToLuaFunction(function))
            {
                return CallValues(function);
            }

            using (_mainProcessor.ActiveProcessor.EnterLibraryCallBoundary())
            {
                return CallValues(function);
            }
        }

        /// <summary>
        /// Resolves a metamethod on a value without invoking it.
        /// </summary>
        /// <param name="value">Value whose metatable is searched.</param>
        /// <param name="metamethod">Metamethod event name.</param>
        /// <param name="resolvedMetamethod">Resolved metamethod, or nil when absent.</param>
        /// <returns><see langword="true"/> when the metamethod exists.</returns>
        internal bool TryGetMetamethod(
            in LuaValue value,
            string metamethod,
            out LuaValue resolvedMetamethod
        )
        {
            return _mainProcessor.TryGetMetamethod(value, metamethod, out resolvedMetamethod);
        }

        /// <summary>
        /// Determines whether a value resolves to a Lua function through its <c>__call</c> chain.
        /// </summary>
        internal bool CallableResolvesToLuaFunction(in LuaValue function)
        {
            // Match CallChainedNonFunction: at most nine non-direct __call links.
            LuaValue candidate = function;
            for (int links = 0; links < 9; links++)
            {
                if (candidate.Type == DataType.Function)
                {
                    return true;
                }

                if (candidate.Type == DataType.ClrFunction)
                {
                    return false;
                }

                if (
                    !_mainProcessor.TryGetMetamethod(
                        candidate,
                        Metamethods.Call,
                        out LuaValue metamethod
                    )
                    || metamethod.IsNil
                    || !CanCallMetamethod(metamethod)
                )
                {
                    return false;
                }

                candidate = metamethod;
            }

            return candidate.Type == DataType.Function;
        }

        /// <summary>
        /// Calls a one-argument function from a classic-library callback.
        /// </summary>
        internal LuaValue CallLibraryValues(in LuaValue function, in LuaValue arg)
        {
            if (function.Type == DataType.Function)
            {
                ValidateLibraryCallOwnership(function, arg);
                return _mainProcessor.CallLibraryFunction(
                    function,
                    arg,
                    reuseInstructionBudget: false
                );
            }

            return CallLibraryValuesNonLuaFunction(function, arg);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallLibraryValuesNonLuaFunction(in LuaValue function, in LuaValue arg)
        {
            if (!CallableResolvesToLuaFunction(function))
            {
                return CallValues(function, arg);
            }

            using (_mainProcessor.ActiveProcessor.EnterLibraryCallBoundary())
            {
                return CallValues(function, arg);
            }
        }

        /// <summary>
        /// Calls a function with a span of arguments from a classic-library callback.
        /// </summary>
        internal LuaValue CallLibraryValues(in LuaValue function, ReadOnlySpan<LuaValue> args)
        {
            if (function.Type == DataType.Function)
            {
                ValidateLibraryCallOwnership(function, args);
                return _mainProcessor.CallLibraryFunction(
                    function,
                    args,
                    reuseInstructionBudget: false
                );
            }

            return CallLibraryValuesCallable(function, args);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallLibraryValuesCallable(
            in LuaValue function,
            ReadOnlySpan<LuaValue> args
        )
        {
            if (!CallableResolvesToLuaFunction(function))
            {
                return CallValues(function, args);
            }

            using (_mainProcessor.ActiveProcessor.EnterLibraryCallBoundary())
            {
                return CallValues(function, args);
            }
        }

        /// <summary>
        /// Calls a two-argument function from a classic-library callback.
        /// </summary>
        internal LuaValue CallLibraryValues(
            in LuaValue function,
            in LuaValue arg1,
            in LuaValue arg2
        )
        {
            if (function.Type == DataType.Function)
            {
                ValidateLibraryCallOwnership(function, arg1, arg2);
                return _mainProcessor.CallLibraryFunction(
                    function,
                    arg1,
                    arg2,
                    reuseInstructionBudget: false
                );
            }

            return CallLibraryValuesCallable(function, arg1, arg2);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallLibraryValuesCallable(
            in LuaValue function,
            in LuaValue arg1,
            in LuaValue arg2
        )
        {
            if (!CallableResolvesToLuaFunction(function))
            {
                return CallValues(function, arg1, arg2);
            }

            using (_mainProcessor.ActiveProcessor.EnterLibraryCallBoundary())
            {
                return CallValues(function, arg1, arg2);
            }
        }

        /// <summary>
        /// Calls a three-argument function from a classic-library callback.
        /// </summary>
        internal LuaValue CallLibraryValues(
            in LuaValue function,
            in LuaValue arg1,
            in LuaValue arg2,
            in LuaValue arg3
        )
        {
            if (function.Type == DataType.Function)
            {
                ValidateLibraryCallOwnership(function, arg1, arg2, arg3);
                return _mainProcessor.CallLibraryFunction(
                    function,
                    arg1,
                    arg2,
                    arg3,
                    reuseInstructionBudget: false
                );
            }

            return CallLibraryValuesCallable(function, arg1, arg2, arg3);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallLibraryValuesCallable(
            in LuaValue function,
            in LuaValue arg1,
            in LuaValue arg2,
            in LuaValue arg3
        )
        {
            if (!CallableResolvesToLuaFunction(function))
            {
                return CallValues(function, arg1, arg2, arg3);
            }

            using (_mainProcessor.ActiveProcessor.EnterLibraryCallBoundary())
            {
                return CallValues(function, arg1, arg2, arg3);
            }
        }

        /// <summary>
        /// Calls the specified function.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        internal LuaValue CallValues(in LuaValue function)
        {
            this.CheckScriptOwnership(function);
            return CallValuesValidated(function);
        }

        /// <summary>
        /// Calls a function whose ownership was already validated by the facade.
        /// </summary>
        internal LuaValue CallValuesValidated(in LuaValue function)
        {
            if (function.Type == DataType.Function)
            {
                return ExecuteLuaFunctionWithoutArguments(function);
            }

            return CallNonLuaFunction(function);
        }

        /// <summary>
        /// Calls the specified function with one argument.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called</param>
        /// <param name="arg">The argument to pass to the function.</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        internal LuaValue CallValues(in LuaValue function, in LuaValue arg)
        {
            this.CheckScriptOwnership(function);
            this.CheckScriptOwnership(arg);
            return CallValuesValidated(function, arg);
        }

        /// <summary>
        /// Calls a one-argument function whose ownership was already validated by the facade.
        /// </summary>
        internal LuaValue CallValuesValidated(in LuaValue function, in LuaValue arg)
        {
            if (function.Type != DataType.Function)
            {
                return CallNonLuaFunction(function, arg);
            }

            return _mainProcessor.Call(function, arg);
        }

        /// <summary>
        /// Calls the specified function with two arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called</param>
        /// <param name="arg1">The first argument to pass to the function.</param>
        /// <param name="arg2">The second argument to pass to the function.</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        internal LuaValue CallValues(LuaValue function, LuaValue arg1, LuaValue arg2)
        {
            this.CheckScriptOwnership(function);
            this.CheckScriptOwnership(arg1);
            this.CheckScriptOwnership(arg2);
            return CallValuesValidated(function, arg1, arg2);
        }

        /// <summary>
        /// Calls a two-argument function whose ownership was already validated by the facade.
        /// </summary>
        internal LuaValue CallValuesValidated(
            in LuaValue function,
            in LuaValue arg1,
            in LuaValue arg2
        )
        {
            if (function.Type != DataType.Function)
            {
                return CallNonLuaFunction(function, arg1, arg2);
            }

            return _mainProcessor.Call(function, arg1, arg2);
        }

        /// <summary>
        /// Calls the specified function with three arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called</param>
        /// <param name="arg1">The first argument to pass to the function.</param>
        /// <param name="arg2">The second argument to pass to the function.</param>
        /// <param name="arg3">The third argument to pass to the function.</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        internal LuaValue CallValues(LuaValue function, LuaValue arg1, LuaValue arg2, LuaValue arg3)
        {
            this.CheckScriptOwnership(function);
            this.CheckScriptOwnership(arg1);
            this.CheckScriptOwnership(arg2);
            this.CheckScriptOwnership(arg3);
            return CallValuesValidated(function, arg1, arg2, arg3);
        }

        /// <summary>
        /// Calls a three-argument function whose ownership was already validated by the facade.
        /// </summary>
        internal LuaValue CallValuesValidated(
            in LuaValue function,
            in LuaValue arg1,
            in LuaValue arg2,
            in LuaValue arg3
        )
        {
            if (function.Type != DataType.Function)
            {
                return CallNonLuaFunction(function, arg1, arg2, arg3);
            }

            return _mainProcessor.Call(function, arg1, arg2, arg3);
        }

        /// <summary>
        /// Calls the specified function with four arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called</param>
        /// <param name="arg1">The first argument to pass to the function.</param>
        /// <param name="arg2">The second argument to pass to the function.</param>
        /// <param name="arg3">The third argument to pass to the function.</param>
        /// <param name="arg4">The fourth argument to pass to the function.</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        internal LuaValue CallValues(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4
        )
        {
            this.CheckScriptOwnership(function);
            this.CheckScriptOwnership(arg1);
            this.CheckScriptOwnership(arg2);
            this.CheckScriptOwnership(arg3);
            this.CheckScriptOwnership(arg4);

            if (function.Type != DataType.Function)
            {
                return CallNonLuaFunction(function, arg1, arg2, arg3, arg4);
            }

            return _mainProcessor.Call(function, arg1, arg2, arg3, arg4);
        }

        /// <summary>
        /// Calls the specified function with five arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called</param>
        /// <param name="arg1">The first argument to pass to the function.</param>
        /// <param name="arg2">The second argument to pass to the function.</param>
        /// <param name="arg3">The third argument to pass to the function.</param>
        /// <param name="arg4">The fourth argument to pass to the function.</param>
        /// <param name="arg5">The fifth argument to pass to the function.</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        internal LuaValue CallValues(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5
        )
        {
            this.CheckScriptOwnership(function);
            this.CheckScriptOwnership(arg1);
            this.CheckScriptOwnership(arg2);
            this.CheckScriptOwnership(arg3);
            this.CheckScriptOwnership(arg4);
            this.CheckScriptOwnership(arg5);

            if (function.Type != DataType.Function)
            {
                return CallNonLuaFunction(function, arg1, arg2, arg3, arg4, arg5);
            }

            return _mainProcessor.Call(function, arg1, arg2, arg3, arg4, arg5);
        }

        /// <summary>
        /// Calls the specified function with six arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called</param>
        /// <param name="arg1">The first argument to pass to the function.</param>
        /// <param name="arg2">The second argument to pass to the function.</param>
        /// <param name="arg3">The third argument to pass to the function.</param>
        /// <param name="arg4">The fourth argument to pass to the function.</param>
        /// <param name="arg5">The fifth argument to pass to the function.</param>
        /// <param name="arg6">The sixth argument to pass to the function.</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        internal LuaValue CallValues(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6
        )
        {
            this.CheckScriptOwnership(function);
            this.CheckScriptOwnership(arg1);
            this.CheckScriptOwnership(arg2);
            this.CheckScriptOwnership(arg3);
            this.CheckScriptOwnership(arg4);
            this.CheckScriptOwnership(arg5);
            this.CheckScriptOwnership(arg6);

            if (function.Type != DataType.Function)
            {
                return CallNonLuaFunction(function, arg1, arg2, arg3, arg4, arg5, arg6);
            }

            return _mainProcessor.Call(function, arg1, arg2, arg3, arg4, arg5, arg6);
        }

        /// <summary>
        /// Calls the specified function with seven arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called</param>
        /// <param name="arg1">The first argument to pass to the function.</param>
        /// <param name="arg2">The second argument to pass to the function.</param>
        /// <param name="arg3">The third argument to pass to the function.</param>
        /// <param name="arg4">The fourth argument to pass to the function.</param>
        /// <param name="arg5">The fifth argument to pass to the function.</param>
        /// <param name="arg6">The sixth argument to pass to the function.</param>
        /// <param name="arg7">The seventh argument to pass to the function.</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        internal LuaValue CallValues(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6,
            LuaValue arg7
        )
        {
            this.CheckScriptOwnership(function);
            this.CheckScriptOwnership(arg1);
            this.CheckScriptOwnership(arg2);
            this.CheckScriptOwnership(arg3);
            this.CheckScriptOwnership(arg4);
            this.CheckScriptOwnership(arg5);
            this.CheckScriptOwnership(arg6);
            this.CheckScriptOwnership(arg7);

            if (function.Type != DataType.Function)
            {
                return CallNonLuaFunction(function, arg1, arg2, arg3, arg4, arg5, arg6, arg7);
            }

            return _mainProcessor.Call(function, arg1, arg2, arg3, arg4, arg5, arg6, arg7);
        }

        /// <summary>
        /// Calls the specified function with caller-owned contiguous arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called.</param>
        /// <param name="args">The arguments to pass to the function.</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        internal LuaValue CallValues(in LuaValue function, ReadOnlySpan<LuaValue> args)
        {
            this.CheckScriptOwnership(function);
            this.CheckScriptOwnership(args);
            return CallValuesValidated(function, args);
        }

        /// <summary>
        /// Calls a function with contiguous arguments whose ownership was already validated by the facade.
        /// </summary>
        internal LuaValue CallValuesValidated(in LuaValue function, ReadOnlySpan<LuaValue> args)
        {
            if (function.Type == DataType.Function)
            {
                return _mainProcessor.Call(function, args);
            }

            return CallValuesValidatedNonLuaFunction(function, args);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallValuesValidatedNonLuaFunction(
            in LuaValue function,
            ReadOnlySpan<LuaValue> args
        )
        {
            LuaValue candidate = function;
            ReadOnlySpan<LuaValue> currentArgs = args;
            int maxloops = 10;
            bool isFirstCallMetamethodResolution = true;

            while (candidate.Type != DataType.Function && candidate.Type != DataType.ClrFunction)
            {
                if (maxloops <= 0)
                {
                    throw ScriptRuntimeException.LoopInCall();
                }

                if (
                    !_mainProcessor.TryGetMetamethod(
                        candidate,
                        Metamethods.Call,
                        out LuaValue metafunction
                    )
                    || metafunction.IsNil
                    || !CanCallMetamethod(metafunction)
                )
                {
                    throw ScriptRuntimeException.AttemptToCallNonFunc(candidate.Type);
                }

                if (
                    isFirstCallMetamethodResolution
                    && TryCallDirectMetamethod(
                        metafunction,
                        candidate,
                        currentArgs,
                        out LuaValue directResult
                    )
                )
                {
                    return directResult;
                }

                LuaValue[] metaargs = CreateCallMetamethodArguments(candidate, currentArgs);
                candidate = metafunction;
                currentArgs = metaargs;
                isFirstCallMetamethodResolution = false;
                maxloops--;
            }

            if (candidate.Type == DataType.ClrFunction)
            {
                ReleaseDeferredValueStackSlots();
                if (candidate.Callback.HasArgumentViewCallback)
                {
                    return candidate.Callback.InvokeArgumentViewSpan(this, currentArgs);
                }

                ScriptExecutionContext context = CreateDynamicExecutionContext(candidate.Callback);
                return candidate.Callback.InvokeLegacySpan(context, currentArgs);
            }

            return _mainProcessor.Call(candidate, currentArgs);
        }

        /// <summary>
        /// Calls the specified function.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called</param>
        /// <param name="args">The arguments to pass to the function.</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        internal LuaValue CallValues(LuaValue function, params LuaValue[] args)
        {
            if (args == null)
            {
                throw new ArgumentNullException(nameof(args));
            }

            this.CheckScriptOwnership(function);
            this.CheckScriptOwnership(args);

            int maxloops = 10;
            bool isFirstCallMetamethodResolution = true;

            while (function.Type != DataType.Function && function.Type != DataType.ClrFunction)
            {
                if (maxloops <= 0)
                {
                    throw ScriptRuntimeException.LoopInCall();
                }

                if (
                    !_mainProcessor.TryGetMetamethod(
                        function,
                        Metamethods.Call,
                        out LuaValue metafunction
                    )
                    || metafunction.IsNil
                    || !CanCallMetamethod(metafunction)
                )
                {
                    throw ScriptRuntimeException.AttemptToCallNonFunc(function.Type);
                }

                if (
                    isFirstCallMetamethodResolution
                    && TryCallDirectMetamethod(
                        metafunction,
                        function,
                        args,
                        out LuaValue directResult
                    )
                )
                {
                    return directResult;
                }

                LuaValue[] metaargs = new LuaValue[args.Length + 1];
                metaargs[0] = function;
                for (int i = 0; i < args.Length; i++)
                {
                    metaargs[i + 1] = args[i];
                }

                function = metafunction;
                args = metaargs;
                isFirstCallMetamethodResolution = false;
                maxloops--;
            }

            if (function.Type == DataType.ClrFunction)
            {
                ReleaseDeferredValueStackSlots();
                LuaValue result = function.Callback.Invoke(this, args);
                _mainProcessor.CopyBorrowedTupleIfNeeded(ref result);
                return result;
            }

            if (args.Length == 0)
            {
                return ExecuteLuaFunctionWithoutArguments(function);
            }

            return _mainProcessor.Call(function, args);
        }

        private bool TryCallDirectMetamethod(
            LuaValue metafunction,
            LuaValue self,
            ReadOnlySpan<LuaValue> args,
            out LuaValue result
        )
        {
            if (!IsDirectCallTarget(metafunction))
            {
                result = LuaValue.Nil;
                return false;
            }

            switch (args.Length)
            {
                case 0:
                    result = CallValues(metafunction, self);
                    return true;
                case 1:
                    result = CallValues(metafunction, self, args[0]);
                    return true;
                case 2:
                    result = CallValues(metafunction, self, args[0], args[1]);
                    return true;
                case 3:
                    result = CallValues(metafunction, self, args[0], args[1], args[2]);
                    return true;
                case 4:
                    result = CallValues(metafunction, self, args[0], args[1], args[2], args[3]);
                    return true;
                case 5:
                    result = CallDirectTarget(
                        metafunction,
                        self,
                        args[0],
                        args[1],
                        args[2],
                        args[3],
                        args[4]
                    );
                    return true;
                case 6:
                    result = CallDirectTarget(
                        metafunction,
                        self,
                        args[0],
                        args[1],
                        args[2],
                        args[3],
                        args[4],
                        args[5]
                    );
                    return true;
                default:
                    result = LuaValue.Nil;
                    return false;
            }
        }

        private LuaValue CallDirectTarget(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6
        )
        {
            if (function.Type == DataType.ClrFunction)
            {
                ReleaseDeferredValueStackSlots();
                if (function.Callback.HasArgumentViewCallback)
                {
                    return function.Callback.InvokeArgumentViewFixed(
                        this,
                        arg1,
                        arg2,
                        arg3,
                        arg4,
                        arg5,
                        arg6
                    );
                }

                ScriptExecutionContext context = CreateDynamicExecutionContext(function.Callback);
                return function.Callback.InvokeLegacyFixed(
                    context,
                    arg1,
                    arg2,
                    arg3,
                    arg4,
                    arg5,
                    arg6
                );
            }

            return _mainProcessor.Call(function, arg1, arg2, arg3, arg4, arg5, arg6);
        }

        private LuaValue CallDirectTarget(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6,
            LuaValue arg7
        )
        {
            if (function.Type == DataType.ClrFunction)
            {
                ReleaseDeferredValueStackSlots();
                if (function.Callback.HasArgumentViewCallback)
                {
                    return function.Callback.InvokeArgumentViewFixed(
                        this,
                        arg1,
                        arg2,
                        arg3,
                        arg4,
                        arg5,
                        arg6,
                        arg7
                    );
                }

                ScriptExecutionContext context = CreateDynamicExecutionContext(function.Callback);
                return function.Callback.InvokeLegacyFixed(
                    context,
                    arg1,
                    arg2,
                    arg3,
                    arg4,
                    arg5,
                    arg6,
                    arg7
                );
            }

            return _mainProcessor.Call(function, arg1, arg2, arg3, arg4, arg5, arg6, arg7);
        }

        /// <summary>
        /// Calls a Lua function with six fixed arguments after the caller has already resolved the call target.
        /// </summary>
        internal LuaValue CallDirectLuaFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6
        )
        {
            this.CheckScriptOwnership(function);
            this.CheckScriptOwnership(arg1);
            this.CheckScriptOwnership(arg2);
            this.CheckScriptOwnership(arg3);
            this.CheckScriptOwnership(arg4);
            this.CheckScriptOwnership(arg5);
            this.CheckScriptOwnership(arg6);

            return _mainProcessor.Call(function, arg1, arg2, arg3, arg4, arg5, arg6);
        }

        /// <summary>
        /// Calls a Lua function with seven fixed arguments after the caller has already resolved the call target.
        /// </summary>
        internal LuaValue CallDirectLuaFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6,
            LuaValue arg7
        )
        {
            this.CheckScriptOwnership(function);
            this.CheckScriptOwnership(arg1);
            this.CheckScriptOwnership(arg2);
            this.CheckScriptOwnership(arg3);
            this.CheckScriptOwnership(arg4);
            this.CheckScriptOwnership(arg5);
            this.CheckScriptOwnership(arg6);
            this.CheckScriptOwnership(arg7);

            return _mainProcessor.Call(function, arg1, arg2, arg3, arg4, arg5, arg6, arg7);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallNonLuaFunction(in LuaValue function)
        {
            if (function.Type == DataType.ClrFunction)
            {
                ReleaseDeferredValueStackSlots();
                if (function.Callback.HasArgumentViewCallback)
                {
                    return function.Callback.InvokeArgumentViewFixed(this);
                }

                return function.Callback.InvokeLegacyFixed(
                    CreateDynamicExecutionContext(function.Callback)
                );
            }

            return CallNonFunction(function);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallNonLuaFunction(in LuaValue function, in LuaValue arg)
        {
            if (function.Type == DataType.ClrFunction)
            {
                ReleaseDeferredValueStackSlots();
                if (function.Callback.HasArgumentViewCallback)
                {
                    return function.Callback.InvokeArgumentViewFixed(this, arg);
                }

                return function.Callback.InvokeLegacyFixed(
                    CreateDynamicExecutionContext(function.Callback),
                    arg
                );
            }

            return CallNonFunction(function, arg);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallNonLuaFunction(LuaValue function, LuaValue arg1, LuaValue arg2)
        {
            if (function.Type == DataType.ClrFunction)
            {
                ReleaseDeferredValueStackSlots();
                if (function.Callback.HasArgumentViewCallback)
                {
                    return function.Callback.InvokeArgumentViewFixed(this, arg1, arg2);
                }

                return function.Callback.InvokeLegacyFixed(
                    CreateDynamicExecutionContext(function.Callback),
                    arg1,
                    arg2
                );
            }

            return CallNonFunction(function, arg1, arg2);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallNonLuaFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3
        )
        {
            if (function.Type == DataType.ClrFunction)
            {
                ReleaseDeferredValueStackSlots();
                if (function.Callback.HasArgumentViewCallback)
                {
                    return function.Callback.InvokeArgumentViewFixed(this, arg1, arg2, arg3);
                }

                return function.Callback.InvokeLegacyFixed(
                    CreateDynamicExecutionContext(function.Callback),
                    arg1,
                    arg2,
                    arg3
                );
            }

            return CallNonFunction(function, arg1, arg2, arg3);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallNonLuaFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4
        )
        {
            if (function.Type == DataType.ClrFunction)
            {
                ReleaseDeferredValueStackSlots();
                if (function.Callback.HasArgumentViewCallback)
                {
                    return function.Callback.InvokeArgumentViewFixed(this, arg1, arg2, arg3, arg4);
                }

                return function.Callback.InvokeLegacyFixed(
                    CreateDynamicExecutionContext(function.Callback),
                    arg1,
                    arg2,
                    arg3,
                    arg4
                );
            }

            return CallNonFunction(function, arg1, arg2, arg3, arg4);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallNonLuaFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5
        )
        {
            if (function.Type == DataType.ClrFunction)
            {
                ReleaseDeferredValueStackSlots();
                if (function.Callback.HasArgumentViewCallback)
                {
                    return function.Callback.InvokeArgumentViewFixed(
                        this,
                        arg1,
                        arg2,
                        arg3,
                        arg4,
                        arg5
                    );
                }

                return function.Callback.InvokeLegacyFixed(
                    CreateDynamicExecutionContext(function.Callback),
                    arg1,
                    arg2,
                    arg3,
                    arg4,
                    arg5
                );
            }

            return CallNonFunction(function, arg1, arg2, arg3, arg4, arg5);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallNonLuaFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6
        )
        {
            if (function.Type == DataType.ClrFunction)
            {
                ReleaseDeferredValueStackSlots();
                if (function.Callback.HasArgumentViewCallback)
                {
                    return function.Callback.InvokeArgumentViewFixed(
                        this,
                        arg1,
                        arg2,
                        arg3,
                        arg4,
                        arg5,
                        arg6
                    );
                }

                return function.Callback.InvokeLegacyFixed(
                    CreateDynamicExecutionContext(function.Callback),
                    arg1,
                    arg2,
                    arg3,
                    arg4,
                    arg5,
                    arg6
                );
            }

            return CallNonFunction(function, arg1, arg2, arg3, arg4, arg5, arg6);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallNonLuaFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6,
            LuaValue arg7
        )
        {
            if (function.Type == DataType.ClrFunction)
            {
                ReleaseDeferredValueStackSlots();
                if (function.Callback.HasArgumentViewCallback)
                {
                    return function.Callback.InvokeArgumentViewFixed(
                        this,
                        arg1,
                        arg2,
                        arg3,
                        arg4,
                        arg5,
                        arg6,
                        arg7
                    );
                }

                return function.Callback.InvokeLegacyFixed(
                    CreateDynamicExecutionContext(function.Callback),
                    arg1,
                    arg2,
                    arg3,
                    arg4,
                    arg5,
                    arg6,
                    arg7
                );
            }

            return CallNonFunction(function, arg1, arg2, arg3, arg4, arg5, arg6, arg7);
        }

        private LuaValue CallNonFunction(LuaValue function)
        {
            LuaValue metafunction = GetCallableMetamethodOrThrow(function);
            if (!IsDirectCallTarget(metafunction))
            {
                FixedChainedCallArguments args = new(function);
                return CallChainedNonFunction(metafunction, args);
            }

            return CallValues(metafunction, function);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallNonFunction(LuaValue function, LuaValue arg)
        {
            LuaValue metafunction = GetCallableMetamethodOrThrow(function);
            if (!IsDirectCallTarget(metafunction))
            {
                FixedChainedCallArguments args = new(function, arg);
                return CallChainedNonFunction(metafunction, args);
            }

            return CallValues(metafunction, function, arg);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallNonFunction(LuaValue function, LuaValue arg1, LuaValue arg2)
        {
            LuaValue metafunction = GetCallableMetamethodOrThrow(function);
            if (!IsDirectCallTarget(metafunction))
            {
                FixedChainedCallArguments args = new(function, arg1, arg2);
                return CallChainedNonFunction(metafunction, args);
            }

            return CallValues(metafunction, function, arg1, arg2);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallNonFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3
        )
        {
            LuaValue metafunction = GetCallableMetamethodOrThrow(function);
            if (!IsDirectCallTarget(metafunction))
            {
                FixedChainedCallArguments args = new(function, arg1, arg2, arg3);
                return CallChainedNonFunction(metafunction, args);
            }

            return CallValues(metafunction, function, arg1, arg2, arg3);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallNonFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4
        )
        {
            LuaValue metafunction = GetCallableMetamethodOrThrow(function);
            if (!IsDirectCallTarget(metafunction))
            {
                FixedChainedCallArguments args = new(function, arg1, arg2, arg3, arg4);
                return CallChainedNonFunction(metafunction, args);
            }

            return CallValues(metafunction, function, arg1, arg2, arg3, arg4);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallNonFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5
        )
        {
            LuaValue metafunction = GetCallableMetamethodOrThrow(function);
            if (!IsDirectCallTarget(metafunction))
            {
                FixedChainedCallArguments args = new(function, arg1, arg2, arg3, arg4, arg5);
                return CallChainedNonFunction(metafunction, args);
            }

            return CallDirectTarget(metafunction, function, arg1, arg2, arg3, arg4, arg5);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallNonFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6
        )
        {
            LuaValue metafunction = GetCallableMetamethodOrThrow(function);
            if (!IsDirectCallTarget(metafunction))
            {
                FixedChainedCallArguments args = new(function, arg1, arg2, arg3, arg4, arg5, arg6);
                return CallChainedNonFunction(metafunction, args);
            }

            return CallDirectTarget(metafunction, function, arg1, arg2, arg3, arg4, arg5, arg6);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallNonFunction(
            LuaValue function,
            LuaValue arg1,
            LuaValue arg2,
            LuaValue arg3,
            LuaValue arg4,
            LuaValue arg5,
            LuaValue arg6,
            LuaValue arg7
        )
        {
            LuaValue metafunction = GetCallableMetamethodOrThrow(function);

            using PooledResource<LuaValue[]> pooled = DynValueArrayPool.Get(
                8,
                out LuaValue[] arguments
            );
            arguments[0] = function;
            arguments[1] = arg1;
            arguments[2] = arg2;
            arguments[3] = arg3;
            arguments[4] = arg4;
            arguments[5] = arg5;
            arguments[6] = arg6;
            arguments[7] = arg7;

            return CallValues(metafunction, arguments.AsSpan(0, 8));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallChainedNonFunction(LuaValue function, FixedChainedCallArguments args)
        {
            int maxloops = 9;

            while (function.Type != DataType.Function && function.Type != DataType.ClrFunction)
            {
                if (maxloops <= 0)
                {
                    throw ScriptRuntimeException.LoopInCall();
                }

                LuaValue metafunction = GetCallableMetamethodOrThrow(function);
                if (!args.TryPrepend(function, out FixedChainedCallArguments nextArgs))
                {
                    return CallOverflowChainedNonFunction(function, metafunction, args, maxloops);
                }

                args = nextArgs;
                function = metafunction;
                maxloops--;
            }

            return CallFixed(function, args);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallOverflowChainedNonFunction(
            LuaValue function,
            LuaValue metafunction,
            FixedChainedCallArguments args,
            int maxloops
        )
        {
            int count = args.Count + 1;
            int capacity = count + Math.Max(0, maxloops - 1);
            using PooledResource<LuaValue[]> pooled = DynValueArrayPool.Get(
                capacity,
                out LuaValue[] arguments
            );
            arguments[0] = function;
            args.CopyTo(arguments, 1);

            function = metafunction;
            maxloops--;

            while (function.Type != DataType.Function && function.Type != DataType.ClrFunction)
            {
                if (maxloops <= 0)
                {
                    throw ScriptRuntimeException.LoopInCall();
                }

                metafunction = GetCallableMetamethodOrThrow(function);
                Array.Copy(arguments, 0, arguments, 1, count);
                arguments[0] = function;
                count++;
                function = metafunction;
                maxloops--;
            }

            return CallValues(function, arguments.AsSpan(0, count));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private LuaValue CallFixed(LuaValue function, FixedChainedCallArguments args)
        {
            return args.Count switch
            {
                1 => CallValues(function, args[0]),
                2 => CallValues(function, args[0], args[1]),
                3 => CallValues(function, args[0], args[1], args[2]),
                4 => CallValues(function, args[0], args[1], args[2], args[3]),
                5 => CallValues(function, args[0], args[1], args[2], args[3], args[4]),
                6 => CallDirectTarget(
                    function,
                    args[0],
                    args[1],
                    args[2],
                    args[3],
                    args[4],
                    args[5]
                ),
                7 => CallDirectTarget(
                    function,
                    args[0],
                    args[1],
                    args[2],
                    args[3],
                    args[4],
                    args[5],
                    args[6]
                ),
                _ => CallValues(function),
            };
        }

        private static bool IsDirectCallTarget(LuaValue function)
        {
            return function.Type == DataType.Function || function.Type == DataType.ClrFunction;
        }

        private LuaValue GetCallableMetamethodOrThrow(LuaValue function)
        {
            if (
                _mainProcessor.TryGetMetamethod(
                    function,
                    Metamethods.Call,
                    out LuaValue metafunction
                )
                && !metafunction.IsNil
                && CanCallMetamethod(metafunction)
            )
            {
                return metafunction;
            }

            throw ScriptRuntimeException.AttemptToCallNonFunc(function.Type);
        }

        private static LuaValue[] CreateCallMetamethodArguments(
            LuaValue function,
            ReadOnlySpan<LuaValue> args
        )
        {
            LuaValue[] metaargs = new LuaValue[args.Length + 1];
            metaargs[0] = function;
            for (int i = 0; i < args.Length; i++)
            {
                metaargs[i + 1] = args[i];
            }

            return metaargs;
        }

        private bool CanCallMetamethod(LuaValue metafunction)
        {
            return LuaVersionDefaults.Resolve(Options.CompatibilityVersion)
                    >= LuaCompatibilityVersion.Lua54
                || metafunction.Type == DataType.Function
                || metafunction.Type == DataType.ClrFunction;
        }

        /// <summary>
        /// Calls the specified function with caller-owned CLR object argument storage.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called.</param>
        /// <param name="args">The arguments to pass to the function.</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        internal LuaValue CallObjectArgumentsCore(LuaValue function, object[] args)
        {
            if (args == null)
            {
                throw new ArgumentNullException(nameof(args));
            }

            return CallObjectArgumentsCore(function, args.AsSpan());
        }

        /// <summary>
        /// Calls the specified function with caller-owned contiguous CLR object arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called.</param>
        /// <param name="args">The arguments to pass to the function.</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        internal LuaValue CallObjectArgumentsCore(LuaValue function, ReadOnlySpan<object> args)
        {
            switch (args.Length)
            {
                case 0:
                    return CallValues(function);
                case 1:
                    return CallValues(function, LuaValue.FromObject(this, args[0]));
                case 2:
                    return CallValues(
                        function,
                        LuaValue.FromObject(this, args[0]),
                        LuaValue.FromObject(this, args[1])
                    );
                case 3:
                    return CallValues(
                        function,
                        LuaValue.FromObject(this, args[0]),
                        LuaValue.FromObject(this, args[1]),
                        LuaValue.FromObject(this, args[2])
                    );
                case 4:
                    return CallValues(
                        function,
                        LuaValue.FromObject(this, args[0]),
                        LuaValue.FromObject(this, args[1]),
                        LuaValue.FromObject(this, args[2]),
                        LuaValue.FromObject(this, args[3])
                    );
                case 5:
                    return CallValues(
                        function,
                        LuaValue.FromObject(this, args[0]),
                        LuaValue.FromObject(this, args[1]),
                        LuaValue.FromObject(this, args[2]),
                        LuaValue.FromObject(this, args[3]),
                        LuaValue.FromObject(this, args[4])
                    );
                case 6:
                    return CallValues(
                        function,
                        LuaValue.FromObject(this, args[0]),
                        LuaValue.FromObject(this, args[1]),
                        LuaValue.FromObject(this, args[2]),
                        LuaValue.FromObject(this, args[3]),
                        LuaValue.FromObject(this, args[4]),
                        LuaValue.FromObject(this, args[5])
                    );
                case 7:
                    return CallValues(
                        function,
                        LuaValue.FromObject(this, args[0]),
                        LuaValue.FromObject(this, args[1]),
                        LuaValue.FromObject(this, args[2]),
                        LuaValue.FromObject(this, args[3]),
                        LuaValue.FromObject(this, args[4]),
                        LuaValue.FromObject(this, args[5]),
                        LuaValue.FromObject(this, args[6])
                    );
            }

            using PooledResource<LuaValue[]> pooled = DynValueArrayPool.Get(
                args.Length,
                out LuaValue[] convertedArgs
            );
            for (int i = 0; i < args.Length; i++)
            {
                convertedArgs[i] = LuaValue.FromObject(this, args[i]);
            }

            return CallValues(function, convertedArgs.AsSpan(0, args.Length));
        }

        /// <summary>
        /// Calls the specified function with one CLR object argument.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called</param>
        /// <param name="arg">The argument to pass to the function.</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        internal LuaValue CallObjectArgumentsCore(LuaValue function, object arg)
        {
            return CallValues(function, LuaValue.FromObject(this, arg));
        }

        /// <summary>
        /// Calls the specified function with two CLR object arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called</param>
        /// <param name="arg1">The first argument to pass to the function.</param>
        /// <param name="arg2">The second argument to pass to the function.</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        internal LuaValue CallObjectArgumentsCore(LuaValue function, object arg1, object arg2)
        {
            return CallValues(
                function,
                LuaValue.FromObject(this, arg1),
                LuaValue.FromObject(this, arg2)
            );
        }

        /// <summary>
        /// Calls the specified function with three CLR object arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called</param>
        /// <param name="arg1">The first argument to pass to the function.</param>
        /// <param name="arg2">The second argument to pass to the function.</param>
        /// <param name="arg3">The third argument to pass to the function.</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        internal LuaValue CallObjectArgumentsCore(
            LuaValue function,
            object arg1,
            object arg2,
            object arg3
        )
        {
            return CallValues(
                function,
                LuaValue.FromObject(this, arg1),
                LuaValue.FromObject(this, arg2),
                LuaValue.FromObject(this, arg3)
            );
        }

        /// <summary>
        /// Calls the specified function with four CLR object arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called</param>
        /// <param name="arg1">The first argument to pass to the function.</param>
        /// <param name="arg2">The second argument to pass to the function.</param>
        /// <param name="arg3">The third argument to pass to the function.</param>
        /// <param name="arg4">The fourth argument to pass to the function.</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        internal LuaValue CallObjectArgumentsCore(
            LuaValue function,
            object arg1,
            object arg2,
            object arg3,
            object arg4
        )
        {
            return CallValues(
                function,
                LuaValue.FromObject(this, arg1),
                LuaValue.FromObject(this, arg2),
                LuaValue.FromObject(this, arg3),
                LuaValue.FromObject(this, arg4)
            );
        }

        /// <summary>
        /// Calls the specified function with five CLR object arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called</param>
        /// <param name="arg1">The first argument to pass to the function.</param>
        /// <param name="arg2">The second argument to pass to the function.</param>
        /// <param name="arg3">The third argument to pass to the function.</param>
        /// <param name="arg4">The fourth argument to pass to the function.</param>
        /// <param name="arg5">The fifth argument to pass to the function.</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        internal LuaValue CallObjectArgumentsCore(
            LuaValue function,
            object arg1,
            object arg2,
            object arg3,
            object arg4,
            object arg5
        )
        {
            return CallValues(
                function,
                LuaValue.FromObject(this, arg1),
                LuaValue.FromObject(this, arg2),
                LuaValue.FromObject(this, arg3),
                LuaValue.FromObject(this, arg4),
                LuaValue.FromObject(this, arg5)
            );
        }

        /// <summary>
        /// Calls the specified function with six CLR object arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called</param>
        /// <param name="arg1">The first argument to pass to the function.</param>
        /// <param name="arg2">The second argument to pass to the function.</param>
        /// <param name="arg3">The third argument to pass to the function.</param>
        /// <param name="arg4">The fourth argument to pass to the function.</param>
        /// <param name="arg5">The fifth argument to pass to the function.</param>
        /// <param name="arg6">The sixth argument to pass to the function.</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        internal LuaValue CallObjectArgumentsCore(
            LuaValue function,
            object arg1,
            object arg2,
            object arg3,
            object arg4,
            object arg5,
            object arg6
        )
        {
            return CallValues(
                function,
                LuaValue.FromObject(this, arg1),
                LuaValue.FromObject(this, arg2),
                LuaValue.FromObject(this, arg3),
                LuaValue.FromObject(this, arg4),
                LuaValue.FromObject(this, arg5),
                LuaValue.FromObject(this, arg6)
            );
        }

        /// <summary>
        /// Calls the specified function with seven CLR object arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called</param>
        /// <param name="arg1">The first argument to pass to the function.</param>
        /// <param name="arg2">The second argument to pass to the function.</param>
        /// <param name="arg3">The third argument to pass to the function.</param>
        /// <param name="arg4">The fourth argument to pass to the function.</param>
        /// <param name="arg5">The fifth argument to pass to the function.</param>
        /// <param name="arg6">The sixth argument to pass to the function.</param>
        /// <param name="arg7">The seventh argument to pass to the function.</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        internal LuaValue CallObjectArgumentsCore(
            LuaValue function,
            object arg1,
            object arg2,
            object arg3,
            object arg4,
            object arg5,
            object arg6,
            object arg7
        )
        {
            return CallValues(
                function,
                LuaValue.FromObject(this, arg1),
                LuaValue.FromObject(this, arg2),
                LuaValue.FromObject(this, arg3),
                LuaValue.FromObject(this, arg4),
                LuaValue.FromObject(this, arg5),
                LuaValue.FromObject(this, arg6),
                LuaValue.FromObject(this, arg7)
            );
        }

        /// <summary>
        /// Calls the specified function.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called</param>
        /// <returns></returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        public LuaValue Call(object function)
        {
            return CallValues(LuaValue.FromObject(this, function));
        }

        /// <summary>
        /// Calls the specified function with one CLR object argument.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called </param>
        /// <param name="arg">The argument to pass to the function.</param>
        /// <returns></returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        public LuaValue Call(object function, object arg)
        {
            return CallValues(LuaValue.FromObject(this, function), LuaValue.FromObject(this, arg));
        }

        /// <summary>
        /// Calls the specified function with two CLR object arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called </param>
        /// <param name="arg1">The first argument to pass to the function.</param>
        /// <param name="arg2">The second argument to pass to the function.</param>
        /// <returns></returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        public LuaValue Call(object function, object arg1, object arg2)
        {
            return CallValues(
                LuaValue.FromObject(this, function),
                LuaValue.FromObject(this, arg1),
                LuaValue.FromObject(this, arg2)
            );
        }

        /// <summary>
        /// Calls the specified function with three CLR object arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called </param>
        /// <param name="arg1">The first argument to pass to the function.</param>
        /// <param name="arg2">The second argument to pass to the function.</param>
        /// <param name="arg3">The third argument to pass to the function.</param>
        /// <returns></returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        public LuaValue Call(object function, object arg1, object arg2, object arg3)
        {
            return CallValues(
                LuaValue.FromObject(this, function),
                LuaValue.FromObject(this, arg1),
                LuaValue.FromObject(this, arg2),
                LuaValue.FromObject(this, arg3)
            );
        }

        /// <summary>
        /// Calls the specified function with four CLR object arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called </param>
        /// <param name="arg1">The first argument to pass to the function.</param>
        /// <param name="arg2">The second argument to pass to the function.</param>
        /// <param name="arg3">The third argument to pass to the function.</param>
        /// <param name="arg4">The fourth argument to pass to the function.</param>
        /// <returns></returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        public LuaValue Call(object function, object arg1, object arg2, object arg3, object arg4)
        {
            return CallValues(
                LuaValue.FromObject(this, function),
                LuaValue.FromObject(this, arg1),
                LuaValue.FromObject(this, arg2),
                LuaValue.FromObject(this, arg3),
                LuaValue.FromObject(this, arg4)
            );
        }

        /// <summary>
        /// Calls the specified function with five CLR object arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called </param>
        /// <param name="arg1">The first argument to pass to the function.</param>
        /// <param name="arg2">The second argument to pass to the function.</param>
        /// <param name="arg3">The third argument to pass to the function.</param>
        /// <param name="arg4">The fourth argument to pass to the function.</param>
        /// <param name="arg5">The fifth argument to pass to the function.</param>
        /// <returns></returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        public LuaValue Call(
            object function,
            object arg1,
            object arg2,
            object arg3,
            object arg4,
            object arg5
        )
        {
            return CallValues(
                LuaValue.FromObject(this, function),
                LuaValue.FromObject(this, arg1),
                LuaValue.FromObject(this, arg2),
                LuaValue.FromObject(this, arg3),
                LuaValue.FromObject(this, arg4),
                LuaValue.FromObject(this, arg5)
            );
        }

        /// <summary>
        /// Calls the specified function with six CLR object arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called </param>
        /// <param name="arg1">The first argument to pass to the function.</param>
        /// <param name="arg2">The second argument to pass to the function.</param>
        /// <param name="arg3">The third argument to pass to the function.</param>
        /// <param name="arg4">The fourth argument to pass to the function.</param>
        /// <param name="arg5">The fifth argument to pass to the function.</param>
        /// <param name="arg6">The sixth argument to pass to the function.</param>
        /// <returns></returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        public LuaValue Call(
            object function,
            object arg1,
            object arg2,
            object arg3,
            object arg4,
            object arg5,
            object arg6
        )
        {
            return CallValues(
                LuaValue.FromObject(this, function),
                LuaValue.FromObject(this, arg1),
                LuaValue.FromObject(this, arg2),
                LuaValue.FromObject(this, arg3),
                LuaValue.FromObject(this, arg4),
                LuaValue.FromObject(this, arg5),
                LuaValue.FromObject(this, arg6)
            );
        }

        /// <summary>
        /// Calls the specified function with seven CLR object arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called </param>
        /// <param name="arg1">The first argument to pass to the function.</param>
        /// <param name="arg2">The second argument to pass to the function.</param>
        /// <param name="arg3">The third argument to pass to the function.</param>
        /// <param name="arg4">The fourth argument to pass to the function.</param>
        /// <param name="arg5">The fifth argument to pass to the function.</param>
        /// <param name="arg6">The sixth argument to pass to the function.</param>
        /// <param name="arg7">The seventh argument to pass to the function.</param>
        /// <returns></returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        public LuaValue Call(
            object function,
            object arg1,
            object arg2,
            object arg3,
            object arg4,
            object arg5,
            object arg6,
            object arg7
        )
        {
            return CallValues(
                LuaValue.FromObject(this, function),
                LuaValue.FromObject(this, arg1),
                LuaValue.FromObject(this, arg2),
                LuaValue.FromObject(this, arg3),
                LuaValue.FromObject(this, arg4),
                LuaValue.FromObject(this, arg5),
                LuaValue.FromObject(this, arg6),
                LuaValue.FromObject(this, arg7)
            );
        }

        /// <summary>
        /// Calls the specified function with preconverted Lua arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called.</param>
        /// <param name="args">The preconverted Lua arguments to pass to the function.</param>
        /// <returns>The return value(s) of the function call.</returns>
        /// <exception cref="System.ArgumentNullException">Thrown if <paramref name="args"/> is null.</exception>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        public LuaValue Call(object function, LuaValue[] args)
        {
            if (args == null)
            {
                throw new ArgumentNullException(nameof(args));
            }

            return CallValues(LuaValue.FromObject(this, function), args.AsSpan());
        }

        /// <summary>
        /// Calls the specified function with caller-owned contiguous preconverted Lua arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called.</param>
        /// <param name="args">The preconverted Lua arguments to pass to the function.</param>
        /// <returns>The return value(s) of the function call.</returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        public LuaValue Call(object function, ReadOnlySpan<LuaValue> args)
        {
            return CallValues(LuaValue.FromObject(this, function), args);
        }

        /// <summary>
        /// Calls the specified function.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called </param>
        /// <param name="args">The arguments to pass to the function.</param>
        /// <returns></returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        public LuaValue Call(object function, params object[] args)
        {
            if (args == null)
            {
                throw new ArgumentNullException(nameof(args));
            }

            return CallObjectArgumentsCore(LuaValue.FromObject(this, function), args.AsSpan());
        }

        /// <summary>
        /// Calls the specified function object with caller-owned CLR object argument storage.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called.</param>
        /// <param name="args">The arguments to pass to the function.</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        public LuaValue CallObjectArguments(object function, object[] args)
        {
            if (args == null)
            {
                throw new ArgumentNullException(nameof(args));
            }

            return CallObjectArgumentsCore(LuaValue.FromObject(this, function), args.AsSpan());
        }

        /// <summary>
        /// Calls the specified function object with caller-owned contiguous CLR object arguments.
        /// </summary>
        /// <param name="function">The Lua/NovaSharp function to be called.</param>
        /// <param name="args">The arguments to pass to the function.</param>
        /// <returns>
        /// The return value(s) of the function call.
        /// </returns>
        /// <exception cref="ScriptRuntimeException">Thrown if function is not callable.</exception>
        public LuaValue CallObjectArguments(object function, ReadOnlySpan<object> args)
        {
            return CallObjectArgumentsCore(LuaValue.FromObject(this, function), args);
        }

        /// <summary>
        /// Creates a coroutine pointing at the specified function.
        /// </summary>
        /// <param name="function">The function.</param>
        /// <returns>
        /// The coroutine handle.
        /// </returns>
        /// <exception cref="System.ArgumentException">Thrown if function is not of DataType.Function or DataType.ClrFunction</exception>
        internal LuaValue CreateCoroutineValue(LuaValue function)
        {
            this.CheckScriptOwnership(function);

            // Check coroutine limit before creating
            CheckCoroutineLimit();

            if (function.Type == DataType.Function)
            {
                return _mainProcessor.CreateCoroutine(function.Function);
            }
            else if (function.Type == DataType.ClrFunction)
            {
                return LuaValue.NewCoroutine(new Coroutine(function.Callback));
            }
            else
            {
                throw new ArgumentException(
                    "function is not of DataType.Function or DataType.ClrFunction"
                );
            }
        }

        /// <summary>
        /// Checks whether creating a new coroutine would exceed the configured coroutine limit.
        /// If the limit is exceeded and no callback allows continuation, throws <see cref="Sandboxing.SandboxViolationException"/>.
        /// </summary>
        private void CheckCoroutineLimit()
        {
            Sandboxing.SandboxOptions sandbox = Options.Sandbox;
            if (!sandbox.HasCoroutineLimit || _allocationTracker == null)
            {
                return;
            }

            // Check if we would exceed the limit (current >= max means the next one exceeds)
            if (_allocationTracker.ExceedsCoroutineLimit(sandbox))
            {
                int currentCount = _allocationTracker.CurrentCoroutines;
                int maxCoroutines = sandbox.MaxCoroutines;

                // Invoke callback if set
                Func<Script, int, bool> callback = sandbox.OnCoroutineLimitExceeded;
                ReleaseDeferredValueStackSlots();
                if (callback != null && callback(this, currentCount))
                {
                    // Callback returned true - allow continuation
                    return;
                }

                // Throw violation exception
                throw new Sandboxing.SandboxViolationException(
                    Sandboxing.SandboxViolationDetails.CoroutineLimit(
                        maxCoroutines,
                        currentCount + 1
                    )
                );
            }
        }

        /// <summary>
        /// Creates a new coroutine, recycling buffers from a dead coroutine to skip slower buffer creation in Mono.
        /// </summary>
        /// <param name="coroutine">The <see cref="Coroutine"/> to recycle. This coroutine's state must be <see cref="CoroutineState.Dead"/></param>
        /// <param name="function">The function</param>
        /// <returns>
        /// The new coroutine handle.
        /// </returns>
        public LuaValue RecycleCoroutine(Coroutine coroutine, LuaValue function)
        {
            this.CheckScriptOwnership(coroutine);
            this.CheckScriptOwnership(function);

            if (coroutine == null || coroutine.Type != Coroutine.CoroutineType.Coroutine)
            {
                throw new InvalidOperationException("coroutine is not CoroutineType.Coroutine");
            }

            if (function.Type != DataType.Function)
            {
                throw new InvalidOperationException("function is not DataType.Function");
            }

            if (coroutine.State != CoroutineState.Dead)
            {
                throw new InvalidOperationException(
                    "coroutine's state must be CoroutineState.Dead to recycle"
                );
            }

            return coroutine.Recycle(_mainProcessor, function.Function);
        }

        /// <summary>
        /// Creates a coroutine pointing at the specified function.
        /// </summary>
        /// <param name="function">The function.</param>
        /// <returns>
        /// The coroutine handle.
        /// </returns>
        /// <exception cref="System.ArgumentException">Thrown if function is not of DataType.Function or DataType.ClrFunction</exception>
        public LuaValue CreateCoroutine(object function)
        {
            return CreateCoroutineValue(LuaValue.FromObject(this, function));
        }

        /// <summary>
        /// Gets or sets a value indicating whether the debugger is enabled.
        /// Note that unless a debugger attached, this property returns a
        /// value which might not reflect the real status of the debugger.
        /// Use this property if you want to disable the debugger for some
        /// executions.
        /// </summary>
        public bool DebuggerEnabled
        {
            get { return _mainProcessor.DebuggerEnabled; }
            set { _mainProcessor.DebuggerEnabled = value; }
        }

        /// <summary>
        /// Attaches a debugger. This usually should be called by the debugger itself and not by user code.
        /// </summary>
        /// <param name="debugger">The debugger object.</param>
        public void AttachDebugger(IDebugger debugger)
        {
            if (debugger == null)
            {
                throw new ArgumentNullException(nameof(debugger));
            }

            DebuggerEnabled = true;
            _debugger = debugger;
            _mainProcessor.AttachDebugger(debugger);

            foreach (SourceCode src in _sources)
            {
                SignalSourceCodeChange(src);
            }

            SignalByteCodeChange();
        }

        /// <summary>
        /// Gets the source code.
        /// </summary>
        /// <param name="sourceCodeId">The source code identifier.</param>
        /// <returns></returns>
        public SourceCode GetSourceCode(int sourceCodeId)
        {
            return _sources[sourceCodeId];
        }

        /// <summary>
        /// Resolves the first Lua source reference associated with a compiled function.
        /// </summary>
        /// <param name="closure">Closure whose bytecode should be inspected.</param>
        /// <returns>The best available source reference, or <c>null</c> when none is available.</returns>
        internal SourceRef GetFunctionSourceRef(Closure closure)
        {
            if (closure == null)
            {
                return null;
            }

            if (!TryGetFunctionInstructionRange(closure, out int start, out int end))
            {
                return null;
            }

            for (int i = start; i < end; i++)
            {
                SourceRef sourceRef = _byteCode.Code[i].SourceCodeRef;
                if (sourceRef != null)
                {
                    return sourceRef;
                }
            }

            return null;
        }

        /// <summary>
        /// Resolves fixed-parameter and vararg metadata for a compiled function.
        /// </summary>
        /// <param name="closure">Closure whose bytecode prologue should be inspected.</param>
        /// <param name="parameterCount">Number of fixed parameters declared by the function.</param>
        /// <param name="isVarArg">Whether the function declares <c>...</c>.</param>
        internal void GetFunctionArgumentInfo(
            Closure closure,
            out int parameterCount,
            out bool isVarArg
        )
        {
            parameterCount = 0;
            isVarArg = false;

            if (
                closure == null
                || !TryGetFunctionInstructionRange(closure, out int start, out int end)
            )
            {
                return;
            }

            int beginFn = FindBeginFn(start, end);
            if (beginFn < 0)
            {
                return;
            }

            int cursor = beginFn + 1;
            if (TryReadArgsInstruction(cursor, end, out parameterCount, out isVarArg))
            {
                return;
            }

            if (IsEnvironmentSetup(cursor, end))
            {
                cursor += 3;
                TryReadArgsInstruction(cursor, end, out parameterCount, out isVarArg);
            }
        }

        private bool TryGetFunctionInstructionRange(Closure closure, out int start, out int end)
        {
            start = closure.EntryPointByteCodeLocation;
            end = _byteCode.Code.Count;

            if ((uint)start >= (uint)_byteCode.Code.Count)
            {
                return false;
            }

            int metaIndex = FindFunctionMetaIndex(start);
            if (metaIndex >= 0)
            {
                Instruction meta = _byteCode.Code[metaIndex];
                start = metaIndex;

                if (meta.NumVal > 0)
                {
                    end = Math.Min(_byteCode.Code.Count, metaIndex + meta.NumVal + 1);
                }
            }

            return true;
        }

        private int FindFunctionMetaIndex(int entryPoint)
        {
            int forward = entryPoint;
            while (forward < _byteCode.Code.Count && _byteCode.Code[forward].OpCode == OpCode.Nop)
            {
                forward++;
            }

            if (forward < _byteCode.Code.Count && IsFunctionMeta(_byteCode.Code[forward]))
            {
                return forward;
            }

            if (entryPoint > 0 && IsFunctionMeta(_byteCode.Code[entryPoint - 1]))
            {
                return entryPoint - 1;
            }

            return -1;
        }

        private static bool IsFunctionMeta(Instruction instruction)
        {
            return instruction.OpCode == OpCode.Meta
                && (
                    instruction.NumVal2 == (int)OpCodeMetadataType.ChunkEntrypoint
                    || instruction.NumVal2 == (int)OpCodeMetadataType.FunctionEntrypoint
                );
        }

        private int FindBeginFn(int start, int end)
        {
            int limit = Math.Min(end, start + 4);
            for (int i = start; i < limit; i++)
            {
                if (_byteCode.Code[i].OpCode == OpCode.BeginFn)
                {
                    return i;
                }
            }

            return -1;
        }

        private bool IsEnvironmentSetup(int cursor, int end)
        {
            return cursor + 2 < end
                && _byteCode.Code[cursor].OpCode == OpCode.UpValue
                && _byteCode.Code[cursor].Symbol?.NameValue == WellKnownSymbols.ENV
                && _byteCode.Code[cursor + 1].OpCode == OpCode.StoreLcl
                && _byteCode.Code[cursor + 1].Symbol?.NameValue == WellKnownSymbols.ENV
                && _byteCode.Code[cursor + 2].OpCode == OpCode.Pop;
        }

        private bool TryReadArgsInstruction(
            int cursor,
            int end,
            out int parameterCount,
            out bool isVarArg
        )
        {
            parameterCount = 0;
            isVarArg = false;

            if (cursor >= end || _byteCode.Code[cursor].OpCode != OpCode.Args)
            {
                return false;
            }

            SymbolRef[] symbols = _byteCode.Code[cursor].SymbolList;
            if (symbols == null)
            {
                return true;
            }

            for (int i = 0; i < symbols.Length; i++)
            {
                if (symbols[i].NameValue == WellKnownSymbols.VARARGS)
                {
                    isVarArg = true;
                }
                else
                {
                    parameterCount++;
                }
            }

            return true;
        }

        /// <summary>
        /// Gets the source code count.
        /// </summary>
        /// <value>
        /// The source code count.
        /// </value>
        public int SourceCodeCount
        {
            get { return _sources.Count; }
        }

        /// <summary>
        /// Loads a module as per the "require" Lua function. http://www.lua.org/pil/8.1.html
        /// </summary>
        /// <param name="modname">The module name</param>
        /// <param name="globalContext">The global context.</param>
        /// <returns></returns>
        /// <exception cref="ScriptRuntimeException">Raised if module is not found</exception>
        public LuaValue RequireModule(string modname, Table globalContext = null)
        {
            return RequireModuleWithData(modname, globalContext, out _);
        }

        /// <summary>
        /// Loads a module and returns the resolved filename used as Lua 5.2+ loader data.
        /// </summary>
        /// <param name="modname">The module name.</param>
        /// <param name="globalContext">The global context.</param>
        /// <param name="resolvedFilename">The resolved module filename, or null when unresolved.</param>
        /// <returns>The compiled module chunk.</returns>
        /// <exception cref="ScriptRuntimeException">Raised if module is not found.</exception>
        internal LuaValue RequireModuleWithData(
            string modname,
            Table globalContext,
            out string resolvedFilename,
            string preloadSearcherMessage = null
        )
        {
            this.CheckScriptOwnership(globalContext);
            resolvedFilename = null;

            Table globals = globalContext ?? _globalTable;

            WarnIfBit32CompatibilityDisabled(modname);

            // Try to get detailed resolution result with searched paths for better error messages
            IScriptLoader loader = Options.ScriptLoader;
            string filename;
            IReadOnlyList<string> searchedPaths = null;

            ReleaseDeferredValueStackSlots();
            if (loader is ScriptLoaderBase baseLoader)
            {
                ModuleResolutionResult result = baseLoader.TryResolveModuleName(modname, globals);
                filename = result.ResolvedPath;
                searchedPaths = result.SearchedPaths;
            }
            else
            {
                // Fallback for custom IScriptLoader implementations
                filename = loader.ResolveModuleName(modname, globals);
            }

            if (filename == null)
            {
                throw new ScriptRuntimeException(
                    FormatModuleNotFoundError(
                        modname,
                        searchedPaths,
                        Options.LuaCompatibleErrors,
                        preloadSearcherMessage
                    )
                );
            }

            resolvedFilename = filename;
            return LoadFile(filename, globalContext, filename);
        }

        /// <summary>
        /// Formats the "module not found" error message. When <paramref name="luaCompatibleErrors"/>
        /// is enabled, lists all paths that were searched to match reference Lua behavior.
        /// Otherwise, returns a simple message for backward compatibility.
        /// </summary>
        /// <param name="modname">The module name that was not found.</param>
        /// <param name="searchedPaths">The list of paths that were searched.</param>
        /// <param name="luaCompatibleErrors">Whether to include detailed search paths in the error.</param>
        /// <returns>A formatted error message.</returns>
        private static string FormatModuleNotFoundError(
            string modname,
            IReadOnlyList<string> searchedPaths,
            bool luaCompatibleErrors,
            string preloadSearcherMessage
        )
        {
            // When LuaCompatibleErrors is disabled, return a simple message for backward compatibility
            if (!luaCompatibleErrors)
            {
                return ZString.Concat("module '", modname, "' not found");
            }

            using Utf16ValueStringBuilder sb = ZString.CreateStringBuilder();
            sb.Append("module '");
            sb.Append(modname);
            sb.Append("' not found:");

            if (preloadSearcherMessage == null)
            {
                sb.Append("\n\tno field package.preload['");
                sb.Append(modname);
                sb.Append("']");
            }
            else
            {
                sb.Append(preloadSearcherMessage);
            }

            if (searchedPaths != null)
            {
                foreach (string path in searchedPaths)
                {
                    sb.Append("\n\tno file '");
                    sb.Append(path);
                    sb.Append('\'');
                }
            }

            return sb.ToString();
        }

        private void WarnIfBit32CompatibilityDisabled(string moduleName)
        {
            if (
                _bit32CompatibilityWarningEmitted
                || !string.Equals(moduleName, "bit32", StringComparison.Ordinal)
            )
            {
                return;
            }

            LuaCompatibilityProfile profile = CompatibilityProfile;

            if (profile.SupportsBit32Library)
            {
                return;
            }

            using Utf16ValueStringBuilder sb = ZString.CreateStringBuilder();
            sb.Append(
                "[compatibility] require('bit32') is only available when targeting Lua 5.2. Active profile: "
            );
            sb.Append(profile.DisplayName);
            sb.Append(
                ". Update Script.Options.CompatibilityVersion or ship a custom bit32 module."
            );
            string message = sb.ToString();

            StandardStreamOutput.WriteLine(this, message);

            _bit32CompatibilityWarningEmitted = true;
        }

        /// <summary>
        /// Gets or sets whether Lua 5.4 warning messages are emitted for this script.
        /// New scripts start with warnings disabled, matching the standalone Lua interpreter.
        /// </summary>
        internal bool WarningOutputEnabled
        {
            get => _warningOutputEnabled;
            set => _warningOutputEnabled = value;
        }

        /// <summary>
        /// Gets the shared metatable for a type in this script.
        /// Lua closures and CLR callbacks use the same function metatable.
        /// </summary>
        /// <param name="type">The type.</param>
        /// <returns>The metatable, or <see langword="null"/> when unavailable.</returns>
        public Table GetTypeMetatable(DataType type)
        {
            int t = (int)type.GetSharedMetatableType();

            if (t >= 0 && t < _typeMetatables.Length)
            {
                return _typeMetatables[t];
            }

            return type == DataType.Thread ? _threadTypeMetatable : null;
        }

        /// <summary>
        /// Sets the shared metatable for a type in this script.
        /// Lua closures and CLR callbacks use the same function metatable.
        /// </summary>
        /// <param name="type">A type supported by <see cref="LuaTypeExtensions.CanHaveTypeMetatables"/>.</param>
        /// <param name="metatable">The metatable, or <see langword="null"/> to remove it.</param>
        /// <exception cref="ArgumentException">The specified type does not support shared metatables.</exception>
        public void SetTypeMetatable(DataType type, Table metatable)
        {
            this.CheckScriptOwnership(metatable);

            int t = (int)type.GetSharedMetatableType();

            if (t >= 0 && t < _typeMetatables.Length)
            {
                _typeMetatables[t] = metatable;
            }
            else if (type == DataType.Thread)
            {
                _threadTypeMetatable = metatable;
            }
            else
            {
                // This cold error path must not cache arbitrary invalid enum values for the
                // lifetime of the process; the analyzer ban is intentionally suppressed here.
#pragma warning disable RS0030 // Undefined DataType values intentionally fall back to ToString().
                throw new ArgumentException("Specified type not supported : " + type.ToString());
#pragma warning restore RS0030
            }
        }

        /// <summary>
        /// Warms up the parser/lexer structures so that NovaSharp operations start faster.
        /// </summary>
        public static void WarmUp()
        {
            Script s = new(CoreModules.Basic);
            s.LoadString("return 1;");
        }

        /// <summary>
        /// Creates a new dynamic expression.
        /// </summary>
        /// <param name="code">The code of the expression.</param>
        /// <returns></returns>
        public DynamicExpression CreateDynamicExpression(string code)
        {
            int sourceId = _sources.Count;
            SourceCode source = new(ZString.Concat("__dynamic_", sourceId), code, sourceId, this);
            _sources.Add(source);

            try
            {
                DynamicExprExpression dee = LoaderFast.LoadDynamicExpr(this, source);
                SignalSourceCodeChange(source);
                return new DynamicExpression(this, code, dee);
            }
            catch
            {
                if (_sources.Count > sourceId)
                {
                    _sources.RemoveAt(sourceId);
                }

                throw;
            }
        }

        /// <summary>
        /// Creates a new dynamic expression which is actually quite static, returning always the same constant value.
        /// </summary>
        /// <param name="code">The code of the not-so-dynamic expression.</param>
        /// <param name="constant">The constant to return.</param>
        /// <returns></returns>
        public DynamicExpression CreateConstantDynamicExpression(string code, LuaValue constant)
        {
            this.CheckScriptOwnership(constant);

            return new DynamicExpression(this, code, constant);
        }

        /// <summary>
        /// Gets an execution context exposing only partial functionality, which should be used for
        /// those cases where the execution engine is not really running - for example for dynamic expression
        /// or calls from CLR to CLR callbacks
        /// </summary>
        internal ScriptExecutionContext CreateDynamicExecutionContext(CallbackFunction func = null)
        {
            return new ScriptExecutionContext(_mainProcessor, func, null, isDynamic: true);
        }

        /// <summary>
        /// Releases deferred value-stack dead slots on the processor currently executing this
        /// script before host code runs.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void ReleaseDeferredValueStackSlots()
        {
            Processor processor = _mainProcessor.ActiveProcessor;
            if (processor.IsOwnedByCurrentThread())
            {
                processor.ReleaseDeferredValueStackSlots();
            }
        }

        /// <summary>
        /// Gets the root processor that owns coroutine materialization and script execution.
        /// </summary>
        internal Processor MainProcessor
        {
            get { return _mainProcessor; }
        }

        /// <summary>
        /// Exposes the main processor for unit tests that need to inspect VM state.
        /// </summary>
        internal Processor GetMainProcessorForTests()
        {
            return _mainProcessor;
        }

        /// <summary>
        /// Exposes the compiled bytecode for unit tests that need to inspect emitted instructions.
        /// </summary>
        internal ByteCode GetByteCodeForTests()
        {
            return _byteCode;
        }

        internal int GetTrackedCoroutineCountForMemoryStatisticsForTests()
        {
            lock (_coroutinesForMemoryStatisticsSyncRoot)
            {
                return _coroutinesForMemoryStatistics.Count;
            }
        }

        internal long GetEstimatedScriptRetainedBytesForMemoryStatisticsForTests()
        {
            return EstimateScriptRetainedBytes();
        }

        /// <summary>
        /// NovaSharp (like Lua itself) provides a registry, a predefined table that can be used by any CLR code to
        /// store whatever Lua values it needs to store.
        /// Any CLR code can store data into this table, but it should take care to choose keys
        /// that are different from those used by other libraries, to avoid collisions.
        /// Typically, you should use as key a string GUID, a string containing your library name, or a
        /// userdata with the address of a CLR object in your code.
        /// </summary>
        public Table Registry { get; private set; }

        /// <summary>
        /// Gets a banner string with copyright info, link to website, version, etc.
        /// </summary>
        public static string GetBanner(string subproduct = null)
        {
            subproduct = (subproduct != null) ? (subproduct + " ") : "";

            using Utf16ValueStringBuilder sb = ZStringBuilder.Create();
            sb.AppendLine(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "NovaSharp {0}{1} [{2}]",
                    subproduct,
                    VERSION,
                    GlobalOptions.Platform.GetPlatformName()
                )
            );
            sb.AppendLine("Copyright (C) 2014-2016 Marco Mastropaolo");
            sb.AppendLine("http://www.NovaSharp.org");
            return sb.ToString();
        }

        /// <summary>
        /// Provides the owning script reference for <see cref="IScriptPrivateResource"/> consumers.
        /// </summary>
        public virtual Script OwnerScript => this;

        private static string ResolveFileNameWithLegacyFallback(
            IScriptLoader scriptLoader,
            string filename,
            Table globalContext
        )
        {
            if (scriptLoader == null)
            {
                throw new ArgumentNullException(nameof(scriptLoader));
            }

            if (scriptLoader is ScriptLoaderBase scriptLoaderBase)
            {
                return scriptLoaderBase.ResolveFileName(filename, globalContext);
            }

            MethodInfo resolveFileName = LegacyResolveFileNameMethods.GetOrAdd(
                scriptLoader.GetType(),
                static type =>
                {
                    InterfaceMapping mapping = type.GetInterfaceMap(typeof(IScriptLoader));

                    for (int i = 0; i < mapping.InterfaceMethods.Length; i++)
                    {
                        if (
                            mapping.InterfaceMethods[i].Name
                            == nameof(IScriptLoader.ResolveFileName)
                        )
                        {
                            return mapping.TargetMethods[i];
                        }
                    }

                    return null;
                }
            );

            if (resolveFileName == null)
            {
                return filename;
            }

            return (string)
                resolveFileName.Invoke(scriptLoader, new object[] { filename, globalContext });
        }

        private sealed class GlobalOptionsScope : IDisposable
        {
            public GlobalOptionsScope(ScriptGlobalOptions options, GlobalOptionsScope previousScope)
            {
                Options = options ?? throw new ArgumentNullException(nameof(options));
                PreviousScope = previousScope;
            }

            /// <summary>
            /// Gets or sets the options snapshot managed by this scope.
            /// </summary>
            public ScriptGlobalOptions Options { get; set; }

            private GlobalOptionsScope PreviousScope { get; }

            /// <summary>
            /// Restores the previously active scope when the current scope is disposed.
            /// </summary>
            public void Dispose()
            {
                ScopedGlobalOptions.Value = PreviousScope;
            }
        }

        private sealed class DefaultOptionsScope : IDisposable
        {
            private readonly ScriptOptions _snapshot;
            private bool _disposed;

            public DefaultOptionsScope(ScriptOptions defaults)
            {
                if (defaults == null)
                {
                    throw new ArgumentNullException(nameof(defaults));
                }

                _snapshot = new ScriptOptions(defaults);
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;

                ScriptOptions defaultOptions = DefaultOptions;

                defaultOptions.ScriptLoader = _snapshot.ScriptLoader;
                defaultOptions.DebugPrint = _snapshot.DebugPrint;
                defaultOptions.DebugInput = _snapshot.DebugInput;
                defaultOptions.UseLuaErrorLocations = _snapshot.UseLuaErrorLocations;
                defaultOptions.ColonOperatorClrCallbackBehaviour =
                    _snapshot.ColonOperatorClrCallbackBehaviour;
                defaultOptions.Stdin = _snapshot.Stdin;
                defaultOptions.Stdout = _snapshot.Stdout;
                defaultOptions.Stderr = _snapshot.Stderr;
                defaultOptions.TailCallOptimizationThreshold =
                    _snapshot.TailCallOptimizationThreshold;
                defaultOptions.CheckThreadAccess = _snapshot.CheckThreadAccess;
                defaultOptions.CompatibilityVersion = _snapshot.CompatibilityVersion;
                defaultOptions.HighResolutionClock = _snapshot.HighResolutionClock;
                defaultOptions.TimeProvider = _snapshot.TimeProvider;
            }
        }
    }
}
