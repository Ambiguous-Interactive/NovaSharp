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
        /// Reads <paramref name="key"/> from <paramref name="target"/> using the table library's
        /// indexing-chain limit, following <c>__index</c> hooks as the VM does.
        /// </summary>
        internal static LuaValue Get(
            ScriptExecutionContext executionContext,
            Processor processor,
            LuaValue target,
            LuaValue key
        )
        {
            return Access(
                executionContext,
                processor,
                target,
                key,
                null,
                MaxHookHops,
                allowValueAtHookLimit: true
            );
        }

        /// <summary>
        /// Reads <paramref name="key"/> using the reference VM hook limit for <c>require</c>.
        /// Lua 5.1/5.2 stop before the terminal table; 5.3+ inspect its raw slot.
        /// </summary>
        internal static LuaValue GetStrict(
            ScriptExecutionContext executionContext,
            Processor processor,
            LuaValue target,
            LuaValue key
        )
        {
            return Access(
                executionContext,
                processor,
                target,
                key,
                null,
                GetStrictHookLimit(executionContext),
                AllowsValueAtStrictHookLimit(executionContext)
            );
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
            Access(
                executionContext,
                processor,
                target,
                key,
                value,
                MaxHookHops,
                allowValueAtHookLimit: true
            );
        }

        /// <summary>
        /// Writes <paramref name="value"/> using the reference VM hook limit for <c>require</c>.
        /// </summary>
        internal static void SetStrict(
            ScriptExecutionContext executionContext,
            Processor processor,
            LuaValue target,
            LuaValue key,
            LuaValue value
        )
        {
            Access(
                executionContext,
                processor,
                target,
                key,
                value,
                GetStrictHookLimit(executionContext),
                AllowsValueAtStrictHookLimit(executionContext)
            );
        }

        private static int GetStrictHookLimit(ScriptExecutionContext executionContext)
        {
            return
                LuaVersionDefaults.Resolve(executionContext.Script.CompatibilityVersion)
                <= LuaCompatibilityVersion.Lua52
                ? Lua51MaxHookHops
                : MaxHookHops;
        }

        private static bool AllowsValueAtStrictHookLimit(ScriptExecutionContext executionContext)
        {
            return LuaVersionDefaults.Resolve(executionContext.Script.CompatibilityVersion)
                >= LuaCompatibilityVersion.Lua53;
        }

        private static LuaValue Access(
            ScriptExecutionContext executionContext,
            Processor processor,
            LuaValue target,
            LuaValue key,
            LuaValue? assignedValue,
            int maxHookHops,
            bool allowValueAtHookLimit
        )
        {
            bool isWrite = assignedValue.HasValue;
            string eventName = isWrite ? Metamethods.NewIndex : Metamethods.Index;
            bool chargeInstruction = processor.HasActiveSandboxInstructionBudget;

            for (int followed = 0; ; followed++)
            {
                if (chargeInstruction)
                {
                    processor.ChargeSandboxInstruction();
                }

                Table table = target.Type == DataType.Table ? target.Table : null;
                LuaValue stored = table?.GetValue(key) ?? LuaValue.Nil;
                if (followed == maxHookHops && (!allowValueAtHookLimit || stored.IsNil))
                {
                    // Lua 5.1/5.2 report the VM-level loop message from luaV_get/settable;
                    // Lua 5.3+ name the metamethod that exhausted the 2000-hop limit.
                    if (!allowValueAtHookLimit)
                    {
                        throw isWrite
                            ? ScriptRuntimeException.LoopInNewIndex()
                            : ScriptRuntimeException.LoopInIndex();
                    }

                    throw new ScriptRuntimeException(
                        "'{0}' chain too long; possible loop",
                        eventName
                    );
                }

                bool missingUserDataField = false;
                if (target.Type == DataType.UserData)
                {
                    UserData userData = target.UserData;
                    if (isWrite)
                    {
                        executionContext.ReleaseDeferredValueStackSlots();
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

                    missingUserDataField = true;
                }

                LuaValue hook = stored.IsNil
                    ? executionContext.GetMetatable(target)?.Get(eventName) ?? LuaValue.Nil
                    : LuaValue.Nil;
                if (hook.IsNil)
                {
                    if (missingUserDataField)
                    {
                        throw ScriptRuntimeException.UserDataMissingField(
                            target.UserData.Descriptor.Name,
                            key.String
                        );
                    }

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
                            assignedValue.GetValueOrDefault()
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
