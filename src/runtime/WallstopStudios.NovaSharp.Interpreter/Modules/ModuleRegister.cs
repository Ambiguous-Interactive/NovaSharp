namespace WallstopStudios.NovaSharp.Interpreter.Modules
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using global::NovaSharp;
    using Cysharp.Text;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.CoreLib;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Interop;
    using WallstopStudios.NovaSharp.Interpreter.Interop.Attributes;
    using WallstopStudios.NovaSharp.Interpreter.Platforms;

    /// <summary>
    /// Class managing modules (mostly as extension methods)
    /// </summary>
    internal static class ModuleRegister
    {
        private static readonly ConditionalWeakTable<
            Type,
            ModuleRegistrationDescriptor
        > ModuleRegistrationDescriptors = new();

        private enum ModuleRegistrationActionKind
        {
            Callback,
            Init,
        }

        private sealed class ModuleRegistrationDescriptor
        {
            /// <summary>
            /// Creates immutable registration metadata for a module type.
            /// </summary>
            /// <param name="moduleNamespace">The Lua namespace table name, or null for globals.</param>
            /// <param name="methodActions">Ordered method and init actions from the module type.</param>
            /// <param name="scriptFields">Script-backed function fields from the module type.</param>
            /// <param name="constants">Constant fields from the module type.</param>
            public ModuleRegistrationDescriptor(
                string moduleNamespace,
                ModuleMethodRegistration[] methodActions,
                ModuleFieldRegistration[] scriptFields,
                ModuleConstantRegistration[] constants
            )
            {
                ModuleNamespace = moduleNamespace;
                MethodActions = methodActions;
                ScriptFields = scriptFields;
                Constants = constants;
            }

            /// <summary>
            /// Gets the Lua namespace table name, or null for globals.
            /// </summary>
            public string ModuleNamespace { get; }

            /// <summary>
            /// Gets ordered method callback and init actions.
            /// </summary>
            public ModuleMethodRegistration[] MethodActions { get; }

            /// <summary>
            /// Gets script-backed function fields.
            /// </summary>
            public ModuleFieldRegistration[] ScriptFields { get; }

            /// <summary>
            /// Gets constant fields.
            /// </summary>
            public ModuleConstantRegistration[] Constants { get; }
        }

        private sealed class ModuleMethodRegistration
        {
            /// <summary>
            /// Creates immutable metadata for a method callback or init action.
            /// </summary>
            /// <param name="kind">The registration action kind.</param>
            /// <param name="method">The reflected method.</param>
            /// <param name="compatibility">Optional Lua compatibility gate.</param>
            /// <param name="names">Precomputed Lua aliases for callback methods.</param>
            /// <param name="legacyCallback">Cached legacy callback delegate, when applicable.</param>
            /// <param name="argumentViewCallback">Cached argument-view callback delegate, when applicable.</param>
            /// <param name="argumentViewNoContextCallback">Cached contextless argument-view callback delegate, when applicable.</param>
            /// <param name="init">Cached module init delegate, when applicable.</param>
            public ModuleMethodRegistration(
                ModuleRegistrationActionKind kind,
                MethodInfo method,
                LuaCompatibilityAttribute compatibility,
                string[] names,
                Func<ScriptExecutionContext, CallbackArguments, LuaValue> legacyCallback,
                ScriptFunctionCallbackView argumentViewCallback,
                ScriptFunctionCallbackViewNoContext argumentViewNoContextCallback,
                Action<Table, Table> init
            )
            {
                Kind = kind;
                Method = method;
                Compatibility = compatibility;
                Names = names;
                LegacyCallback = legacyCallback;
                ArgumentViewCallback = argumentViewCallback;
                ArgumentViewNoContextCallback = argumentViewNoContextCallback;
                Init = init;
            }

            /// <summary>
            /// Gets the registration action kind.
            /// </summary>
            public ModuleRegistrationActionKind Kind { get; }

            /// <summary>
            /// Gets the reflected method.
            /// </summary>
            public MethodInfo Method { get; }

            /// <summary>
            /// Gets the optional Lua compatibility gate.
            /// </summary>
            public LuaCompatibilityAttribute Compatibility { get; }

            /// <summary>
            /// Gets precomputed Lua aliases for callback methods.
            /// </summary>
            public string[] Names { get; }

            /// <summary>
            /// Gets the cached legacy callback delegate, when applicable.
            /// </summary>
            public Func<ScriptExecutionContext, CallbackArguments, LuaValue> LegacyCallback { get; }

            /// <summary>
            /// Gets the cached argument-view callback delegate, when applicable.
            /// </summary>
            public ScriptFunctionCallbackView ArgumentViewCallback { get; }

            /// <summary>
            /// Gets the cached contextless argument-view callback delegate, when applicable.
            /// </summary>
            public ScriptFunctionCallbackViewNoContext ArgumentViewNoContextCallback { get; }

            /// <summary>
            /// Gets the cached module init delegate, when applicable.
            /// </summary>
            public Action<Table, Table> Init { get; }
        }

        private sealed class ModuleFieldRegistration
        {
            /// <summary>
            /// Creates immutable metadata for a script-backed function field.
            /// </summary>
            /// <param name="field">The reflected field.</param>
            /// <param name="compatibility">Optional Lua compatibility gate.</param>
            /// <param name="memberName">The CLR field name.</param>
            /// <param name="primaryName">The debugger-facing primary Lua name.</param>
            /// <param name="names">Precomputed Lua aliases.</param>
            public ModuleFieldRegistration(
                FieldInfo field,
                LuaCompatibilityAttribute compatibility,
                string memberName,
                string primaryName,
                string[] names
            )
            {
                Field = field;
                Compatibility = compatibility;
                MemberName = memberName;
                PrimaryName = primaryName;
                Names = names;
            }

            /// <summary>
            /// Gets the reflected field.
            /// </summary>
            public FieldInfo Field { get; }

            /// <summary>
            /// Gets the optional Lua compatibility gate.
            /// </summary>
            public LuaCompatibilityAttribute Compatibility { get; }

            /// <summary>
            /// Gets the CLR field name.
            /// </summary>
            public string MemberName { get; }

            /// <summary>
            /// Gets the debugger-facing primary Lua name.
            /// </summary>
            public string PrimaryName { get; }

            /// <summary>
            /// Gets precomputed Lua aliases.
            /// </summary>
            public string[] Names { get; }
        }

        private sealed class ModuleConstantRegistration
        {
            /// <summary>
            /// Creates immutable metadata for a module constant field.
            /// </summary>
            /// <param name="field">The reflected field.</param>
            /// <param name="compatibility">Optional Lua compatibility gate.</param>
            /// <param name="name">The primary Lua constant name.</param>
            /// <param name="names">Precomputed Lua aliases.</param>
            public ModuleConstantRegistration(
                FieldInfo field,
                LuaCompatibilityAttribute compatibility,
                string name,
                string[] names
            )
            {
                Field = field;
                Compatibility = compatibility;
                Name = name;
                Names = names;
            }

            /// <summary>
            /// Gets the reflected field.
            /// </summary>
            public FieldInfo Field { get; }

            /// <summary>
            /// Gets the optional Lua compatibility gate.
            /// </summary>
            public LuaCompatibilityAttribute Compatibility { get; }

            /// <summary>
            /// Gets the primary Lua constant name.
            /// </summary>
            public string Name { get; }

            /// <summary>
            /// Gets precomputed Lua aliases.
            /// </summary>
            public string[] Names { get; }
        }

        /// <summary>
        /// Register the core modules to a table
        /// </summary>
        /// <param name="table">The table.</param>
        /// <param name="modules">The modules.</param>
        /// <returns></returns>
        public static Table RegisterCoreModules(this Table table, CoreModules modules)
        {
            if (table == null)
            {
                throw new ArgumentNullException(nameof(table));
            }

            CoreModules requestedModules = modules;
            IPlatformAccessor platform = Script.GlobalOptions.Platform;
            modules = platform.FilterSupportedCoreModules(modules);
            LuaCompatibilityProfile profile = GetCompatibilityProfile(table.OwnerScript);

            if (modules.Has(CoreModules.GlobalConsts))
            {
                RegisterConstants(table);
            }

            if (modules.Has(CoreModules.TableIterators))
            {
                RegisterModuleType(table, typeof(TableIteratorsModule));
            }

            if (modules.Has(CoreModules.Basic))
            {
                RegisterModuleType(table, typeof(BasicModule));

                if (!profile.SupportsWarnFunction)
                {
                    RemoveGlobalFunction(table, "warn");
                }
            }

            if (modules.Has(CoreModules.Metatables))
            {
                RegisterModuleType(table, typeof(MetaTableModule));
            }

            if (modules.Has(CoreModules.StringLib))
            {
                RegisterModuleType(table, typeof(StringModule));
                RegisterModuleType(table, typeof(CoreLib.StringLib.StringPackModule));

                if (profile.SupportsUtf8Library)
                {
                    RegisterModuleType(table, typeof(Utf8Module));
                }
            }

            if (modules.Has(CoreModules.LoadMethods))
            {
                RegisterModuleType(table, typeof(LoadModule));
            }

            if (modules.Has(CoreModules.Table))
            {
                RegisterModuleType(table, typeof(TableModule));

                if (profile.Version == LuaCompatibilityVersion.Lua51)
                {
                    RegisterModuleType(table, typeof(TableModule.Globals));
                }
                else if (profile.Version == LuaCompatibilityVersion.Lua52)
                {
                    // Stock Lua 5.2 builds with LUA_COMPAT_ALL use the same function in both places.
                    table.Set("unpack", table.Get("table").Table.Get("unpack"));
                }
            }

            if (modules.Has(CoreModules.ErrorHandling))
            {
                RegisterModuleType(table, typeof(ErrorHandlingModule));
            }

            if (modules.Has(CoreModules.Math))
            {
                RegisterModuleType(table, typeof(MathModule));
            }

            if (modules.Has(CoreModules.Coroutine))
            {
                RegisterModuleType(table, typeof(CoroutineModule));
            }

            if (modules.Has(CoreModules.Bit32) && profile.SupportsBit32Library)
            {
                RegisterModuleType(table, typeof(Bit32Module));
            }

            if (modules.Has(CoreModules.Dynamic))
            {
                RegisterModuleType(table, typeof(DynamicModule));
            }

            if (modules.Has(CoreModules.OsSystem))
            {
                RegisterModuleType(table, typeof(OsSystemModule));
            }

            if (modules.Has(CoreModules.OsTime))
            {
                RegisterModuleType(table, typeof(OsTimeModule));
            }

            if (modules.Has(CoreModules.Io))
            {
                RegisterModuleType(table, typeof(IoModule));
            }
            else if (
                requestedModules.Has(CoreModules.Io)
                && platform.SupportsStdIoOnlyModule()
                && HostSuppliesStandardStreams(table.OwnerScript)
            )
            {
                RegisterModuleType(table, typeof(StdIoModule));
            }

            if (modules.Has(CoreModules.Debug))
            {
                RegisterModuleType(table, typeof(DebugModule));
            }

            if (modules.Has(CoreModules.Json))
            {
                RegisterModuleType(table, typeof(JsonModule));
            }

            return table;
        }

        private static bool HostSuppliesStandardStreams(Script script)
        {
            if (script == null)
            {
                return false;
            }

            ScriptOptions options = script.Options;
            return options != null
                && (options.Stdin != null || options.Stdout != null || options.Stderr != null);
        }

        /// <summary>
        /// Registers the standard constants (_G, _VERSION, _NovaSharp) to a table
        /// </summary>
        /// <param name="table">The table.</param>
        /// <returns></returns>
        public static Table RegisterConstants(this Table table)
        {
            if (table == null)
            {
                throw new ArgumentNullException(nameof(table));
            }

            Script ownerScript = table.OwnerScript;
            Table m = new(ownerScript, 0, 10);
            LuaValue novaSharpTable = LuaValue.NewTable(m);
            LuaCompatibilityProfile profile =
                ownerScript != null
                    ? ownerScript.CompatibilityProfile
                    : LuaCompatibilityProfile.ForVersion(Script.GlobalOptions.CompatibilityVersion);

            table.Set("_G", LuaValue.NewTable(table));
            table.Set("_VERSION", LuaValue.NewString(profile.DisplayName));
            table.Set("_NovaSharp", novaSharpTable);

            m.Set("version", LuaValue.NewString(Script.VERSION));
            m.Set("luacompat", LuaValue.NewString(profile.DisplayName));
            m.Set("platform", LuaValue.NewString(Script.GlobalOptions.Platform.GetPlatformName()));
            m.Set("is_aot", LuaValue.NewBoolean(Script.GlobalOptions.Platform.IsRunningOnAOT()));
            m.Set("is_unity", LuaValue.NewBoolean(PlatformAutoDetector.IsRunningOnUnity));
            m.Set("is_mono", LuaValue.NewBoolean(PlatformAutoDetector.IsRunningOnMono));
            m.Set("is_clr4", LuaValue.NewBoolean(PlatformAutoDetector.IsRunningOnClr4));
            m.Set("is_pcl", LuaValue.NewBoolean(PlatformAutoDetector.IsPortableFramework));
            m.Set("banner", LuaValue.NewString(Script.GetBanner()));

            return table;
        }

        /// <summary>
        /// Registers a module type to the specified table
        /// </summary>
        /// <param name="gtable">The table.</param>
        /// <param name="t">The type</param>
        /// <returns></returns>
        /// <exception cref="System.ArgumentException">If the module contains some incompatibility</exception>
        public static Table RegisterModuleType(this Table gtable, Type t)
        {
            if (gtable == null)
            {
                throw new ArgumentNullException(nameof(gtable));
            }

            if (t == null)
            {
                throw new ArgumentNullException(nameof(t));
            }

            ModuleRegistrationDescriptor descriptor = ModuleRegistrationDescriptors.GetValue(
                t,
                CreateModuleRegistrationDescriptor
            );
            Script ownerScript = gtable.OwnerScript;
            LuaCompatibilityVersion scriptVersion = ownerScript?.CompatibilityVersion
                ?? Script.GlobalOptions.CompatibilityVersion;
            ModuleMethodRegistration[] methodActions = descriptor.MethodActions;
            ModuleFieldRegistration[] scriptFields = descriptor.ScriptFields;
            ModuleConstantRegistration[] constants = descriptor.Constants;
            int recordHint = EstimateRegisteredEntryCount(
                methodActions,
                scriptFields,
                constants,
                scriptVersion
            );
            Table table = CreateModuleNamespace(gtable, descriptor.ModuleNamespace, recordHint);
            for (int i = 0; i < methodActions.Length; i++)
            {
                ModuleMethodRegistration action = methodActions[i];

                if (action.Kind == ModuleRegistrationActionKind.Init)
                {
                    action.Init(gtable, table);
                    continue;
                }

                if (!IsMemberCompatible(action.Compatibility, scriptVersion))
                {
                    continue;
                }

                if (
                    action.ArgumentViewCallback == null
                    && action.ArgumentViewNoContextCallback == null
                    && action.LegacyCallback == null
                )
                {
                    throw new ArgumentException(
                        ZString.Concat(
                            "Method ",
                            action.Method.Name,
                            " does not have the right signature."
                        )
                    );
                }

                string[] names = action.Names;
                if (action.ArgumentViewNoContextCallback != null)
                {
                    for (int nameIndex = 0; nameIndex < names.Length; nameIndex++)
                    {
                        string name = names[nameIndex];
                        table.Set(
                            name,
                            LuaValue.NewCallbackView(
                                ownerScript,
                                action.ArgumentViewNoContextCallback,
                                name
                            )
                        );
                    }
                    continue;
                }

                if (action.ArgumentViewCallback != null)
                {
                    for (int nameIndex = 0; nameIndex < names.Length; nameIndex++)
                    {
                        string name = names[nameIndex];
                        table.Set(
                            name,
                            LuaValue.NewCallbackView(ownerScript, action.ArgumentViewCallback, name)
                        );
                    }
                    continue;
                }

                for (int nameIndex = 0; nameIndex < names.Length; nameIndex++)
                {
                    string name = names[nameIndex];
                    table.Set(name, LuaValue.NewCallback(ownerScript, action.LegacyCallback, name));
                }
            }

            for (int i = 0; i < scriptFields.Length; i++)
            {
                ModuleFieldRegistration scriptField = scriptFields[i];
                if (!IsMemberCompatible(scriptField.Compatibility, scriptVersion))
                {
                    continue;
                }

                RegisterScriptField(scriptField, null, table);
            }

            for (int i = 0; i < constants.Length; i++)
            {
                ModuleConstantRegistration constant = constants[i];
                if (!IsMemberCompatible(constant.Compatibility, scriptVersion))
                {
                    continue;
                }

                RegisterScriptFieldAsConst(constant, null, table);
            }

            if (t == typeof(LoadModule))
            {
                LoadModule.BindRequire(gtable);
            }

            return gtable;
        }

        private static ModuleRegistrationDescriptor CreateModuleRegistrationDescriptor(Type t)
        {
            Attribute[] moduleAttributes = Framework.Do.GetCustomAttributes(
                t,
                typeof(NovaSharpModuleAttribute),
                inherit: false
            );
            NovaSharpModuleAttribute moduleAttribute = (NovaSharpModuleAttribute)
                moduleAttributes[0];

            List<ModuleMethodRegistration> methodActions = new();
            MethodInfo[] methods = Framework.Do.GetMethods(t);
            string[][] selectedNames = null;
            CallbackFunction.CallbackSignatureKind[] selectedKinds = null;
            if (Framework.Do.GetAssembly(t) == Framework.Do.GetAssembly(typeof(ModuleRegister)))
            {
                methods = SelectPreferredBuiltInModuleMethods(
                    methods,
                    out selectedNames,
                    out selectedKinds
                );
            }

            for (int i = 0; i < methods.Length; i++)
            {
                MethodInfo mi = methods[i];
                if (!mi.IsStatic)
                {
                    continue;
                }

                object[] methodAttributes = mi.GetCustomAttributes(
                    typeof(NovaSharpModuleMethodAttribute),
                    inherit: false
                );

                if (methodAttributes.Length > 0)
                {
                    NovaSharpModuleMethodAttribute attr = (NovaSharpModuleMethodAttribute)
                        methodAttributes[0];
                    LuaCompatibilityAttribute compatibility =
                        mi.GetCustomAttribute<LuaCompatibilityAttribute>();
                    CallbackFunction.CallbackSignatureKind signatureKind =
                        selectedKinds != null
                            ? selectedKinds[i]
                            : CallbackFunction.GetCallbackSignature(mi, true);
                    ScriptFunctionCallbackView viewFunc = null;
                    ScriptFunctionCallbackViewNoContext viewNoContextFunc = null;
                    Func<ScriptExecutionContext, CallbackArguments, LuaValue> func = null;

                    if (
                        signatureKind
                        == CallbackFunction.CallbackSignatureKind.ArgumentViewNoContext
                    )
                    {
                        viewNoContextFunc = CreateArgumentViewNoContextCallback(mi);
                    }
                    else if (signatureKind == CallbackFunction.CallbackSignatureKind.ArgumentView)
                    {
                        viewFunc = CreateArgumentViewCallback(mi);
                    }
                    else if (signatureKind == CallbackFunction.CallbackSignatureKind.Legacy)
                    {
                        func = CreateLegacyCallback(mi);
                    }

                    string[] names = selectedNames != null ? selectedNames[i] : null;
                    if (names == null)
                    {
                        names = GetModuleNames(attr, mi.Name);
                    }

                    methodActions.Add(
                        new ModuleMethodRegistration(
                            ModuleRegistrationActionKind.Callback,
                            mi,
                            compatibility,
                            names,
                            func,
                            viewFunc,
                            viewNoContextFunc,
                            null
                        )
                    );
                    continue;
                }

                if (mi.Name == "NovaSharpInit")
                {
                    methodActions.Add(
                        new ModuleMethodRegistration(
                            ModuleRegistrationActionKind.Init,
                            mi,
                            null,
                            Array.Empty<string>(),
                            null,
                            null,
                            null,
                            CreateModuleInit(mi)
                        )
                    );
                }
            }

            List<ModuleFieldRegistration> scriptFields = new();
            List<ModuleConstantRegistration> constants = new();
            FieldInfo[] fields = Framework.Do.GetFields(t);

            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo fi = fields[i];
                if (!fi.IsStatic)
                {
                    continue;
                }

                object[] methodAttributes = fi.GetCustomAttributes(
                    typeof(NovaSharpModuleMethodAttribute),
                    inherit: false
                );

                if (methodAttributes.Length == 0)
                {
                    continue;
                }

                NovaSharpModuleMethodAttribute attr = (NovaSharpModuleMethodAttribute)
                    methodAttributes[0];
                string primaryName = !string.IsNullOrEmpty(attr.Name) ? attr.Name : fi.Name;
                scriptFields.Add(
                    new ModuleFieldRegistration(
                        fi,
                        fi.GetCustomAttribute<LuaCompatibilityAttribute>(),
                        fi.Name,
                        primaryName,
                        GetModuleNames(attr, fi.Name)
                    )
                );
            }

            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo fi = fields[i];
                if (!fi.IsStatic)
                {
                    continue;
                }

                object[] constantAttributes = fi.GetCustomAttributes(
                    typeof(NovaSharpModuleConstantAttribute),
                    inherit: false
                );

                if (constantAttributes.Length == 0)
                {
                    continue;
                }

                NovaSharpModuleConstantAttribute attr = (NovaSharpModuleConstantAttribute)
                    constantAttributes[0];
                string name = string.IsNullOrEmpty(attr.Name) ? fi.Name : attr.Name;

                constants.Add(
                    new ModuleConstantRegistration(
                        fi,
                        fi.GetCustomAttribute<LuaCompatibilityAttribute>(),
                        name,
                        GetModuleNameVariants(name, fi.Name)
                    )
                );
            }

            return new ModuleRegistrationDescriptor(
                moduleAttribute.Namespace,
                methodActions.ToArray(),
                scriptFields.ToArray(),
                constants.ToArray()
            );
        }

        /// <summary>
        /// Selects one argument-view callback for each paired built-in module method group while
        /// retaining unpaired callbacks in their original reflection order.
        /// </summary>
        /// <param name="methods">The reflected built-in module methods to filter.</param>
        /// <returns>The methods that should be registered for the built-in module.</returns>
        internal static MethodInfo[] SelectPreferredBuiltInModuleMethods(MethodInfo[] methods)
        {
            return SelectPreferredBuiltInModuleMethods(methods, out _, out _);
        }

        private static MethodInfo[] SelectPreferredBuiltInModuleMethods(
            MethodInfo[] methods,
            out string[][] selectedNames,
            out CallbackFunction.CallbackSignatureKind[] selectedKinds
        )
        {
            int count = methods.Length;
            bool[] processed = new bool[count];
            bool[] excluded = new bool[count];
            CallbackFunction.CallbackSignatureKind[] signatureByMethod =
                new CallbackFunction.CallbackSignatureKind[count];
            string[][] namesByMethod = new string[count][];
            NovaSharpModuleMethodAttribute[] attributesByMethod =
                new NovaSharpModuleMethodAttribute[count];
            LuaCompatibilityAttribute[] compatibilityByMethod = new LuaCompatibilityAttribute[
                count
            ];
            int[] previousWithSameName = new int[count];
            Dictionary<string, int> latestByName = new Dictionary<string, int>(
                count,
                StringComparer.Ordinal
            );

            for (int i = 0; i < count; i++)
            {
                MethodInfo method = methods[i];
                previousWithSameName[i] = -1;
                NovaSharpModuleMethodAttribute attribute = method.IsStatic
                    ? method.GetCustomAttribute<NovaSharpModuleMethodAttribute>()
                    : null;
                if (attribute == null)
                {
                    continue;
                }

                attributesByMethod[i] = attribute;
                if (latestByName.TryGetValue(method.Name, out int previous))
                {
                    previousWithSameName[i] = previous;
                    if (
                        attributesByMethod[previous] != null
                        && attributesByMethod[previous].UsesExactName == attribute.UsesExactName
                        && string.Equals(
                            attributesByMethod[previous].Name,
                            attribute.Name,
                            StringComparison.Ordinal
                        )
                    )
                    {
                        namesByMethod[i] = namesByMethod[previous];
                    }
                    else
                    {
                        namesByMethod[i] = GetModuleNames(attribute, method.Name);
                    }
                }
                else
                {
                    namesByMethod[i] = GetModuleNames(attribute, method.Name);
                }

                compatibilityByMethod[i] = method.GetCustomAttribute<LuaCompatibilityAttribute>();
                latestByName[method.Name] = i;
                signatureByMethod[i] = CallbackFunction.GetCallbackSignature(method, true);
            }

            for (int i = 0; i < count; i++)
            {
                if (processed[i] || attributesByMethod[i] == null)
                {
                    continue;
                }

                MethodInfo method = methods[i];
                string[] names = namesByMethod[i];
                LuaCompatibilityAttribute compatibility = compatibilityByMethod[i];
                int argumentViewCount = 0;
                int bucketHead = latestByName[method.Name];

                for (int j = bucketHead; j >= 0; j = previousWithSameName[j])
                {
                    if (
                        processed[j]
                        || !HaveSameNames(names, namesByMethod[j])
                        || !HaveSameCompatibility(compatibility, compatibilityByMethod[j])
                    )
                    {
                        continue;
                    }

                    processed[j] = true;
                    CallbackFunction.CallbackSignatureKind kind = signatureByMethod[j];
                    if (
                        kind == CallbackFunction.CallbackSignatureKind.ArgumentView
                        || kind == CallbackFunction.CallbackSignatureKind.ArgumentViewNoContext
                    )
                    {
                        argumentViewCount++;
                    }
                    else if (kind == CallbackFunction.CallbackSignatureKind.Legacy)
                    {
                        excluded[j] = true;
                    }
                }

                if (argumentViewCount > 1)
                {
                    throw new InvalidOperationException(
                        ZString.Concat(
                            "Built-in module method group '",
                            method.DeclaringType.FullName,
                            ".",
                            method.Name,
                            "' has multiple argument-view callbacks."
                        )
                    );
                }

                if (argumentViewCount == 0)
                {
                    for (int j = bucketHead; j >= 0; j = previousWithSameName[j])
                    {
                        if (
                            !HaveSameNames(names, namesByMethod[j])
                            || !HaveSameCompatibility(compatibility, compatibilityByMethod[j])
                        )
                        {
                            continue;
                        }

                        excluded[j] = false;
                    }
                }
            }

            int selectedCount = 0;
            for (int i = 0; i < count; i++)
            {
                if (!excluded[i])
                {
                    selectedCount++;
                }
            }

            MethodInfo[] selected = new MethodInfo[selectedCount];
            string[][] selectedNameTable = new string[selectedCount][];
            CallbackFunction.CallbackSignatureKind[] selectedKindTable =
                new CallbackFunction.CallbackSignatureKind[selectedCount];
            int selectedIndex = 0;
            for (int i = 0; i < count; i++)
            {
                if (!excluded[i])
                {
                    selected[selectedIndex] = methods[i];
                    selectedNameTable[selectedIndex] = namesByMethod[i];
                    selectedKindTable[selectedIndex] = signatureByMethod[i];
                    selectedIndex++;
                }
            }

            selectedNames = selectedNameTable;
            selectedKinds = selectedKindTable;
            return selected;
        }

        private static bool HaveSameNames(string[] left, string[] right)
        {
            if (ReferenceEquals(left, right))
            {
                return true;
            }

            if (left.Length != right.Length)
            {
                return false;
            }

            for (int i = 0; i < left.Length; i++)
            {
                if (!string.Equals(left[i], right[i], StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool HaveSameCompatibility(
            LuaCompatibilityAttribute left,
            LuaCompatibilityAttribute right
        )
        {
            if (left == null || right == null)
            {
                return left == null && right == null;
            }

            return left.MinVersion == right.MinVersion && left.MaxVersion == right.MaxVersion;
        }

        private static ScriptFunctionCallbackView CreateArgumentViewCallback(MethodInfo mi)
        {
#if NETFX_CORE
            Delegate viewDeleg = mi.CreateDelegate(typeof(ScriptFunctionCallbackView));
#else
            Delegate viewDeleg = Delegate.CreateDelegate(typeof(ScriptFunctionCallbackView), mi);
#endif

            return (ScriptFunctionCallbackView)viewDeleg;
        }

        private static ScriptFunctionCallbackViewNoContext CreateArgumentViewNoContextCallback(
            MethodInfo mi
        )
        {
#if NETFX_CORE
            Delegate viewDeleg = mi.CreateDelegate(typeof(ScriptFunctionCallbackViewNoContext));
#else
            Delegate viewDeleg = Delegate.CreateDelegate(
                typeof(ScriptFunctionCallbackViewNoContext),
                mi
            );
#endif

            return (ScriptFunctionCallbackViewNoContext)viewDeleg;
        }

        private static Func<
            ScriptExecutionContext,
            CallbackArguments,
            LuaValue
        > CreateLegacyCallback(MethodInfo mi)
        {
#if NETFX_CORE
            Delegate deleg = mi.CreateDelegate(
                typeof(Func<ScriptExecutionContext, CallbackArguments, LuaValue>)
            );
#else
            Delegate deleg = Delegate.CreateDelegate(
                typeof(Func<ScriptExecutionContext, CallbackArguments, LuaValue>),
                mi
            );
#endif

            return (Func<ScriptExecutionContext, CallbackArguments, LuaValue>)deleg;
        }

        private static Action<Table, Table> CreateModuleInit(MethodInfo mi)
        {
#if NETFX_CORE
            Delegate init = mi.CreateDelegate(typeof(Action<Table, Table>));
#else
            Delegate init = Delegate.CreateDelegate(typeof(Action<Table, Table>), mi);
#endif

            return (Action<Table, Table>)init;
        }

        private static void RegisterScriptFieldAsConst(
            ModuleConstantRegistration constant,
            object o,
            Table table
        )
        {
            FieldInfo fi = constant.Field;
            LuaValue constantValue;

            if (fi.FieldType == typeof(string))
            {
                constantValue = LuaValue.NewString(fi.GetValue(o) as string);
            }
            else if (fi.FieldType == typeof(double))
            {
                constantValue = LuaValue.NewNumber((double)fi.GetValue(o));
            }
            else if (fi.FieldType == typeof(long))
            {
                // Lua 5.3+ integer constants (math.maxinteger, math.mininteger)
                constantValue = LuaValue.NewInteger((long)fi.GetValue(o));
            }
            else
            {
                throw new ArgumentException(
                    ZString.Concat(
                        "Field ",
                        constant.Name,
                        " does not have the right type - it must be string, double, or long."
                    )
                );
            }

            string[] names = constant.Names;
            for (int i = 0; i < names.Length; i++)
            {
                table.Set(names[i], constantValue);
            }
        }

        private static void RegisterScriptField(
            ModuleFieldRegistration scriptField,
            object o,
            Table table
        )
        {
            FieldInfo fi = scriptField.Field;
            if (fi.FieldType != typeof(string))
            {
                throw new ArgumentException(
                    ZString.Concat(
                        "Field ",
                        scriptField.MemberName,
                        " does not have the right type - it must be string."
                    )
                );
            }

            string val = fi.GetValue(o) as string;

            LuaValue fn = table.OwnerScript.LoadFunctionWithoutCompilationCache(
                val,
                table,
                scriptField.PrimaryName
            );

            string[] names = scriptField.Names;
            for (int i = 0; i < names.Length; i++)
            {
                table.Set(names[i], fn);
            }
        }

        private static int EstimateRegisteredEntryCount(
            ModuleMethodRegistration[] methodActions,
            ModuleFieldRegistration[] scriptFields,
            ModuleConstantRegistration[] constants,
            LuaCompatibilityVersion scriptVersion
        )
        {
            using (HashSetPool<string>.Get(out HashSet<string> names))
            {
                for (int i = 0; i < methodActions.Length; i++)
                {
                    ModuleMethodRegistration action = methodActions[i];
                    if (
                        action.Kind == ModuleRegistrationActionKind.Callback
                        && IsMemberCompatible(action.Compatibility, scriptVersion)
                    )
                    {
                        AddNames(names, action.Names);
                    }
                }

                for (int i = 0; i < scriptFields.Length; i++)
                {
                    ModuleFieldRegistration field = scriptFields[i];
                    if (IsMemberCompatible(field.Compatibility, scriptVersion))
                    {
                        AddNames(names, field.Names);
                    }
                }

                for (int i = 0; i < constants.Length; i++)
                {
                    ModuleConstantRegistration constant = constants[i];
                    if (IsMemberCompatible(constant.Compatibility, scriptVersion))
                    {
                        AddNames(names, constant.Names);
                    }
                }

                return names.Count;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void AddNames(HashSet<string> target, string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                target.Add(names[i]);
            }
        }

        private static Table CreateModuleNamespace(
            Table gtable,
            string moduleNamespace,
            int recordHint
        )
        {
            if (string.IsNullOrEmpty(moduleNamespace))
            {
                return gtable;
            }
            else
            {
                Table table = null;

                LuaValue found = gtable.Get(moduleNamespace);

                if (found.Type == DataType.Table)
                {
                    table = found.Table;
                }
                else
                {
                    table = new Table(gtable.OwnerScript, 0, recordHint);
                    gtable.Set(moduleNamespace, LuaValue.NewTable(table));
                }

                LuaValue package = gtable.RawGet("package");

                if (package.Type != DataType.Table)
                {
                    gtable.Set("package", package = LuaValue.NewTable(gtable.OwnerScript));
                }

                LuaValue loaded = package.Table.RawGet("loaded");

                if (loaded.Type != DataType.Table)
                {
                    package.Table.Set("loaded", loaded = LuaValue.NewTable(gtable.OwnerScript));
                }

                LoadModule.RegisterLoadedModule(
                    gtable,
                    loaded.Table,
                    moduleNamespace,
                    LuaValue.NewTable(table)
                );

                return table;
            }
        }

        /// <summary>
        /// Registers a module type to the specified table
        /// </summary>
        /// <typeparam name="T">The module type</typeparam>
        /// <param name="table">The table.</param>
        /// <returns></returns>
        /// <exception cref="System.ArgumentException">If the module contains some incompatibility</exception>
        public static Table RegisterModuleType<T>(this Table table)
        {
            if (table == null)
            {
                throw new ArgumentNullException(nameof(table));
            }

            return RegisterModuleType(table, typeof(T));
        }

        private static string[] GetModuleNames(
            NovaSharpModuleMethodAttribute attribute,
            string memberName
        )
        {
            return attribute.UsesExactName
                ? new[] { attribute.Name }
                : GetModuleNameVariants(attribute.Name, memberName);
        }

        private static string[] GetModuleNameVariants(string explicitName, string memberName)
        {
            if (IsLowercaseFirstVariantOfMember(explicitName, memberName))
            {
                return new[] { explicitName, memberName };
            }

            string[] buffer = new string[8];
            int count = 0;
            AddNameVariant(buffer, ref count, explicitName);
            AddNameVariant(buffer, ref count, memberName);

            if (!string.IsNullOrEmpty(memberName))
            {
                string normalized = InteropNaming.NormalizeUppercaseRuns(memberName);
                AddNameVariant(buffer, ref count, normalized);

                string lowerFirst = char.IsLower(memberName[0])
                    ? memberName
                    : char.ToLowerInvariant(memberName[0]) + memberName.Substring(1);
                AddNameVariant(buffer, ref count, lowerFirst);

                if (!string.IsNullOrEmpty(normalized))
                {
                    string normalizedLowerFirst = char.IsLower(normalized[0])
                        ? normalized
                        : char.ToLowerInvariant(normalized[0]) + normalized.Substring(1);
                    AddNameVariant(buffer, ref count, normalizedLowerFirst);
                }

                AddNameVariant(
                    buffer,
                    ref count,
                    InvariantString.ToLowerInvariantIfNeeded(memberName)
                );
            }

            if (!string.IsNullOrEmpty(explicitName) && explicitName != memberName)
            {
                string normalizedExplicit = InteropNaming.NormalizeUppercaseRuns(explicitName);
                AddNameVariant(buffer, ref count, normalizedExplicit);

                string lowerFirstExplicit = char.IsLower(explicitName[0])
                    ? explicitName
                    : char.ToLowerInvariant(explicitName[0]) + explicitName.Substring(1);
                AddNameVariant(buffer, ref count, lowerFirstExplicit);
            }

            if (count == buffer.Length)
            {
                return buffer;
            }

            string[] result = new string[count];
            Array.Copy(buffer, result, count);
            return result;
        }

        private static bool IsLowercaseFirstVariantOfMember(string explicitName, string memberName)
        {
            if (
                string.IsNullOrEmpty(explicitName)
                || string.IsNullOrEmpty(memberName)
                || explicitName.Length != memberName.Length
            )
            {
                return false;
            }

            char firstExplicit = explicitName[0];
            if (
                (uint)(firstExplicit - 'a') > ('z' - 'a')
                || memberName[0] != (char)(firstExplicit - 0x20)
            )
            {
                return false;
            }

            bool previousWasDigit = false;
            for (int i = 1; i < explicitName.Length; i++)
            {
                char ch = explicitName[i];
                if (ch != memberName[i] || ((uint)(ch - 'a') > ('z' - 'a') && (uint)(ch - '0') > 9))
                {
                    return false;
                }

                bool isDigit = (uint)(ch - '0') <= 9;
                if (previousWasDigit && !isDigit)
                {
                    // NormalizeUppercaseRuns starts a new word after digits followed by letters.
                    return false;
                }

                previousWasDigit = isDigit;
            }

            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void AddNameVariant(string[] buffer, ref int count, string candidate)
        {
            if (string.IsNullOrEmpty(candidate))
            {
                return;
            }

            for (int i = 0; i < count; i++)
            {
                if (string.Equals(buffer[i], candidate, StringComparison.Ordinal))
                {
                    return;
                }
            }

            buffer[count++] = candidate;
        }

        private static bool IsMemberCompatible(
            LuaCompatibilityAttribute attr,
            LuaCompatibilityVersion scriptVersion
        )
        {
            return attr == null || attr.IsSupported(scriptVersion);
        }

        private static LuaCompatibilityProfile GetCompatibilityProfile(Script script)
        {
            return script != null
                ? script.CompatibilityProfile
                : LuaCompatibilityProfile.ForVersion(Script.GlobalOptions.CompatibilityVersion);
        }

        private static void RemoveGlobalFunction(Table globals, string functionName)
        {
            if (globals == null || string.IsNullOrEmpty(functionName))
            {
                return;
            }

            globals.Set(functionName, LuaValue.Nil);
        }
    }
}
