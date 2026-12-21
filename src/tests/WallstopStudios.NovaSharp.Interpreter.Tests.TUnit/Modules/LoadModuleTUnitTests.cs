namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Modules
{
    using System;
    using System.Globalization;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;
    using WallstopStudios.NovaSharp.Interpreter.Loaders;
    using WallstopStudios.NovaSharp.Interpreter.Modules;

    internal sealed class LoadModuleTUnitTests
    {
        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task RequireCachesModuleResult(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            RecordingScriptLoader loader = new()
            {
                ModuleBody = "local name = ...; return { value = name, timestamp = os.time() }",
            };
            script.Options.ScriptLoader = loader;

            LuaValue requireFunc = script.Globals.Get("require");

            await Assert.That(requireFunc.Type).IsEqualTo(DataType.ClrFunction);

            LuaValue first = script
                .Call(requireFunc, LuaValue.NewString("modules.sample"))
                .ToScalar();
            LuaValue second = script
                .Call(requireFunc, LuaValue.NewString("modules.sample"))
                .ToScalar();

            await Assert.That(first.Type).IsEqualTo(DataType.Table);
            await Assert.That(first.Table.Get("value").String).IsEqualTo("modules.sample");
            await Assert.That(loader.LoadCount).IsEqualTo(1);
            await Assert.That(second.Table).IsSameReferenceAs(first.Table);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireReportsNativeFunctionMetadata(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);

            LuaValue info = script.DoString(
                @"
                local info = debug.getinfo(require, 'S')
                assert(info.what == 'C', 'require should report C metadata')
                assert(info.source == '=[C]', 'require source should be [C]')
                assert(info.short_src == '[C]', 'require short source should be [C]')
                assert(info.linedefined == -1, 'require should have no definition line')
                assert(info.lastlinedefined == -1, 'require should have no end line')
                return info
                "
            );

            await Assert.That(info.Type).IsEqualTo(DataType.Table);
            await Assert.That(info.Table.Get("what").String).IsEqualTo("C");
            await Assert.That(info.Table.Get("source").String).IsEqualTo("=[C]");
            await Assert.That(info.Table.Get("short_src").String).IsEqualTo("[C]");
            await Assert.That(info.Table.Get("linedefined").Number).IsEqualTo(-1d);
            await Assert.That(info.Table.Get("lastlinedefined").Number).IsEqualTo(-1d);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireReadsRegistryLoadedTableAfterPackageGlobalReplacement(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            RecordingScriptLoader loader = new()
            {
                ModuleBody = "return function(name) return name end",
            };
            script.Options.ScriptLoader = loader;

            LuaValue result = script.DoString(
                @"
                local loaded = debug.getregistry()._LOADED
                loaded['registry.module'] = 'cached'
                package.loaded = {}
                local result = require('registry.module')
                assert(result == 'cached', 'require should read the registry loaded table')
                return result
                "
            );

            await Assert.That(result.String).IsEqualTo("cached");
            await Assert.That(loader.LoadCount).IsEqualTo(0);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireReadsPrepopulatedPackageLoadedTable(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new NullResolvingScriptLoader();

            LuaValue result = script.DoString(
                @"
                package.loaded['preloaded.module'] = 'preloaded'
                local result = require('preloaded.module')
                assert(result == 'preloaded', 'require should use package.loaded')
                return result
                "
            );

            await Assert.That(result.String).IsEqualTo("preloaded");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task PackagePreloadIsInitializedByVersion(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);

            LuaValue result = script.DoString(
                @"
                local packagePreload = package.preload
                assert(type(packagePreload) == 'table', 'package.preload should be a table')
                local registryPreload = debug.getregistry()._PRELOAD
                local summary = tostring(type(registryPreload)) .. '|' .. tostring(registryPreload == packagePreload)
                print(summary)
                return summary
                "
            );

            string expected = version == LuaCompatibilityVersion.Lua51 ? "nil|false" : "table|true";
            await Assert.That(result.String).IsEqualTo(expected);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireUsesPackagePreloadBeforeScriptLoader(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            RecordingScriptLoader loader = new()
            {
                ModuleBody = "local name = ...; return 'file:' .. tostring(name)",
            };
            script.Options.ScriptLoader = loader;

            LuaValue result = script.DoString(
                @"
                local calls = {}
                package.preload['preload.priority'] = function(...)
                    local name, data = ...
                    local index = #calls
                    calls[index + 1] = tostring(name)
                    calls[index + 2] = tostring(select('#', ...))
                    calls[index + 3] = tostring(data)
                    return { name = name, data = data }
                end
                local module = require('preload.priority')
                assert(module.name == 'preload.priority')
                assert(module.data == nil or module.data == ':preload:')
                local summary = table.concat(calls, '|') .. '|' .. tostring(module.name) .. '|' .. tostring(package.loaded['preload.priority'] == module)
                print(summary)
                return summary
                "
            );

            string expectedData = version >= LuaCompatibilityVersion.Lua54 ? ":preload:" : "nil";
            string expectedCount = version == LuaCompatibilityVersion.Lua51 ? "1" : "2";
            await Assert
                .That(result.String)
                .IsEqualTo(
                    "preload.priority|"
                        + expectedCount
                        + "|"
                        + expectedData
                        + "|preload.priority|true"
                );
            await Assert.That(loader.LoadCount).IsEqualTo(0);
            await Assert.That(loader.ResolveCount).IsEqualTo(0);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireCachesPreloadResultsAndNestedChains(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new NullResolvingScriptLoader();

            LuaValue result = script.DoString(
                @"
                local loadCount = 0
                package.preload['preload.inner'] = function(name)
                    loadCount = loadCount + 1
                    return 'inner:' .. tostring(name)
                end
                package.preload['preload.outer'] = function(name)
                    return { name = name, inner = require('preload.inner') }
                end
                local first = require('preload.outer')
                local second = require('preload.outer')
                local innerSecond = require('preload.inner')
                assert(first == second)
                assert(first.inner == 'inner:preload.inner')
                assert(innerSecond == first.inner)
                assert(loadCount == 1)
                package.preload['preload.nil'] = function() return nil end
                assert(require('preload.nil') == true)
                assert(package.loaded['preload.nil'] == true)
                package.preload['preload.cached'] = function() error('should not run') end
                package.loaded['preload.cached'] = 'cached'
                assert(require('preload.cached') == 'cached')
                local summary = tostring(loadCount) .. '|' .. first.inner .. '|' .. tostring(require('preload.nil'))
                print(summary)
                return summary
                "
            );

            await Assert.That(result.String).IsEqualTo("1|inner:preload.inner|true");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequirePreloadReturnsVersionedLoaderData(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new NullResolvingScriptLoader();

            LuaValue result = script.DoString(
                @"
                package.preload['preload.tuple'] = function(name)
                    return 'module:' .. tostring(name)
                end
                local moduleName, loaderData = require('preload.tuple')
                local summary = tostring(moduleName) .. '|' .. tostring(loaderData)
                print(summary)
                return summary
                "
            );

            string expectedData = version >= LuaCompatibilityVersion.Lua54 ? ":preload:" : "nil";
            await Assert.That(result.String).IsEqualTo("module:preload.tuple|" + expectedData);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequirePreloadUsesRegistryTableInLua52Plus(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new NullResolvingScriptLoader();

            LuaValue result = script.DoString(
                @"
                package.preload['preload.first'] = function() return 'first' end
                package.preload['preload.second'] = function() return 'second' end
                local registry = debug.getregistry()
                if registry._PRELOAD ~= nil then
                    registry._PRELOAD['preload.third'] = function() return 'third' end
                end
                local results = { require('preload.first'), (require('preload.second')) }
                if registry._PRELOAD ~= nil then
                    results[#results + 1] = require('preload.third')
                end
                local summary = table.concat(results, '|')
                print(summary)
                return summary
                "
            );

            string expected =
                version == LuaCompatibilityVersion.Lua51 ? "first|second" : "first|second|third";
            await Assert.That(result.String).IsEqualTo(expected);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequirePackageReplacementMatchesReferenceSemantics(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new NullResolvingScriptLoader();

            LuaValue result = script.DoString(
                @"
                local originalPreload = package.preload
                originalPreload['preload.original'] = function() return 'original' end
                package.preload = { ['preload.replacement'] = function() return 'replacement' end }
                local replacementOk = pcall(require, 'preload.replacement')
                local originalOk, originalValue = pcall(require, 'preload.original')
                package.preload = originalPreload
                local originalPackage = package
                package = { preload = { ['preload.global'] = function() return 'replaced-global' end } }
                originalPreload['preload.global'] = function() return 'bound-global' end
                local globalOk, globalValue = pcall(require, 'preload.global')
                package = originalPackage
                local summary = tostring(replacementOk) .. '|' .. tostring(originalOk) .. '|' .. tostring(originalOk and originalValue or 'failed') .. '|' .. tostring(globalOk) .. '|' .. tostring(globalOk and globalValue or 'failed')
                print(summary)
                return summary
                "
            );

            string expected =
                version == LuaCompatibilityVersion.Lua51
                    ? "true|false|failed|true|bound-global"
                    : "false|true|original|true|bound-global";
            await Assert.That(result.String).IsEqualTo(expected);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        public async Task RequireRejectsNonTablePackagePreloadInLua51(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new NullResolvingScriptLoader();

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.DoString(
                    @"
                    package.preload = 'not-a-table'
                    return require('preload.invalid')
                    "
                )
            );

            await Assert.That(exception.Message).Contains("'package.preload' must be a table");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireReportsInvalidPreloadValueAsSearcherError(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.LuaCompatibleErrors = true;
            script.Options.ScriptLoader = new NullResolvingScriptLoader();

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.DoString(
                    @"
                    package.preload['preload.invalid'] = 'notafunction'
                    return require('preload.invalid')
                    "
                )
            );

            string suffix =
                version >= LuaCompatibilityVersion.Lua54 ? "\n\tnotafunction" : "notafunction";
            await Assert
                .That(exception.Message)
                .IsEqualTo("module 'preload.invalid' not found:" + suffix);

            string tableError = CapturePreloadRequireError(
                script,
                "package.preload['preload.table'] = {}; return require('preload.table')"
            );
            await Assert.That(tableError).IsEqualTo("module 'preload.table' not found:");

            string booleanError = CapturePreloadRequireError(
                script,
                "package.preload['preload.boolean'] = true; return require('preload.boolean')"
            );
            await Assert.That(booleanError).IsEqualTo("module 'preload.boolean' not found:");

            string numberSuffix = version >= LuaCompatibilityVersion.Lua54 ? "\n\t123" : "123";
            string numberError = CapturePreloadRequireError(
                script,
                "package.preload['preload.number'] = 123; return require('preload.number')"
            );
            await Assert
                .That(numberError)
                .IsEqualTo("module 'preload.number' not found:" + numberSuffix);

            string emptySuffix = version >= LuaCompatibilityVersion.Lua54 ? "\n\t" : string.Empty;
            string emptyError = CapturePreloadRequireError(
                script,
                "package.preload['preload.empty'] = ''; return require('preload.empty')"
            );
            await Assert
                .That(emptyError)
                .IsEqualTo("module 'preload.empty' not found:" + emptySuffix);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireCachesTrueWhenLoaderReturnsNothing(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            RecordingScriptLoader loader = new() { ModuleBody = "return nil" };
            script.Options.ScriptLoader = loader;

            LuaValue requireFunc = script.Globals.Get("require");
            LuaValue result = script.Call(requireFunc, LuaValue.NewString("nil.module")).ToScalar();

            LuaValue cached = script
                .Globals.Get("package")
                .Table.Get("loaded")
                .Table.Get("nil.module");

            await Assert.That(result.Type).IsEqualTo(DataType.Boolean);
            await Assert.That(result.Boolean).IsTrue();
            await Assert.That(loader.LoadCount).IsEqualTo(1);
            await Assert.That(cached.Boolean).IsTrue();
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireHonorsLoadedTableIndexMetamethod(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            RecordingScriptLoader loader = new()
            {
                ModuleBody = "return function(name) return name end",
            };
            script.Options.ScriptLoader = loader;

            LuaValue result = script.DoString(
                @"
                local loaded = debug.getregistry()._LOADED
                setmetatable(loaded, {
                    __index = function(_, key)
                        if key == 'indexed.module' then
                            return 'from_index'
                        end
                    end,
                })
                local result = require('indexed.module')
                assert(result == 'from_index', 'require should follow the loaded __index')
                return result
                "
            );

            await Assert.That(result.String).IsEqualTo("from_index");
            await Assert.That(loader.LoadCount).IsEqualTo(0);
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task RequireHonorsLoadedTableNewIndexMetamethod(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            RecordingScriptLoader loader = new() { ModuleBody = "return 'value'" };
            script.Options.ScriptLoader = loader;

            LuaValue function = script.LoadFunction(
                @"
                function()
                    local loaded = debug.getregistry()._LOADED
                    setmetatable(loaded, {
                        __newindex = function(target, key, value)
                            rawset(target, key, 'stored_' .. tostring(value))
                        end,
                    })
                    local result = require('indexed.module')
                    assert(result == 'stored_value', 'require should follow the loaded __newindex')
                    return result
                end
                "
            );

            LuaValue result = script.Call(function);

            await Assert.That(result.String).IsEqualTo("stored_value");
            await Assert.That(loader.LoadCount).IsEqualTo(1);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        public async Task RequireDetectsLua51ModuleLoadLoops(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new RecordingScriptLoader
            {
                ModuleBody = "return require('loop.module')",
            };

            LuaValue function = script.LoadFunction("function() return require('loop.module') end");
            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.Call(function)
            );

            await Assert
                .That(exception.Message)
                .Contains("loop or previous error loading module 'loop.module'");
        }

        [global::TUnit.Core.Test]
        [LuaVersionsFrom(LuaCompatibilityVersion.Lua52)]
        public async Task RequireBoundsLua52PlusRecursiveNativeLoads(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new RecordingScriptLoader
            {
                ModuleBody = "return require('loop.module')",
            };

            LuaValue function = script.LoadFunction("function() return require('loop.module') end");
            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.Call(function)
            );

            await Assert.That(exception.Message).Contains("C stack overflow");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireAllowsSeventeenModuleChain(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new RecordingScriptLoader
            {
                ModuleBody =
                    "local name = ...; local n = tonumber(name); if n < 17 then return require(tostring(n + 1)) end; return 'ok'",
            };

            LuaValue function = script.LoadFunction("function() return require('1') end");
            LuaValue result = script.Call(function).ToScalar();

            await Assert.That(result.String).IsEqualTo("ok");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireAllowsChainUpToSharedSynchronousEntryCeiling(
            LuaCompatibilityVersion version
        )
        {
            int lastModule = Processor.MaxSynchronousEntryDepth - 1;
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new RecordingScriptLoader
            {
                ModuleBody =
                    "local name = ...; local n = tonumber(name); if n < "
                    + lastModule.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + " then return require(tostring(n + 1)) end; return 'ok'",
            };

            LuaValue function = script.LoadFunction("function() return require('1') end");
            LuaValue result = script.Call(function).ToScalar();

            await Assert.That(result.String).IsEqualTo("ok").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireBoundsChainBeyondSharedSynchronousEntryCeiling(
            LuaCompatibilityVersion version
        )
        {
            int tooManyModules = Processor.MaxSynchronousEntryDepth;
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new RecordingScriptLoader
            {
                ModuleBody =
                    "local name = ...; local n = tonumber(name); if n < "
                    + tooManyModules.ToString(CultureInfo.InvariantCulture)
                    + " then return require(tostring(n + 1)) end; return 'ok'",
            };

            LuaValue function = script.LoadFunction("function() return require('1') end");
            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.Call(function)
            );

            await Assert.That(exception.Message).Contains("C stack overflow").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        [System.Diagnostics.CodeAnalysis.SuppressMessage(
            "Design",
            "CA1031:Do not catch general exception types",
            Justification = "Worker thread exceptions must be marshaled back to the test thread."
        )]
        public async Task RequireChainFitsOneMiBBoundedThreadStack(LuaCompatibilityVersion version)
        {
            const int oneMiBStackSize = 1024 * 1024;
            int lastModule = Processor.MaxSynchronousEntryDepth - 1;
            string result = null;
            Exception failure = null;
            Thread thread = new(
                () =>
                {
                    try
                    {
                        Script script = CreateScriptWithVersion(version);
                        script.Options.ScriptLoader = new RecordingScriptLoader
                        {
                            ModuleBody =
                                "local name = ...; local n = tonumber(name); if n < "
                                + lastModule.ToString(CultureInfo.InvariantCulture)
                                + " then return require(tostring(n + 1)) end; return 'ok'",
                        };
                        LuaValue function = script.LoadFunction(
                            "function() return require('1') end"
                        );
                        result = script.Call(function).ToScalar().String;
                    }
                    catch (Exception exception)
                    {
                        failure = exception;
                    }
                },
                oneMiBStackSize
            )
            {
                IsBackground = true,
            };
            thread.Start();

            bool exited = thread.Join(TimeSpan.FromSeconds(30));

            await Assert.That(exited).IsTrue().ConfigureAwait(false);
            await Assert.That(failure).IsNull().ConfigureAwait(false);
            await Assert.That(result).IsEqualTo("ok").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireAllowsDeepLoadedLookupChain(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);

            LuaValue result = script.DoString(
                @"
local loaded = debug.getregistry()._LOADED
local remaining = 30
setmetatable(loaded, {
    __index = function(_, key)
        if remaining > 0 then
            remaining = remaining - 1
            return require('chain' .. remaining)
        end
        return 'ok'
    end,
})
local result = require('chain30')
assert(result == 'ok', 'deep require chain failed: ' .. tostring(result))
return result
"
            );

            await Assert.That(result.String).IsEqualTo("ok").ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireBoundsRecursiveCacheHooks(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            LuaValue function = script.LoadFunction(
                @"
                function()
                    local loaded = debug.getregistry()._LOADED
                    setmetatable(loaded, {
                        __index = function(_, key)
                            return require(key)
                        end,
                    })
                    return require('cache.loop')
                end
                "
            );

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.Call(function)
            );

            await Assert.That(exception.Message).Contains("C stack overflow");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireFallsBackToRegistryWhenCallerEnvironmentHasNoPackage(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            Table customEnvironment = new(script);
            customEnvironment.Set("require", script.Globals.Get("require"));
            LuaValue function = script.LoadFunction(
                "function() return require('math') end",
                customEnvironment
            );

            LuaValue result = script.Call(function).ToScalar();

            await Assert.That(result.Table).IsSameReferenceAs(script.Globals.Get("math").Table);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireWorksInCustomEnvironmentWhenPrimaryGlobalsLackLoadMethods(
            LuaCompatibilityVersion version
        )
        {
            CoreModules modules = CoreModulePresets.Complete & ~CoreModules.LoadMethods;
            Script script = new Script(version, modules);
            RecordingScriptLoader loader = new()
            {
                ModuleBody = "local name = ...; return 'file:' .. name",
            };
            script.Options.ScriptLoader = loader;
            Table customEnvironment = new(script);
            customEnvironment.RegisterCoreModules(CoreModules.LoadMethods);

            LuaValue preloadFunction = script.LoadFunction(
                @"
                function()
                    package.preload['custom.preload'] = function(name)
                        return 'preload:' .. name
                    end
                    return require('custom.preload')
                end
                ",
                customEnvironment
            );
            LuaValue preloadResult = script.Call(preloadFunction).ToScalar();
            LuaValue fileFunction = script.LoadFunction(
                "function() return require('custom.file') end",
                customEnvironment
            );
            LuaValue fileResult = script.Call(fileFunction).ToScalar();

            await Assert.That(preloadResult.String).IsEqualTo("preload:custom.preload");
            await Assert.That(fileResult.String).IsEqualTo("file:custom.file");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireUsesCustomEnvironmentPackagePreloadWhenPrimaryAlsoRegistersLoadMethods(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            LuaValue primaryPreload = script.LoadFunction(
                "function() package.preload['custom.env'] = function() return 'primary' end end"
            );
            script.Call(primaryPreload);
            Table customEnvironment = new(script);
            customEnvironment.RegisterCoreModules(CoreModules.LoadMethods);

            LuaValue function = script.LoadFunction(
                @"
                function()
                    package.preload['custom.env'] = function(name)
                        return 'custom:' .. name
                    end
                    return require('custom.env')
                end
                ",
                customEnvironment
            );
            LuaValue result = script.Call(function).ToScalar();

            await Assert.That(result.String).IsEqualTo("custom:custom.env");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireCustomEnvironmentPreloadIsIsolatedFromPrimary(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new NullResolvingScriptLoader();
            Table customEnvironment = new(script);
            customEnvironment.RegisterCoreModules(CoreModules.LoadMethods);

            LuaValue customPreload = customEnvironment.Get("package").Table.Get("preload");
            LuaValue primaryPreload = script.Globals.Get("package").Table.Get("preload");
            await Assert.That(customPreload.Table).IsNotSameReferenceAs(primaryPreload.Table);

            LuaValue setCustomPreload = script.LoadFunction(
                "function() package.preload['isolation.module'] = function() return 'custom' end end",
                customEnvironment
            );
            script.Call(setCustomPreload);

            await Assert.That(primaryPreload.Table.Get("isolation.module").IsNil).IsTrue();
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireUsesRegisteredRequireStateRatherThanCallerEnvironmentPreload(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            LuaValue primaryPreload = script.LoadFunction(
                "function() package.preload['binding.env'] = function() return 'primary' end end"
            );
            script.Call(primaryPreload);

            Table callerEnvironment = new(script);
            callerEnvironment.Set("require", script.Globals.Get("require"));
            LuaValue callerPackage = LuaValue.NewTable(script);
            callerEnvironment.Set("package", callerPackage);
            callerPackage.Table.Set("preload", LuaValue.NewTable(script));
            LuaValue callerPreload = script.LoadFunction(
                "function() package.preload['binding.env'] = function() return 'caller' end end",
                callerEnvironment
            );
            script.Call(callerPreload);
            LuaValue function = script.LoadFunction(
                "function() return require('binding.env') end",
                callerEnvironment
            );
            LuaValue result = script.Call(function).ToScalar();

            await Assert.That(result.String).IsEqualTo("primary");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        public async Task RequireSavedLua51RequireKeepsOriginalPackageBindingAfterReRegistration(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new NullResolvingScriptLoader();
            LuaValue savedRequire = script.Globals.Get("require");
            LuaValue oldPreloadLoader = script.LoadFunction("function() return 'old' end");
            script
                .Globals.Get("package")
                .Table.Get("preload")
                .Table.Set("binding.old", oldPreloadLoader);

            LuaValue newPackage = LuaValue.NewTable(script);
            LuaValue newPreload = LuaValue.NewTable(script);
            LuaValue newPreloadLoader = script.LoadFunction("function() return 'new' end");
            newPreload.Table.Set("binding.new", newPreloadLoader);
            newPackage.Table.Set("preload", newPreload);
            script.Globals.Set("package", newPackage);

            script.Globals.RegisterCoreModules(CoreModules.LoadMethods);

            LuaValue newRequire = script.Globals.Get("require");
            await Assert.That(newRequire.Callback).IsNotSameReferenceAs(savedRequire.Callback);
            LuaValue invoke = script.LoadFunction("function(req, name) return req(name) end");
            LuaValue oldResult = script
                .Call(invoke, savedRequire, LuaValue.NewString("binding.old"))
                .ToScalar();
            LuaValue newResult = script
                .Call(invoke, newRequire, LuaValue.NewString("binding.new"))
                .ToScalar();

            await Assert.That(oldResult.String).IsEqualTo("old");
            await Assert.That(newResult.String).IsEqualTo("new");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireReadsRegistryLoadedThroughIndexHook(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new NullResolvingScriptLoader();

            LuaValue result = script.DoString(
                @"
                local registry = debug.getregistry()
                local loaded = registry._LOADED
                loaded['registry.hook.module'] = 'cached'
                registry._LOADED = nil
                setmetatable(registry, {
                    __index = function(_, key)
                        if key == '_LOADED' then
                            return loaded
                        end
                    end,
                })
                local result = require('registry.hook.module')
                assert(result == 'cached', 'require should honor the registry __index')
                return result
                "
            );

            await Assert.That(result.String).IsEqualTo("cached");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        public async Task RequireUsesPerScriptUserdataSentinel(LuaCompatibilityVersion version)
        {
            Script firstScript = CreateScriptWithVersion(version);
            Script secondScript = CreateScriptWithVersion(version);
            firstScript.Options.ScriptLoader = new RecordingScriptLoader
            {
                ModuleBody = "return 'value'",
            };
            secondScript.Options.ScriptLoader = new RecordingScriptLoader
            {
                ModuleBody = "return 'value'",
            };

            const string captureSentinel =
                @"
                function()
                    local seen
                    setmetatable(debug.getregistry()._LOADED, {
                        __newindex = function(target, key, value)
                            seen = value
                            rawset(target, key, value)
                        end,
                    })
                    require('sentinel.module')
                    return seen
                end
                ";

            LuaValue firstSentinel = firstScript.Call(firstScript.LoadFunction(captureSentinel));
            LuaValue secondSentinel = secondScript.Call(secondScript.LoadFunction(captureSentinel));

            await Assert.That(firstSentinel.Type).IsEqualTo(DataType.UserData);
            await Assert.That(secondSentinel.Type).IsEqualTo(DataType.UserData);
            await Assert.That(firstSentinel.UserData).IsNotSameReferenceAs(secondSentinel.UserData);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        public async Task RequireReportsPreviousLua51LoaderErrorOnNextCall(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new RecordingScriptLoader
            {
                ModuleBody = "error('boom')",
            };
            LuaValue requireFunc = script.Globals.Get("require");

            ScriptRuntimeException first = Assert.Throws<ScriptRuntimeException>(() =>
                script.Call(requireFunc, LuaValue.NewString("broken.module"))
            );
            ScriptRuntimeException second = Assert.Throws<ScriptRuntimeException>(() =>
                script.Call(requireFunc, LuaValue.NewString("broken.module"))
            );

            await Assert.That(first.Message).Contains("boom");
            await Assert
                .That(second.Message)
                .Contains("loop or previous error loading module 'broken.module'");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        public async Task RequireLua51SentinelDrivesNewIndexBeforeLoaderResult(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            RecordingScriptLoader loader = new()
            {
                ModuleBody =
                    "assert(type(package.loaded['indexed.module']) == 'userdata'); return 'value'",
            };
            script.Options.ScriptLoader = loader;

            LuaValue function = script.LoadFunction(
                @"
                function()
                    local loaded = debug.getregistry()._LOADED
                    setmetatable(loaded, {
                        __newindex = function(target, key, value)
                            rawset(target, key, value)
                        end,
                    })
                    return require('indexed.module')
                end
                "
            );

            LuaValue result = script.Call(function);

            await Assert.That(result.String).IsEqualTo("value");
            await Assert.That(loader.LoadCount).IsEqualTo(1);
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireCoercesModuleNameBeforeCacheLookup(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new NullResolvingScriptLoader();

            LuaValue result = script.DoString(
                @"
                package.loaded['5'] = 'cached'
                local result = require(5)
                assert(result == 'cached', 'require should coerce the name before lookup')
                return result
                "
            );

            await Assert.That(result.String).IsEqualTo("cached");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireReadsRegistryLoadedTableWhenPackageGlobalIsNil(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new NullResolvingScriptLoader();

            LuaValue result = script.DoString(
                @"
                local loaded = debug.getregistry()._LOADED
                loaded['nil.package'] = 'cached'
                package = nil
                local result = require('nil.package')
                assert(result == 'cached', 'require should use the registry loaded table')
                return result
                "
            );

            await Assert.That(result.String).IsEqualTo("cached");
            await Assert.That(script.Globals.Get("package").IsNil).IsTrue();
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequireHonorsMetatableOnNonTableRegistryLoadedValue(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new NullResolvingScriptLoader();

            LuaValue result = script.DoString(
                @"
                debug.setmetatable(false, {
                    __index = function(_, key)
                        if key == 'boolean.module' then
                            return 'cached'
                        end
                    end,
                })
                debug.getregistry()._LOADED = false
                local result = require('boolean.module')
                assert(result == 'cached', 'require should index a non-table loaded value')
                return result
                "
            );

            await Assert.That(result.String).IsEqualTo("cached");
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task RequirePassesAndReturnsLoaderDataByVersion(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            RecordingScriptLoader loader = new()
            {
                ModuleBody =
                    "local name, data = ...; return { name = name, data = data, count = select('#', ...) }",
            };
            script.Options.ScriptLoader = loader;

            LuaValue result = script.Call(
                script.Globals.Get("require"),
                LuaValue.NewString("loader.data.module")
            );
            LuaValue module = result.Type == DataType.Tuple ? result.Tuple[0] : result;
            LuaValue returnedData = result.Type == DataType.Tuple ? result.Tuple[1] : LuaValue.Nil;

            await Assert.That(module.Table.Get("name").String).IsEqualTo("loader.data.module");
            if (version == LuaCompatibilityVersion.Lua51)
            {
                await Assert.That(module.Table.Get("data").IsNil).IsTrue();
                await Assert.That(module.Table.Get("count").Number).IsEqualTo(1d);
            }
            else
            {
                await Assert.That(module.Table.Get("data").String).IsEqualTo("loader.data.module");
                await Assert.That(module.Table.Get("count").Number).IsEqualTo(2d);
            }

            if (version >= LuaCompatibilityVersion.Lua54)
            {
                await Assert.That(result.Type).IsEqualTo(DataType.Tuple);
                await Assert.That(returnedData.String).IsEqualTo("loader.data.module");
            }
            else
            {
                await Assert.That(result.Type).IsEqualTo(DataType.Table);
            }
        }

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task ReRegisteringLoadMethodsKeepsRegistryLoadedCache(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new NullResolvingScriptLoader();
            LuaValue registryLoaded = script.Registry.RawGet("_LOADED");
            registryLoaded.Table.Set("reload.module", LuaValue.NewString("cached"));
            LuaValue package = script.Globals.Get("package");
            package.Table.Set("loaded", LuaValue.NewTable(script));

            LuaValue definePreload = script.LoadFunction(
                "function() package.preload['reload.preload'] = function() return 'preload-cached' end end"
            );
            script.Call(definePreload);
            LuaValue packagePreload = package.Table.Get("preload");
            if (version >= LuaCompatibilityVersion.Lua52)
            {
                package.Table.Set("preload", LuaValue.NewTable(script));
            }

            script.Globals.RegisterCoreModules(CoreModules.LoadMethods);

            LuaValue function = script.LoadFunction(
                "function() return require('reload.module') end"
            );
            LuaValue result = script.Call(function);
            LuaValue preloadFunction = script.LoadFunction(
                "function() return require('reload.preload') end"
            );
            LuaValue preloadResult = script.Call(preloadFunction).ToScalar();

            await Assert.That(result.String).IsEqualTo("cached");
            await Assert.That(preloadResult.String).IsEqualTo("preload-cached");
            await Assert
                .That(script.Globals.Get("package").Table.Get("loaded").Table)
                .IsSameReferenceAs(registryLoaded.Table);
            await Assert
                .That(script.Globals.Get("package").Table.Get("preload").Table)
                .IsSameReferenceAs(packagePreload.Table);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task RequireThrowsWhenModuleCannotBeResolved(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new NullResolvingScriptLoader();

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.DoString("return require('missing.module')")
            );

            await Assert.That(exception.Message).Contains("module 'missing.module' not found");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task RequireErrorListsSearchedPathsWhenLuaCompatibleErrorsEnabled(
            LuaCompatibilityVersion version
        )
        {
            // Test that when LuaCompatibleErrors is enabled and a module is not found,
            // the error message lists all searched paths matching reference Lua behavior
            Script script = CreateScriptWithVersion(version);
            script.Options.LuaCompatibleErrors = true;
            script.Options.ScriptLoader = new PathListingScriptLoader();

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.DoString("return require('nonexistent_module')")
            );

            // Verify the error message format matches reference Lua:
            // module 'foo' not found:
            //     no field package.preload['foo']
            //     no file './foo.lua'
            //     ...
            await Assert.That(exception.Message).Contains("module 'nonexistent_module' not found:");
            await Assert
                .That(exception.Message)
                .Contains("no field package.preload['nonexistent_module']");
            await Assert.That(exception.Message).Contains("no file './nonexistent_module.lua'");
            await Assert
                .That(exception.Message)
                .Contains("no file '/usr/share/lua/nonexistent_module.lua'");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task RequireErrorShowsSimpleMessageWhenLuaCompatibleErrorsDisabled(
            LuaCompatibilityVersion version
        )
        {
            // Test that when LuaCompatibleErrors is disabled (default), the error message
            // is simple for backward compatibility
            Script script = CreateScriptWithVersion(version);
            script.Options.LuaCompatibleErrors = false;
            script.Options.ScriptLoader = new PathListingScriptLoader();

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.DoString("return require('nonexistent_module')")
            );

            // Verify the error message is simple (no search paths listed)
            await Assert.That(exception.Message).IsEqualTo("module 'nonexistent_module' not found");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task LoadReturnsTupleWithErrorWhenReaderYieldsNonString(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            LuaValue loadResult = script.DoString(
                @"
                local called = false
                local function badreader()
                    if called then
                        return nil
                    end
                    called = true
                    return {}
                end

                return load(badreader)
            "
            );

            await Assert.That(loadResult.Type).IsEqualTo(DataType.Tuple);
            await Assert.That(loadResult.Tuple[0].IsNil).IsTrue();
            await Assert
                .That(loadResult.Tuple[1].String)
                .Contains("reader function must return a string");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task LoadPropagatesDecoratedMessageWhenReaderThrowsSyntaxError(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            script.Globals["throw_reader_helper"] = LuaValue.NewCallback(
                (_, _) => throw new SyntaxErrorException("reader failure")
            );

            LuaValue loadResult = script.DoString(
                @"
                local function throwing_reader()
                    return throw_reader_helper()
                end
                return load(throwing_reader)
                "
            );

            await Assert.That(loadResult.Type).IsEqualTo(DataType.Tuple);
            await Assert.That(loadResult.Tuple[0].IsNil).IsTrue();
            await Assert.That(loadResult.Tuple[1].String).Contains("reader failure");
            await Assert.That(loadResult.Tuple[1].String).Contains("chunk_");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task LoadConcatenatesReaderFragmentsAndUsesProvidedEnvironment(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            LuaValue result = script.DoString(
                @"
                local fragments = { 'return ', 'value', nil }
                local index = 0
                local reader = function()
                    index = index + 1
                    return fragments[index]
                end
                local env = { value = 123 }
                local chunk, err = load(reader, 'chunk-fragments', 't', env)
                assert(chunk ~= nil and err == nil)
                return chunk()
                "
            );

            await Assert.That(result.Number).IsEqualTo(123d);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51, 1)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51, 128)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52, 1)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52, 128)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53, 1)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53, 128)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54, 1)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54, 128)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55, 1)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55, 128)]
        public async Task LoadReaderAggregatesFragmentCounts(
            LuaCompatibilityVersion version,
            int fragmentCount
        )
        {
            Script script = CreateScriptWithVersion(version);
            LuaValue result = script.DoString(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $@"
                local fragment_count = {fragmentCount}
                local emitted = 0
                local reader = function()
                    emitted = emitted + 1
                    if emitted == 1 then
                        return 'local total = 0\n'
                    end
                    if emitted <= fragment_count + 1 then
                        return 'total = total + 1\n'
                    end
                    if emitted == fragment_count + 2 then
                        return 'return total'
                    end
                    return nil
                end
                local chunk, err = load(reader, 'chunk-many-fragments')
                if chunk == nil then
                    error(err)
                end
                return chunk()
                "
                )
            );

            await Assert.That(result.Number).IsEqualTo((double)fragmentCount);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51, 42d)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52, null)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53, null)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54, null)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55, null)]
        public async Task LoadReaderHandlesEmptyStringByVersion(
            LuaCompatibilityVersion version,
            double? expectedNumber
        )
        {
            Script script = CreateScriptWithVersion(version);
            LuaValue result = script.DoString(
                @"
                local emitted = 0
                local reader = function()
                    emitted = emitted + 1
                    if emitted == 1 then
                        return ''
                    end
                    if emitted == 2 then
                        return 'return 42'
                    end
                    return nil
                end
                local chunk, err = load(reader, 'chunk-empty-fragment')
                if chunk == nil then
                    error(err)
                end
                local value = chunk()
                if value == nil then
                    return nil
                end
                return value
                "
            );

            if (expectedNumber.HasValue)
            {
                await Assert.That(result.Number).IsEqualTo(expectedNumber.Value);
            }
            else
            {
                await Assert.That(result.IsNil).IsTrue();
            }
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task LoadReaderUsesFirstReturnValueWhenReaderReturnsMultipleValues(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            LuaValue result = script.DoString(
                @"
                local emitted = false
                local reader = function()
                    if emitted then
                        return nil, 'ignored'
                    end
                    emitted = true
                    return 'return 77', 'ignored'
                end
                local chunk, err = load(reader, 'chunk-multiple-reader-results')
                if chunk == nil then
                    error(err)
                end
                return chunk()
                "
            );

            await Assert.That(result.Number).IsEqualTo(77d);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task LoadCompilesStringChunksAndUsesProvidedSourceName(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            Table env = new(script);
            env["value"] = LuaValue.NewNumber(321);

            LuaValue chunk = script.LoadString("return value", env, "chunk-string");
            LuaValue result = script.Call(chunk);

            await Assert.That(result.Number).IsEqualTo(321d);

            LuaValue failingChunk = script.LoadString(
                "error('boom')",
                new Table(script),
                "chunk-string"
            );

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.Call(failingChunk)
            );

            string message = exception.DecoratedMessage ?? exception.Message;
            await Assert.That(message).Contains("chunk-string");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task LoadRejectsChunkSourcesThatAreNeitherStringNorFunction(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.DoString("load(true)")
            );

            await Assert.That(exception.Message).Contains("function expected");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task LoadReturnsTupleWithSyntaxErrorWhenStringIsInvalidLua52Plus(
            LuaCompatibilityVersion version
        )
        {
            // Lua 5.2+ load() accepts strings directly
            Script script = CreateScriptWithVersion(version);
            LuaValue result = script.DoString("return load('function(')");

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple);
            await Assert.That(result.Tuple[0].IsNil).IsTrue();
            await Assert.That(result.Tuple[1].String).Contains("unexpected symbol near '('");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        public async Task LoadRejectsStringArgumentInLua51(LuaCompatibilityVersion version)
        {
            // Lua 5.1 load() only accepts functions, not strings (use loadstring for strings)
            Script script = CreateScriptWithVersion(version);

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.DoString("return load('function(')")
            );

            await Assert.That(exception.Message).Contains("function expected");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        public async Task LoadstringReturnsTupleWithSyntaxErrorWhenStringIsInvalid(
            LuaCompatibilityVersion version
        )
        {
            // Lua 5.1 uses loadstring for string chunks
            Script script = CreateScriptWithVersion(version);
            LuaValue result = script.DoString("return loadstring('function(')");

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple);
            await Assert.That(result.Tuple[0].IsNil).IsTrue();
            await Assert.That(result.Tuple[1].String).Contains("unexpected symbol near '('");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task LoadFileSafeUsesSafeEnvironmentWhenNotProvided(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            RecordingScriptLoader loader = new() { ModuleBody = "return marker" };
            script.Options.ScriptLoader = loader;
            script.Globals["marker"] = LuaValue.NewString("global");

            LuaValue executionResult = script.DoString(
                "local fn = loadfilesafe('safe.lua'); return fn()"
            );

            await Assert.That(executionResult.String).IsEqualTo("global");
            await Assert.That(loader.LoadCount).IsEqualTo(1);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        public async Task LoadSafeThrowsWhenEnvironmentCannotBeRetrieved(
            LuaCompatibilityVersion version
        )
        {
            // This test is for Lua 5.1 only, where _ENV is always captured for setfenv/getfenv compatibility.
            // In Lua 5.2+, if the calling function doesn't reference globals, it won't have _ENV as an upvalue,
            // and loadsafe will successfully find the global environment from the script's globals.
            //
            // For Lua 5.1: We can test that when _ENV is nil in the calling function, loadsafe fails.
            // The inner function must NOT reference any globals (otherwise it would fail before calling loadsafe).
            Script script = CreateScriptWithVersion(version);

            LuaValue result = script.DoString(
                @"
                local original_env = _ENV
                local ls = loadsafe
                local pc = pcall
                _ENV = nil
                -- In Lua 5.1, even though we only use locals, _ENV is still captured as an upvalue.
                -- So when loadsafe looks for _ENV, it finds nil and fails.
                local ok, err = pc(function() return ls('return 1') end)
                _ENV = original_env
                return ok, err
                "
            );

            await Assert.That(result.Tuple[0].Boolean).IsFalse();
            await Assert
                .That(result.Tuple[1].String)
                .Contains("current environment cannot be backtracked");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task LoadSafeUsesGlobalEnvWhenCallerHasNoEnvUpvalue(
            LuaCompatibilityVersion version
        )
        {
            // In Lua 5.2+, if the calling function doesn't reference any globals, it won't have _ENV
            // as an upvalue. In this case, loadsafe should successfully use the script's global environment.
            Script script = CreateScriptWithVersion(version);

            LuaValue result = script.DoString(
                @"
                local ls = loadsafe
                -- This function only uses the local 'ls', so it has no _ENV upvalue in Lua 5.2+.
                -- loadsafe should fall back to using the script's global environment.
                local fn = ls('return 42')
                return fn()
                "
            );

            await Assert.That(result.Number).IsEqualTo(42d);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task LoadFileHonorsExplicitEnvironmentParameter(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            RecordingScriptLoader loader = new() { ModuleBody = "return value" };
            script.Options.ScriptLoader = loader;
            script.Globals["value"] = LuaValue.NewString("global");

            LuaValue result = script.DoString(
                @"
                local env = { value = 'from-env' }
                local fn = loadfile('module.lua', 't', env)
                return fn()
                "
            );

            await Assert.That(result.String).IsEqualTo("from-env");
            await Assert.That(loader.LoadCount).IsEqualTo(1);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task LoadFileReturnsTupleWithSyntaxErrorMessage(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new SyntaxErrorScriptLoader();

            LuaValue loadFileResult = script.DoString("return loadfile('broken.lua')");

            await Assert.That(loadFileResult.Type).IsEqualTo(DataType.Tuple);
            await Assert.That(loadFileResult.Tuple[0].IsNil).IsTrue();
            await Assert
                .That(loadFileResult.Tuple[1].String)
                .Contains("unexpected symbol near '('");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task LoadFileUsesRawMessageWhenScriptLoaderThrowsSyntaxErrorWithoutDecoration(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new ThrowingSyntaxErrorScriptLoader();

            LuaValue result = script.DoString("return loadfile('anything.lua')");

            await Assert.That(result.Type).IsEqualTo(DataType.Tuple);
            await Assert.That(result.Tuple[0].IsNil).IsTrue();
            await Assert.That(result.Tuple[1].String).IsEqualTo("loader failure");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task GetSyntaxErrorMessagePrefersDecoratedTextWhenAvailable(
            LuaCompatibilityVersion version
        )
        {
            SyntaxErrorException exception = new("raw message")
            {
                DecoratedMessage = "decorated message",
            };

            string message = LoadModule.GetSyntaxErrorMessage(exception);

            await Assert.That(message).IsEqualTo("decorated message");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task GetSyntaxErrorMessageFallsBackToRawMessageWhenDecorationMissing(
            LuaCompatibilityVersion version
        )
        {
            SyntaxErrorException exception = new("raw message") { DecoratedMessage = null };

            string message = LoadModule.GetSyntaxErrorMessage(exception);

            await Assert.That(message).IsEqualTo("raw message");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task GetSyntaxErrorMessageReturnsEmptyStringWhenExceptionIsNull(
            LuaCompatibilityVersion version
        )
        {
            await Assert.That(LoadModule.GetSyntaxErrorMessage(null)).IsEqualTo(string.Empty);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task DoFileExecutesLoadedChunk(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            RecordingScriptLoader loader = new() { ModuleBody = "return 777" };
            script.Options.ScriptLoader = loader;

            LuaValue value = script.DoString("return dofile('script.lua')");

            await Assert.That(value.Number).IsEqualTo(777d);
            await Assert.That(loader.LoadCount).IsEqualTo(1);
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task DoFileWrapsSyntaxErrorsWithScriptRuntimeException(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            script.Options.ScriptLoader = new SyntaxErrorScriptLoader();

            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.DoString("dofile('broken.lua')")
            );

            await Assert.That(exception.Message).Contains("unexpected symbol near '('");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task NovaSharpInitCreatesPackageTableWhenMissing(
            LuaCompatibilityVersion version
        )
        {
            Script script = CreateScriptWithVersion(version);
            Table globals = new(script);
            Table ioTable = new(script);

            LoadModule.NovaSharpInit(globals, ioTable);

            LuaValue package = globals.Get("package");
            await Assert.That(package.Type).IsEqualTo(DataType.Table);
            await Assert
                .That(package.Table.Get("config").String)
                .IsEqualTo($"{Path.DirectorySeparatorChar}\n;\n?\n!\n-\n");
        }

        [global::TUnit.Core.Test]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua51)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua52)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua53)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua54)]
        [global::TUnit.Core.Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task NovaSharpInitThrowsWhenPackageIsNotTable(LuaCompatibilityVersion version)
        {
            Script script = CreateScriptWithVersion(version);
            Table globals = new(script);
            globals["package"] = LuaValue.NewNumber(42);

            InternalErrorException exception = Assert.Throws<InternalErrorException>(() =>
                LoadModule.NovaSharpInit(globals, new Table(script))
            );

            await Assert
                .That(exception.Message)
                .Contains("'package' global variable was found and it is not a table");
        }

        private sealed class RecordingScriptLoader : IScriptLoader
        {
            public string ModuleBody { get; set; } =
                "return function(name) return { value = name } end";

            public int LoadCount { get; private set; }

            public int ResolveCount { get; private set; }

            public object LoadFile(string file, Table globalContext)
            {
                LoadCount++;
                return ModuleBody;
            }

            public string ResolveFileName(string filename, Table globalContext)
            {
                return filename;
            }

            public string ResolveModuleName(string modname, Table globalContext)
            {
                ResolveCount++;
                return modname;
            }
        }

        private sealed class NullResolvingScriptLoader : IScriptLoader
        {
            public object LoadFile(string file, Table globalContext)
            {
                throw new InvalidOperationException("LoadFile should not be invoked.");
            }

            public string ResolveFileName(string filename, Table globalContext)
            {
                return null;
            }

            public string ResolveModuleName(string modname, Table globalContext)
            {
                return null;
            }
        }

        private sealed class SyntaxErrorScriptLoader : IScriptLoader
        {
            public object LoadFile(string file, Table globalContext)
            {
                return "function(";
            }

            public string ResolveFileName(string filename, Table globalContext)
            {
                return filename;
            }

            public string ResolveModuleName(string modname, Table globalContext)
            {
                return modname;
            }
        }

        private sealed class ThrowingSyntaxErrorScriptLoader : IScriptLoader
        {
            public object LoadFile(string file, Table globalContext)
            {
                throw new SyntaxErrorException("loader failure");
            }

            public string ResolveFileName(string filename, Table globalContext)
            {
                return filename;
            }

            public string ResolveModuleName(string modname, Table globalContext)
            {
                return modname;
            }
        }

        /// <summary>
        /// A script loader that extends ScriptLoaderBase to test path listing in error messages.
        /// All files are reported as non-existent to trigger the "module not found" error.
        /// </summary>
        private sealed class PathListingScriptLoader : ScriptLoaderBase
        {
            public PathListingScriptLoader()
            {
                ModulePaths = new[]
                {
                    "./?.lua",
                    "/usr/share/lua/?.lua",
                    "/usr/local/lib/lua/?.lua",
                };
            }

            public override object LoadFile(string file, Table globalContext)
            {
                throw new InvalidOperationException(
                    "LoadFile should not be invoked for non-existent modules."
                );
            }

            public override bool ScriptFileExists(string name)
            {
                // All files are reported as non-existent to trigger the error
                return false;
            }
        }

        private static string CapturePreloadRequireError(Script script, string statements)
        {
            LuaValue function = script.LoadFunction("function() " + statements + " end");
            ScriptRuntimeException exception = Assert.Throws<ScriptRuntimeException>(() =>
                script.Call(function)
            );
            return exception.Message;
        }

        private static Script CreateScriptWithVersion(LuaCompatibilityVersion version)
        {
            ScriptOptions options = new ScriptOptions(Script.DefaultOptions)
            {
                CompatibilityVersion = version,
            };
            Script script = new(CoreModulePresets.Complete, options);
            script.Options.DebugPrint = _ => { };
            return script;
        }
    }
}
