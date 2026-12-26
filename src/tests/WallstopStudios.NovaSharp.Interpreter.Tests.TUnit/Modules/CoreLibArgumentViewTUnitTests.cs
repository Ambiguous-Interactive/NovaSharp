namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Modules
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Reflection;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using global::TUnit.Core;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib.StringLib;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Debugging;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Interop.Attributes;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Interpreter.Sandboxing;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.LuaFixtures;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    internal sealed class CoreLibArgumentViewTUnitTests
    {
        private static readonly string[] JsonCallbackNames =
        {
            "parse",
            "serialize",
            "isnull",
            "null",
        };
        private static readonly string[] DynamicCallbackNames = { "eval", "prepare" };
        private static readonly string[] OsCallbackNames =
        {
            "clock",
            "difftime",
            "time",
            "date",
            "execute",
            "exit",
            "getenv",
            "remove",
            "rename",
            "setlocale",
            "tmpname",
        };
        private static readonly string[] StringPackCallbackNames = { "pack", "unpack", "packsize" };
        private static readonly string[] Utf8CallbackNames =
        {
            "len",
            "codepoint",
            "char",
            "codes",
            "offset",
        };

        [Test]
        [AllLuaVersions]
        public async Task MigratedCoreLibCallbacksUseArgumentViews(LuaCompatibilityVersion version)
        {
            Script script = new(version, CoreModulePresets.Complete);
            Table globals = script.Globals;
            int checkedCallbacks = 0;
            string[] globalNames =
            {
                "rawget",
                "rawset",
                "rawequal",
                "setmetatable",
                "getmetatable",
                "pcall",
                "xpcall",
                "load",
                "loadfile",
                "dofile",
                "loadsafe",
                "loadfilesafe",
            };

            for (int i = 0; i < globalNames.Length; i++)
            {
                checkedCallbacks += await AssertArgumentView(
                        globals.Get(globalNames[i]),
                        globalNames[i]
                    )
                    .ConfigureAwait(false);
            }

            if (version >= LuaCompatibilityVersion.Lua52)
            {
                checkedCallbacks += await AssertArgumentView(globals.Get("rawlen"), "rawlen")
                    .ConfigureAwait(false);
            }

            if (version <= LuaCompatibilityVersion.Lua52)
            {
                checkedCallbacks += await AssertArgumentView(
                        globals.Get("loadstring"),
                        "loadstring"
                    )
                    .ConfigureAwait(false);
            }

            checkedCallbacks += await AssertNamespaceArgumentViews(
                    script,
                    "json",
                    JsonCallbackNames
                )
                .ConfigureAwait(false);
            checkedCallbacks += await AssertNamespaceArgumentViews(
                    script,
                    "dynamic",
                    DynamicCallbackNames
                )
                .ConfigureAwait(false);
            checkedCallbacks += await AssertNamespaceArgumentViews(script, "os", OsCallbackNames)
                .ConfigureAwait(false);

            if (version >= LuaCompatibilityVersion.Lua53)
            {
                checkedCallbacks += await AssertNamespaceArgumentViews(
                        script,
                        "string",
                        StringPackCallbackNames
                    )
                    .ConfigureAwait(false);
                checkedCallbacks += await AssertNamespaceArgumentViews(
                        script,
                        "utf8",
                        Utf8CallbackNames
                    )
                    .ConfigureAwait(false);
                LuaValue utf8 = globals.Get("utf8");
                LuaValue iterator = script
                    .Call(utf8.Table.Get("codes"), LuaValue.NewString("A"))
                    .Tuple[0];
                checkedCallbacks += await AssertArgumentView(iterator, "utf8.codes iterator")
                    .ConfigureAwait(false);
            }

            await Assert.That(checkedCallbacks).IsGreaterThan(20).ConfigureAwait(false);
        }

        [Test]
        public async Task CoreLibCallbacksAreRootedForUnityLinker()
        {
            Type[] moduleTypes =
            {
                typeof(TableIteratorsModule),
                typeof(BasicModule),
                typeof(MetaTableModule),
                typeof(StringModule),
                typeof(StringPackModule),
                typeof(Utf8Module),
                typeof(LoadModule),
                typeof(TableModule),
                typeof(TableModule.Globals),
                typeof(ErrorHandlingModule),
                typeof(MathModule),
                typeof(CoroutineModule),
                typeof(Bit32Module),
                typeof(DynamicModule),
                typeof(OsSystemModule),
                typeof(OsTimeModule),
                typeof(IoModule),
                typeof(StdIoModule),
                typeof(DebugModule),
                typeof(JsonModule),
            };
            int rooted = 0;

            for (int typeIndex = 0; typeIndex < moduleTypes.Length; typeIndex++)
            {
                Type moduleType = moduleTypes[typeIndex];
                MethodInfo[] methods = moduleType.GetMethods(
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static
                );
                for (int methodIndex = 0; methodIndex < methods.Length; methodIndex++)
                {
                    MethodInfo method = methods[methodIndex];
                    ParameterInfo[] parameters = method.GetParameters();
                    for (
                        int parameterIndex = 0;
                        parameterIndex < parameters.Length;
                        parameterIndex++
                    )
                    {
                        await Assert
                            .That(parameters[parameterIndex].ParameterType)
                            .IsNotEqualTo(typeof(CallbackArguments))
                            .Because(
                                string.Create(
                                    CultureInfo.InvariantCulture,
                                    $"{moduleType.Name}.{method.Name} must not expose a legacy CallbackArguments callback"
                                )
                            )
                            .ConfigureAwait(false);
                    }

                    if (method.GetCustomAttribute<NovaSharpModuleMethodAttribute>() == null)
                    {
                        continue;
                    }

                    rooted++;
                    await Assert
                        .That(
                            CallbackFunction.CheckArgumentViewCallbackSignature(method, true)
                                || CallbackFunction.CheckArgumentViewNoContextCallbackSignature(
                                    method,
                                    true
                                )
                        )
                        .IsTrue()
                        .Because(
                            string.Create(
                                CultureInfo.InvariantCulture,
                                $"{moduleType.Name}.{method.Name} must register an argument-view callback"
                            )
                        )
                        .ConfigureAwait(false);
                    await Assert
                        .That(method.GetCustomAttribute<PreserveAttribute>())
                        .IsNotNull()
                        .Because(
                            string.Create(
                                CultureInfo.InvariantCulture,
                                $"{moduleType.Name}.{method.Name} is discovered by reflection and must stay rooted under IL2CPP"
                            )
                        )
                        .ConfigureAwait(false);
                }

                for (int methodIndex = 0; methodIndex < methods.Length; methodIndex++)
                {
                    MethodInfo method = methods[methodIndex];
                    if (method.Name != "NovaSharpInit")
                    {
                        continue;
                    }

                    rooted++;
                    await Assert
                        .That(method.GetCustomAttribute<PreserveAttribute>())
                        .IsNotNull()
                        .Because(
                            string.Create(
                                CultureInfo.InvariantCulture,
                                $"{moduleType.Name}.{method.Name} is discovered by reflection and must stay rooted under IL2CPP"
                            )
                        )
                        .ConfigureAwait(false);
                }
            }

            await Assert.That(rooted).IsGreaterThan(100).ConfigureAwait(false);
        }

        [Test]
        [Arguments(LuaCompatibilityVersion.Lua55)]
        public async Task MetaTableCallsUseStackOnlyArgumentsWithoutWrapperAllocations(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            script.Options.DebugPrint = _ => { };
            LuaValue probe = script.DoString(
                @"
                local tableForProbe = {}
                local metatableForProbe = {}
                local function probe(n)
                    local total = 0
                    for i = 1, n do
                        rawset(tableForProbe, 'x', i)
                        total = total + rawget(tableForProbe, 'x')
                        if rawequal(tableForProbe, tableForProbe) then
                            total = total + 1
                        end
                        if rawlen(tableForProbe) >= 0 then
                            total = total + 1
                        end
                        if getmetatable(tableForProbe) == nil then
                            total = total + 1
                        end
                        setmetatable(tableForProbe, metatableForProbe)
                        setmetatable(tableForProbe, nil)
                    end
                    return total
                end
                print(probe(3))
                return probe
                "
            );
            const int iterations = 1000;
            const int callsPerIteration = 7;
            for (int i = 0; i < 20; i++)
            {
                script.Call(probe, LuaValue.FromNumber(iterations));
            }

            long before = GC.GetAllocatedBytesForCurrentThread();
            script.Call(probe, LuaValue.FromNumber(iterations));
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            double bytesPerCall = allocated / (double)(iterations * callsPerIteration);

            await Assert
                .That(bytesPerCall)
                .IsLessThan(8.0)
                .Because(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"metatable callbacks should avoid legacy CallbackArguments wrappers; measured {allocated} B"
                    )
                )
                .ConfigureAwait(false);
        }

        [Test]
        [AllLuaVersions]
        public async Task CoreLibArgumentViewsMatchAcrossDispatchModes(
            LuaCompatibilityVersion version
        )
        {
            LuaFixtureHelper fixtures =
                LuaFixtureHelper.ForCallingTest<CoreLibArgumentViewTUnitTests>();
            Script plain = new(version, CoreModulePresets.Complete);
            Script instrumented = new(version, CoreModulePresets.Complete);
            instrumented.Options.Sandbox = new SandboxOptions { MaxInstructions = 1_000_000 };
            Script debuggerInstrumented = new(version, CoreModulePresets.Complete);
            debuggerInstrumented.AttachDebugger(new SteppingDebugger());
            Script[] scripts = { plain, instrumented, debuggerInstrumented };

            for (int i = 0; i < scripts.Length; i++)
            {
                LuaValue result = fixtures.RunFixture(scripts[i]);
                await Assert
                    .That(result.String)
                    .IsEqualTo("ok")
                    .Because(
                        string.Create(
                            CultureInfo.InvariantCulture,
                            $"dispatch mode {i} returned an unexpected fixture result"
                        )
                    )
                    .ConfigureAwait(false);
            }
        }

        private static async Task<int> AssertNamespaceArgumentViews(
            Script script,
            string namespaceName,
            string[] names
        )
        {
            Table module = script.Globals.Get(namespaceName).Table;
            for (int i = 0; i < names.Length; i++)
            {
                await AssertArgumentView(module.Get(names[i]), namespaceName + "." + names[i])
                    .ConfigureAwait(false);
            }

            return names.Length;
        }

        private static async Task<int> AssertArgumentView(LuaValue value, string name)
        {
            await Assert
                .That(value.Type)
                .IsEqualTo(DataType.ClrFunction)
                .Because(name + " should be registered as a CLR function")
                .ConfigureAwait(false);
            await Assert
                .That(
                    value.Callback.HasArgumentViewCallback
                        || value.Callback.HasArgumentViewNoContextCallback
                )
                .IsTrue()
                .Because(name + " should use stack-only arguments")
                .ConfigureAwait(false);
            return 1;
        }

        private sealed class SteppingDebugger : IDebugger
        {
            public void SetSourceCode(SourceCode sourceCode) { }

            public void SetByteCode(string[] byteCode) { }

            public DebuggerCaps GetDebuggerCaps() => DebuggerCaps.CanDebugByteCode;

            public void SetDebugService(DebugService debugService) { }

            public bool IsPauseRequested() => true;

            public DebuggerAction GetAction(int instructionPointer, SourceRef sourceRef)
            {
                return new DebuggerAction { Action = DebuggerAction.ActionType.ByteCodeStepIn };
            }

            public void SignalExecutionEnded() { }

            public void Update(WatchType watchType, IEnumerable<WatchItem> watchItems) { }

            public IReadOnlyList<DynamicExpression> GetWatchItems() =>
                Array.Empty<DynamicExpression>();

            public bool SignalRuntimeException(ScriptRuntimeException ex) => false;

            public void RefreshBreakpoints(IEnumerable<SourceRef> refs) { }
        }
    }
}
