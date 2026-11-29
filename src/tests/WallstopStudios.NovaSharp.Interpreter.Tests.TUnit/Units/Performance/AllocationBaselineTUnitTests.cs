namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Performance
{
    using System;
    using System.Buffers;
    using System.Globalization;
    using System.Text;
    using System.Threading.Tasks;
    using global::NovaSharp;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;
    using WallstopStudios.NovaSharp.Interpreter.Compatibility;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;
    using WallstopStudios.NovaSharp.Interpreter.Execution.Scopes;
    using WallstopStudios.NovaSharp.Interpreter.Modules;
    using WallstopStudios.NovaSharp.Tests.TestInfrastructure.Scopes;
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
        private const int MeasurementAttempts = 3;
        private const int CoroutineCreateWarmupIterations = 32;
        private const int CoroutineCreateMeasuredIterations = 64;
        private const int InteropWarmupIterations = 32;
        private const int InteropMeasuredIterations = 128;
        private const int ExecIncrIterations = 256;
        private const int TableEntries = 64;

        private const long ExecIncrBudgetBytesPerOperation = 0;
        private const long OneResultCallBudgetBytesPerOperation = 0;
        private const long CoroutineCreateBudgetBytesPerOperation = 17_600;
        private const long CoroutineResumeBudgetBytesPerOperation = 48;
        private const long TableGetSetBudgetBytesPerOperation = 0;
        private const long InteropCallbackBudgetBytesPerOperation = 384;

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
        public async Task LuaCallReusesThreadLocalScopeWhenSharedArrayPoolIsEmpty()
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

            ValueSlot[][] held = new ValueSlot[16][];
            for (int i = 0; i < held.Length; i++)
            {
                held[i] = ArrayPool<ValueSlot>.Shared.Rent(1);
            }

            using DeferredActionScope cleanup = DeferredActionScope.Run(() =>
            {
                for (int i = 0; i < held.Length; i++)
                {
                    if (held[i] != null)
                    {
                        ArrayPool<ValueSlot>.Shared.Return(held[i], clearArray: true);
                    }
                }
            });

            long allocated = MeasureAllocatedBytes(
                () =>
                {
                    double result = callable.ExecuteNumber(argument);
                    if (result != 42d)
                    {
                        throw new InvalidOperationException(
                            "Scope-cache allocation probe returned an unexpected value."
                        );
                    }
                },
                warmupIterations: 0,
                measuredIterations: 1,
                postCollectionWarmupIterations: 0
            );

            await Assert
                .That(allocated)
                .IsEqualTo(0)
                .Because(
                    "Lua calls must reuse the LocalScope array retained on the pooled CallStackItem instead of renting a 16-slot array from the drained shared pool."
                )
                .ConfigureAwait(false);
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

        [global::TUnit.Core.Test]
        public async Task RecurringAllocationFailsEveryMeasurementAttempt()
        {
            StringBuilder report = new();
            int violations = MeasureAndEvaluate(
                report,
                "RecurringAllocation",
                budgetBytesPerOperation: 0,
                () => GC.KeepAlive(new byte[16]),
                warmupIterations: 8,
                measuredIterations: 32
            );

            await Assert.That(violations).IsEqualTo(1).ConfigureAwait(false);
            await Assert
                .That(report.ToString())
                .Contains(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"no clean attempt in {MeasurementAttempts}"
                    )
                )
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
            long budgetBytesTotal = budgetBytesPerOperation * measuredIterations;
            long bestTotalAllocatedBytes = long.MaxValue;
            for (int attempt = 1; attempt <= MeasurementAttempts; attempt++)
            {
                long totalAllocatedBytes = MeasureAllocatedBytes(
                    operation,
                    warmupIterations,
                    measuredIterations
                );
                if (totalAllocatedBytes <= budgetBytesTotal)
                {
                    string cleanScenario =
                        attempt == 1
                            ? scenario
                            : string.Create(
                                CultureInfo.InvariantCulture,
                                $"{scenario} (clean attempt {attempt}/{MeasurementAttempts})"
                            );
                    return Evaluate(
                        report,
                        cleanScenario,
                        totalAllocatedBytes,
                        budgetBytesPerOperation,
                        measuredIterations
                    );
                }

                bestTotalAllocatedBytes = Math.Min(bestTotalAllocatedBytes, totalAllocatedBytes);
            }

            return Evaluate(
                report,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{scenario} (no clean attempt in {MeasurementAttempts})"
                ),
                bestTotalAllocatedBytes,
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
