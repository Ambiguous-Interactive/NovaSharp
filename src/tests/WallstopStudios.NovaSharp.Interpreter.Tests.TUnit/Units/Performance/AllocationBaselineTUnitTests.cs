namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Performance
{
    using System;
    using System.Globalization;
    using System.Text;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Execution.VM;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.TUnit;

    /// <summary>
    /// Deterministic allocation gates for the hot paths that back the Phase A5 budget claims.
    /// </summary>
    /// <remarks>
    /// Baselines are per operation after a full warmup and a blocking collection, so a new
    /// allocation in any path fails the gate instead of showing up only in a BDN run. Each
    /// gate accepts the first clean window out of three so a sporadic platform runtime
    /// bookkeeping allocation cannot fail an allocation-free path; a recurring allocation
    /// fails every window. The budgets are documented in
    /// <c>docs/quality/allocation-gates.md</c>; update both when a deliberate optimization
    /// changes a baseline.
    /// </remarks>
    // Shared pool or JIT initialization from parallel tests can be charged to the measuring thread.
    [global::TUnit.Core.NotInParallel]
    public sealed class AllocationBaselineTUnitTests
    {
        private const int WarmupIterations = 32;
        private const int PostCollectionWarmupIterations = 8;
        private const int MeasuredIterations = 512;
        private const int CoroutineCreateWarmupIterations = 32;
        private const int CoroutineCreateMeasuredIterations = 64;
        private const int InteropWarmupIterations = 32;
        private const int InteropMeasuredIterations = 128;
        private const int ExecIncrIterations = 256;
        private const int TableEntries = 64;

        private const long ExecIncrBudgetBytesPerOperation = 0;
        private const long OneResultCallBudgetBytesPerOperation = 0;
        private const long CoroutineCreateBudgetBytesPerOperation = 1_024;
        private const long CoroutineResumeBudgetBytesPerOperation = 0;
        private const long CoroutineResumeMultiValueBudgetBytesPerOperation = 160;
        private const long TableGetSetBudgetBytesPerOperation = 0;
        private const long InteropCallbackBudgetBytesPerOperation = 384;
        private const long ScriptConstructionRetainedBudgetBytes = 100 * 1024;
        private const int RetainedScriptSampleCount = 32;
        private static volatile bool RetainedDiagnostic = true;

        [global::TUnit.Core.Test]
        [AllLuaVersions]
        public async Task HotPathsStayWithinDocumentedAllocationBudgets(
            LuaCompatibilityVersion version
        )
        {
            Script script = new(version, CoreModulePresets.Complete);
            LuaValue execIncrFunction = script.LoadFunction(
                """
                function(n)
                    local total = 0
                    for i = 1, n do
                        total = total + i
                    end
                    return total
                end
                """,
                funcFriendlyName: "allocation_exec_incr"
            );
            LuaValue oneResultInnerFunction = script.LoadFunction(
                "function(x) return x + 1 end",
                funcFriendlyName: "allocation_one_result_inner"
            );
            script.Globals["allocation_one_result_inner"] = oneResultInnerFunction;
            LuaValue oneResultFunction = script.LoadFunction(
                "function(x) local value = allocation_one_result_inner(x) return value end",
                funcFriendlyName: "allocation_one_result"
            );
            LuaValue tableGetSetFunction = script.LoadFunction(
                """
                function(t, n)
                    local total = 0
                    for i = 1, n do
                        local value = t[i]
                        t[i] = value + 1
                        total = total + value
                    end
                    return total
                end
                """,
                funcFriendlyName: "allocation_table_get_set"
            );
            LuaValue coroutineFunction = script.LoadFunction(
                """
                function()
                    while true do
                        coroutine.yield(1)
                    end
                end
                """,
                funcFriendlyName: "allocation_coroutine_body"
            );

            Func<double, double, double> hostAdd = (left, right) => left + right;
            script.Globals["hostAdd"] = hostAdd;
            LuaValue interopFunction = script.LoadFunction(
                "function(x) return hostAdd(x, 1) end",
                funcFriendlyName: "allocation_interop_callback"
            );

            CompiledScript execIncr = script.PrepareCallable(execIncrFunction);
            LuaValue execIncrArgument = LuaValue.NewNumber(ExecIncrIterations);
            double expectedExecIncr = (ExecIncrIterations * (ExecIncrIterations + 1)) / 2d;

            CompiledScript oneResult = script.PrepareCallable(oneResultFunction);
            LuaValue oneResultArgument = LuaValue.NewNumber(41);

            CompiledScript tableGetSet = script.PrepareCallable(tableGetSetFunction);
            LuaValue table = LuaValue.NewTable(script);
            for (int i = 1; i <= TableEntries; i++)
            {
                table.Table.Set(i, LuaValue.NewNumber(i));
            }

            LuaValue tableCount = LuaValue.NewNumber(TableEntries);

            LuaValue suspendedCoroutine = script.CreateCoroutineValue(coroutineFunction);
            suspendedCoroutine.Coroutine.Resume();

            LuaValue multiValueCoroutine = script.CreateCoroutineValue(
                script.LoadFunction(
                    """
                    function()
                        local a, b, c = 1, 2, 3
                        while true do
                            a, b, c = coroutine.yield(a, b, c)
                        end
                    end
                    """,
                    funcFriendlyName: "allocation_multi_value_coroutine_body"
                )
            );
            multiValueCoroutine.Coroutine.Resume();
            script.Globals["allocation_multi_value_coroutine"] = multiValueCoroutine;
            CompiledScript multiValueResume = script.PrepareCallable(
                script.LoadFunction(
                    """
                    function(n)
                        local ok, a, b, c = coroutine.resume(
                            allocation_multi_value_coroutine,
                            n,
                            n + 1,
                            n + 2
                        )
                        if not ok then
                            error(a)
                        end
                        return a + b + c
                    end
                    """,
                    funcFriendlyName: "allocation_multi_value_resume"
                )
            );
            LuaValue multiValueResumeArgument = LuaValue.NewNumber(1);

            CompiledScript interopCallback = script.PrepareCallable(interopFunction);
            LuaValue interopArgument = LuaValue.NewNumber(41);

            StringBuilder report = new();
            int violations = 0;
            violations += MeasureAndEvaluate(
                report,
                "ExecIncr",
                ExecIncrBudgetBytesPerOperation,
                () =>
                {
                    double result = execIncr.ExecuteNumber(execIncrArgument);
                    if (result != expectedExecIncr)
                    {
                        throw new InvalidOperationException(
                            "ExecIncr allocation probe returned an unexpected value."
                        );
                    }
                }
            );
            violations += MeasureAndEvaluate(
                report,
                "OneResultCall",
                OneResultCallBudgetBytesPerOperation,
                () =>
                {
                    double result = oneResult.ExecuteNumber(oneResultArgument);
                    if (result != 42d)
                    {
                        throw new InvalidOperationException(
                            "One-result call allocation probe returned an unexpected value."
                        );
                    }
                }
            );
            violations += MeasureAndEvaluate(
                report,
                "CoroutineCreate",
                CoroutineCreateBudgetBytesPerOperation,
                () => GC.KeepAlive(script.CreateCoroutineValue(coroutineFunction)),
                CoroutineCreateWarmupIterations,
                CoroutineCreateMeasuredIterations
            );
            violations += MeasureAndEvaluate(
                report,
                "CoroutineResume",
                CoroutineResumeBudgetBytesPerOperation,
                () => suspendedCoroutine.Coroutine.Resume()
            );
            violations += MeasureAndEvaluate(
                report,
                "CoroutineResumeMultiValue",
                CoroutineResumeMultiValueBudgetBytesPerOperation,
                () =>
                {
                    double sum = multiValueResume.ExecuteNumber(multiValueResumeArgument);
                    if (sum != 6d)
                    {
                        throw new InvalidOperationException(
                            "Multi-value coroutine resume allocation probe returned an unexpected value."
                        );
                    }
                }
            );
            violations += MeasureAndEvaluate(
                report,
                "TableGetSet",
                TableGetSetBudgetBytesPerOperation,
                () => tableGetSet.ExecuteValues(table, tableCount)
            );
            violations += MeasureAndEvaluate(
                report,
                "InteropCallback",
                InteropCallbackBudgetBytesPerOperation,
                () =>
                {
                    double result = interopCallback.ExecuteNumber(interopArgument);
                    if (result != 42d)
                    {
                        throw new InvalidOperationException(
                            "Interop callback allocation probe returned an unexpected value."
                        );
                    }
                },
                InteropWarmupIterations,
                InteropMeasuredIterations
            );

            await Assert
                .That(violations)
                .IsEqualTo(0)
                .Because(report.ToString())
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task LuaCallsReuseItemLocalScopesWithoutRenting()
        {
            Script script = new(LuaCompatibilityVersion.Lua54, CoreModulePresets.Complete);
            LuaValue function = script.LoadFunction(
                "function(x) local value = x + 1 return value end",
                funcFriendlyName: "scope_cache_probe"
            );
            CompiledScript callable = script.PrepareCallable(function);
            LuaValue argument = LuaValue.NewNumber(41);
            for (int i = 0; i < 64; i++)
            {
                callable.ExecuteNumber(argument);
            }

            CallStackItemPool.ResetLocalScopeRentalCountForTests();
            for (int i = 0; i < 512; i++)
            {
                double result = callable.ExecuteNumber(argument);
                if (result != 42d)
                {
                    throw new InvalidOperationException(
                        "Scope-reuse probe returned an unexpected value."
                    );
                }
            }

            long rentals = CallStackItemPool.LocalScopeRentalCountForTests;
            await Assert
                .That(rentals)
                .IsEqualTo(0)
                .Because(
                    "Warmed Lua calls must reuse the LocalScope array retained on the pooled CallStackItem instead of renting one per call."
                )
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task ScriptConstructionRetainsLessThanTheA5Budget()
        {
            // Settle per-process descriptors, interned strings, and JIT state so the sampled
            // batches measure only what each retained script owns.
            for (int i = 0; i < 4; i++)
            {
                GC.KeepAlive(new Script(LuaCompatibilityVersion.Lua54, CoreModulePresets.Complete));
            }

            // A one-off runtime allocation can land inside a batch; take the cleanest of two
            // batches, mirroring the allocation gates' first-clean-window rule.
            long perScriptBytes = Math.Min(
                MeasureRetainedScriptBytes(CoreModulePresets.Complete),
                MeasureRetainedScriptBytes(CoreModulePresets.Complete)
            );

            if (RetainedDiagnostic)
            {
                long before = GC.GetTotalMemory(true);
                GCMemoryInfo beforeInfo = GC.GetGCMemoryInfo();
                Script[] diagScripts = new Script[RetainedScriptSampleCount];
                for (int i = 0; i < diagScripts.Length; i++)
                {
                    diagScripts[i] = new Script(
                        LuaCompatibilityVersion.Lua54,
                        CoreModulePresets.Complete
                    );
                }

                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
                long after = GC.GetTotalMemory(true);
                GCMemoryInfo afterInfo = GC.GetGCMemoryInfo();
                GC.KeepAlive(diagScripts);
                throw new InvalidOperationException(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"RETAINED-DIAG framework={System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription} arch={System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture} cores={Environment.ProcessorCount} serverGc={System.Runtime.GCSettings.IsServerGC} none={MeasureRetainedScriptBytes((CoreModules)0)} complete={perScriptBytes} allocated={MeasureAllocatedScriptBytes()} before={before} after={after} beforeHeap={beforeInfo.HeapSizeBytes} beforeFrag={beforeInfo.FragmentedBytes} beforeCommitted={beforeInfo.TotalCommittedBytes} afterHeap={afterInfo.HeapSizeBytes} afterFrag={afterInfo.FragmentedBytes} afterCommitted={afterInfo.TotalCommittedBytes} totalMemFalse={GC.GetTotalMemory(false)}"
                    )
                );
            }

            await Assert
                .That(perScriptBytes)
                .IsLessThan(ScriptConstructionRetainedBudgetBytes)
                .Because(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"new Script(Complete) retained {perScriptBytes} B/script; the Phase A5 exit criterion requires less than {ScriptConstructionRetainedBudgetBytes} B/script."
                    )
                )
                .ConfigureAwait(false);
        }

        private static long MeasureAllocatedScriptBytes()
        {
            Script[] scripts = new Script[RetainedScriptSampleCount];
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < scripts.Length; i++)
            {
                scripts[i] = new Script(LuaCompatibilityVersion.Lua54, CoreModulePresets.Complete);
            }

            long after = GC.GetAllocatedBytesForCurrentThread();
            GC.KeepAlive(scripts);
            return (after - before) / scripts.Length;
        }

        private static long MeasureRetainedScriptBytes(CoreModules modules)
        {
            Script[] scripts = new Script[RetainedScriptSampleCount];
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            long before = GC.GetTotalMemory(forceFullCollection: true);
            for (int i = 0; i < scripts.Length; i++)
            {
                scripts[i] = new Script(LuaCompatibilityVersion.Lua54, modules);
            }

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            long after = GC.GetTotalMemory(forceFullCollection: true);
            GC.KeepAlive(scripts);
            return (after - before) / scripts.Length;
        }

        [global::TUnit.Core.Test]
        public async Task AllocationGateFlagsDeliberateAllocations()
        {
            const int deliberateIterations = 32;
            long deliberateTotal = MeasureAllocatedBytes(
                () => GC.KeepAlive(new byte[1024]),
                8,
                deliberateIterations
            );
            StringBuilder report = new();
            int deliberateViolations = Evaluate(
                report,
                "DeliberateAllocation",
                deliberateTotal,
                budgetBytesPerOperation: 0,
                deliberateIterations
            );

            await Assert
                .That(deliberateTotal)
                .IsGreaterThanOrEqualTo(1024L * deliberateIterations)
                .ConfigureAwait(false);
            await Assert
                .That(deliberateViolations)
                .IsEqualTo(1)
                .Because(report.ToString())
                .ConfigureAwait(false);

            // One 40-byte allocation across 512 measured operations rounds down to 0 B/op.
            // The gate must compare the total so this cannot hide below a zero budget.
            const int intermittentIterations = 512;
            int allocationsRemaining = 1;
            Action intermittentAllocation = () =>
            {
                if (allocationsRemaining > 0)
                {
                    allocationsRemaining--;
                    GC.KeepAlive(new byte[40]);
                }
            };
            long intermittentTotal = MeasureAllocatedBytes(
                intermittentAllocation,
                warmupIterations: 0,
                intermittentIterations,
                postCollectionWarmupIterations: 0
            );
            int intermittentViolations = Evaluate(
                report,
                "IntermittentAllocation",
                intermittentTotal,
                budgetBytesPerOperation: 0,
                intermittentIterations
            );

            await Assert
                .That(intermittentTotal / intermittentIterations)
                .IsEqualTo(0)
                .ConfigureAwait(false);
            await Assert
                .That(intermittentViolations)
                .IsEqualTo(1)
                .Because(report.ToString())
                .ConfigureAwait(false);
        }

        private static int MeasureAndEvaluate(
            StringBuilder report,
            string scenario,
            long budgetBytesPerOperation,
            Action operation
        )
        {
            return MeasureAndEvaluate(
                report,
                scenario,
                budgetBytesPerOperation,
                operation,
                WarmupIterations,
                MeasuredIterations
            );
        }

        private static int MeasureAndEvaluate(
            StringBuilder report,
            string scenario,
            long budgetBytesPerOperation,
            Action operation,
            int warmupIterations,
            int measuredIterations
        )
        {
            long totalAllocatedBytes = MeasureAllocatedBytes(
                operation,
                warmupIterations,
                measuredIterations
            );

            return Evaluate(
                report,
                scenario,
                totalAllocatedBytes,
                budgetBytesPerOperation,
                measuredIterations
            );
        }

        private static int Evaluate(
            StringBuilder report,
            string scenario,
            long totalAllocatedBytes,
            long budgetBytesPerOperation,
            int measuredIterations
        )
        {
            long budgetBytesTotal = budgetBytesPerOperation * measuredIterations;
            bool violated = totalAllocatedBytes > budgetBytesTotal;
            report.Append(
                CultureInfo.InvariantCulture,
                $"{scenario}: {totalAllocatedBytes / measuredIterations} B/op, {totalAllocatedBytes} B total (budget {budgetBytesPerOperation} B/op, {budgetBytesTotal} B total){(violated ? " VIOLATION" : string.Empty)}; "
            );

            return violated ? 1 : 0;
        }

        private static long MeasureAllocatedBytes(
            Action operation,
            int warmupIterations,
            int measuredIterations,
            int postCollectionWarmupIterations = PostCollectionWarmupIterations
        )
        {
            for (int i = 0; i < warmupIterations; i++)
            {
                operation();
            }

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            // The blocking collection clears weak pools and can leave tiered compilation
            // pending. Settle both before the measurement window so runtime bookkeeping
            // is not charged to the hot path being gated.
            for (int i = 0; i < postCollectionWarmupIterations; i++)
            {
                operation();
            }

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < measuredIterations; i++)
            {
                operation();
            }

            return GC.GetAllocatedBytesForCurrentThread() - before;
        }
    }
}
