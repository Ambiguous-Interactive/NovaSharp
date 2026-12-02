namespace WallstopStudios.NovaSharp.Interpreter.CoreLib
{
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataStructs;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Errors;
    using WallstopStudios.NovaSharp.Interpreter.Execution;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;
    using WallstopStudios.NovaSharp.Interpreter.Interop;

    /// <summary>
    /// Applies Lua table indexing rules, including metatable chains, for library code that must
    /// observe the same reads and writes as the VM.
    /// </summary>
    internal static class TableIndexAccess
    {
        private const int Lua51MaxHookHops = 100;
        private const int MaxHookHops = 2000;

        /// <summary>
        /// Reads <paramref name="key"/> from <paramref name="target"/>, following
        /// <c>__index</c> hooks exactly as the VM does.
        /// </summary>
        internal static LuaValue Get(
            ScriptExecutionContext executionContext,
            Processor processor,
            LuaValue target,
            LuaValue key
        )
        {
            return Access(executionContext, processor, target, key, null);
        }

        /// <summary>
        /// Writes <paramref name="value"/> to <paramref name="key"/> on
        /// <paramref name="target"/>, following <c>__newindex</c> hooks exactly as the VM does.
        /// </summary>
        internal static void Set(
            ScriptExecutionContext executionContext,
            Processor processor,
            LuaValue target,
            LuaValue key,
            LuaValue value
        )
        {
            Access(executionContext, processor, target, key, value);
        }

        private static LuaValue Access(
            ScriptExecutionContext executionContext,
            Processor processor,
            LuaValue target,
            LuaValue key,
            LuaValue? assignedValue
        )
        {
            bool isWrite = assignedValue.HasValue;
            string eventName = isWrite ? Metamethods.NewIndex : Metamethods.Index;
            bool chargeInstruction = processor.HasActiveSandboxInstructionBudget;
            int maxHookHops =
                LuaVersionDefaults.Resolve(executionContext.Script.CompatibilityVersion)
                == LuaCompatibilityVersion.Lua51
                    ? Lua51MaxHookHops
                    : MaxHookHops;

            for (int followed = 0; ; followed++)
            {
                if (chargeInstruction)
                {
                    processor.ChargeSandboxInstruction();
                }

                Table table = target.Type == DataType.Table ? target.Table : null;
                LuaValue stored = table?.GetValue(key) ?? LuaValue.Nil;
                // Lua checks the raw slot after following the last permitted hook.
                if (followed == maxHookHops && stored.IsNil)
                {
                    throw new ScriptRuntimeException(
                        "'{0}' chain too long; possible loop",
                        eventName
                    );
                }

                if (target.Type == DataType.UserData)
                {
                    UserData userData = target.UserData;
                    if (isWrite)
                    {
                        if (
                            userData.Descriptor.SetIndex(
                                executionContext.Script,
                                userData.Object,
                                key,
                                assignedValue.GetValueOrDefault(),
                                isDirectIndexing: false
                            )
                        )
                        {
                            return LuaValue.Void;
                        }
                    }
                    else if (
                        UserDataAccess.TryIndex(
                            userData.Descriptor,
                            executionContext.Script,
                            userData.Object,
                            key,
                            isDirectIndexing: false,
                            out LuaValue value
                        )
                    )
                    {
                        return value.IsNil ? LuaValue.Nil : value;
                    }

                    throw ScriptRuntimeException.UserDataMissingField(
                        userData.Descriptor.Name,
                        key.String
                    );
                }

                LuaValue hook = stored.IsNil
                    ? executionContext.GetMetatable(target)?.Get(eventName) ?? LuaValue.Nil
                    : LuaValue.Nil;
                if (hook.IsNil)
                {
                    if (table == null)
                    {
                        throw ScriptRuntimeException.IndexType(target);
                    }

                    if (isWrite)
                    {
                        table.SetValue(key, assignedValue.GetValueOrDefault());
                    }

                    return stored;
                }

                if (hook.Type == DataType.Function || hook.Type == DataType.ClrFunction)
                {
                    if (isWrite)
                    {
                        executionContext.Script.CallLibraryCallback(
                            hook,
                            target,
                            key,
                            assignedValue
                        );
                        return LuaValue.Void;
                    }

                    LuaValue result = executionContext
                        .Script.CallLibraryCallback(hook, target, key)
                        .ToScalar();
                    return result.IsNil ? LuaValue.Nil : result;
                }

                target = hook;
            }
        }
    }
}
