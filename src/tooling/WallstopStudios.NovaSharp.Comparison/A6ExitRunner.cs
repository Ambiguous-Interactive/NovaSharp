namespace WallstopStudios.NovaSharp.Comparison
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Text.Json;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Benchmarks;

    /// <summary>
    /// Produces the A6 string-heavy and cold-load measurements used by the
    /// performance exit gates. The Python driver in
    /// <c>scripts/benchmarks/measure-a6-exit.py</c> runs the same workloads
    /// through reference Lua and this runner, then reports the ratios.
    /// </summary>
    internal static class A6ExitRunner
    {
        private static readonly ScriptScenario[] StringScenarios =
        {
            ScriptScenario.StringPatternGsubFind,
            ScriptScenario.StringFormat,
            ScriptScenario.StringConcatChains,
            ScriptScenario.StringMixed,
        };

        private static readonly ScriptComplexity[] ColdLoadSizes =
        {
            ScriptComplexity.Tiny,
            ScriptComplexity.Small,
            ScriptComplexity.Medium,
            ScriptComplexity.Large,
        };

        private const int StringRounds = 5;
        private const int ColdRounds = 5;
        private const int HostColdIterations = 200;
        private const int ColdBatchSize = 64;
        private const int MaximumColdBatchSize = 16_384;
        private const int MinimumIterations = 100;
        private const double StringWarmupSeconds = 2.0;
        private const double ColdWarmupSeconds = 2.0;
        private const double MinimumTargetSeconds = 0.1;

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        };

        /// <summary>
        /// Runs an A6 exit command when <c>--a6-exit</c> is present.
        /// </summary>
        public static bool TryRun(string[] args, out int exitCode)
        {
            exitCode = 0;
            int optionIndex = Array.IndexOf(args, "--a6-exit");
            if (optionIndex < 0)
            {
                return false;
            }

            string[] command = args[(optionIndex + 1)..];
            try
            {
                if (command.Length == 0)
                {
                    throw new ArgumentException("--a6-exit requires 'export' or 'run'.");
                }

                switch (command[0])
                {
                    case "export":
                        if (command.Length != 2)
                        {
                            throw new ArgumentException(
                                "--a6-exit export requires one output directory."
                            );
                        }

                        ExportWorkloads(command[1]);
                        break;

                    case "run":
                        if (command.Length < 2 || command.Length > 3)
                        {
                            throw new ArgumentException(
                                "--a6-exit run requires <lua-version> [target-seconds]."
                            );
                        }

                        LuaVersion version = ParseVersion(command[1]);
                        double targetSeconds =
                            command.Length > 2 ? ParsePositive(command[2], "target-seconds") : 1.0;
                        if (targetSeconds < MinimumTargetSeconds)
                        {
                            throw new ArgumentException(
                                $"target-seconds must be at least {MinimumTargetSeconds.ToString(CultureInfo.InvariantCulture)} so the process CPU clock can resolve each round."
                            );
                        }

                        RunMeasurements(version, command[1], targetSeconds);
                        break;

                    default:
                        throw new ArgumentException($"Unknown --a6-exit command '{command[0]}'.");
                }
            }
            catch (ArgumentException exception)
            {
                Console.Error.WriteLine(exception.Message);
                exitCode = 1;
            }
            catch (IOException exception)
            {
                Console.Error.WriteLine(exception.Message);
                exitCode = 1;
            }

            return true;
        }

        private static void ExportWorkloads(string directory)
        {
            string stringDirectory = Path.Combine(directory, "string");
            string coldDirectory = Path.Combine(directory, "cold-load");
            Directory.CreateDirectory(stringDirectory);
            Directory.CreateDirectory(coldDirectory);

            List<string> stringNames = new(StringScenarios.Length);
            List<string> coldLoadNames = new(ColdLoadSizes.Length);

            foreach (ScriptScenario scenario in StringScenarios)
            {
                string name = BenchmarkScripts.GetScenarioName(scenario);
                stringNames.Add(name);
                File.WriteAllText(
                    Path.Combine(stringDirectory, name + ".lua"),
                    BenchmarkScripts.GetScript(scenario)
                );
            }

            foreach (ScriptComplexity complexity in ColdLoadSizes)
            {
                string name = complexity.ToString();
                coldLoadNames.Add(name);
                File.WriteAllText(
                    Path.Combine(coldDirectory, name + ".lua"),
                    LuaScriptCorpus.GetCompilationScript(complexity)
                );
            }

            File.WriteAllText(
                Path.Combine(directory, "manifest.json"),
                JsonSerializer.Serialize(
                    new A6Manifest { String = stringNames, ColdLoad = coldLoadNames },
                    SerializerOptions
                )
            );

            Console.WriteLine(
                string.Format(
                    CultureInfo.InvariantCulture,
                    "Exported A6 workloads to {0}.",
                    directory
                )
            );
        }

        private static void RunMeasurements(
            LuaVersion version,
            string versionLabel,
            double targetSeconds
        )
        {
            List<A6Measurement> measurements = new();

            foreach (ScriptScenario scenario in StringScenarios)
            {
                measurements.Add(
                    MeasureStringWorkload(scenario, version, versionLabel, targetSeconds)
                );
            }

            foreach (ScriptComplexity complexity in ColdLoadSizes)
            {
                measurements.Add(MeasureColdLoad(complexity, version, versionLabel, targetSeconds));
            }

            Console.WriteLine(JsonSerializer.Serialize(measurements, SerializerOptions));
        }

        private static A6Measurement MeasureStringWorkload(
            ScriptScenario scenario,
            LuaVersion version,
            string versionLabel,
            double targetSeconds
        )
        {
            string source = BenchmarkScripts.GetScript(scenario);
            using LuaEngine engine = LuaEngine.Create(
                new LuaEngineOptions { EnableScriptCaching = false, Version = version }
            );
            LuaChunk chunk = engine.Compile(
                source,
                "a6_" + BenchmarkScripts.GetScenarioName(scenario)
            );
            string result = chunk.Run().ToString();

            long warmupStart = Stopwatch.GetTimestamp();
            while (Stopwatch.GetElapsedTime(warmupStart).TotalSeconds < StringWarmupSeconds)
            {
                chunk.Run();
            }

            (double microseconds, long allocatedBytes, int iterations) = Measure(
                () => chunk.Run(),
                targetSeconds,
                StringRounds
            );

            return new A6Measurement
            {
                Kind = "string",
                Workload = BenchmarkScripts.GetScenarioName(scenario),
                Version = versionLabel,
                Iterations = iterations,
                Microseconds = microseconds,
                AllocatedBytes = allocatedBytes,
                Result = result,
            };
        }

        private static A6Measurement MeasureColdLoad(
            ScriptComplexity complexity,
            LuaVersion version,
            string versionLabel,
            double targetSeconds
        )
        {
            string source = LuaScriptCorpus.GetCompilationScript(complexity);
            LuaEngineOptions options = new() { EnableScriptCaching = false, Version = version };

            int batchSize = SelectColdBatchSize(options, source);
            int requestedIterations = Math.Max(
                CalibrateCold(options, source, targetSeconds),
                batchSize
            );
            int iterations = ((requestedIterations + batchSize - 1) / batchSize) * batchSize;
            long warmupStart = Stopwatch.GetTimestamp();
            do
            {
                RunColdBatches(options, source, iterations, batchSize);
            } while (Stopwatch.GetElapsedTime(warmupStart).TotalSeconds < ColdWarmupSeconds);

            (
                double microseconds,
                long allocatedBytes,
                int effectiveBatchSize,
                int effectiveIterations
            ) = MeasureColdBatches(options, source, iterations, batchSize);

            (double hostMicroseconds, long hostAllocatedBytes, _) = Measure(
                () =>
                {
                    using LuaEngine fresh = LuaEngine.Create(options);
                    fresh.Compile(source, "a6_host_cold");
                },
                0.05,
                1,
                HostColdIterations
            );

            double? firstRunMicroseconds = complexity
                is ScriptComplexity.Medium
                    or ScriptComplexity.Large
                ? MeasureColdFirstRun(options, source)
                : null;

            return new A6Measurement
            {
                Kind = "cold",
                Workload = complexity.ToString(),
                Version = versionLabel,
                Iterations = effectiveIterations,
                Microseconds = microseconds,
                AllocatedBytes = allocatedBytes,
                HostMicroseconds = hostMicroseconds,
                HostAllocatedBytes = hostAllocatedBytes,
                FirstRunMicroseconds = firstRunMicroseconds,
                BatchSize = effectiveBatchSize,
            };
        }

        private static double MeasureColdFirstRun(LuaEngineOptions options, string source)
        {
            Process process = Process.GetCurrentProcess();
            double bestMicroseconds = double.MaxValue;
            for (int round = 0; round < 3; round++)
            {
                using LuaEngine engine = LuaEngine.Create(options);
                LuaChunk chunk = engine.Compile(source, "a6_first_run");

                process.Refresh();
                TimeSpan processorBefore = process.TotalProcessorTime;
                chunk.Run();
                process.Refresh();
                TimeSpan processorAfter = process.TotalProcessorTime;

                bestMicroseconds = Math.Min(
                    bestMicroseconds,
                    (processorAfter - processorBefore).TotalMilliseconds * 1000.0
                );
            }

            if (bestMicroseconds <= 0)
            {
                throw new InvalidOperationException(
                    "First-run rounds were too short to resolve process CPU time."
                );
            }

            return bestMicroseconds;
        }

        private static int CalibrateCold(
            LuaEngineOptions options,
            string source,
            double targetSeconds
        )
        {
            using LuaEngine engine = LuaEngine.Create(options);
            long start = Stopwatch.GetTimestamp();
            int count = 0;
            do
            {
                engine.Compile(source, "a6_cold_calibrate");
                count++;
            } while (count < 5 || Stopwatch.GetElapsedTime(start).TotalSeconds < 0.05);

            double perCompile = Stopwatch.GetElapsedTime(start).TotalSeconds / count;
            return Math.Clamp(
                (int)Math.Ceiling(targetSeconds / perCompile),
                MinimumIterations,
                100_000
            );
        }

        private static int SelectColdBatchSize(LuaEngineOptions options, string source)
        {
            Process process = Process.GetCurrentProcess();
            int batchSize = ColdBatchSize;
            while (batchSize <= MaximumColdBatchSize)
            {
                // Require several consecutive resolvable probes so a process-wide
                // tick from GC/background work cannot select a batch that is too
                // small for the compile clock.
                int resolvedProbes = 0;
                for (int probe = 0; probe < 3; probe++)
                {
                    using LuaEngine engine = LuaEngine.Create(options);

                    process.Refresh();
                    TimeSpan processorBefore = process.TotalProcessorTime;
                    for (int i = 0; i < batchSize; i++)
                    {
                        engine.Compile(source, "a6_cold_resolution");
                    }

                    process.Refresh();
                    if (process.TotalProcessorTime > processorBefore)
                    {
                        resolvedProbes++;
                    }
                }

                if (resolvedProbes == 3)
                {
                    return batchSize;
                }

                batchSize *= 2;
            }

            throw new InvalidOperationException(
                "The process CPU clock cannot resolve a cold-load batch up to "
                    + MaximumColdBatchSize.ToString(CultureInfo.InvariantCulture)
                    + " compiles."
            );
        }

        private static void RunColdBatches(
            LuaEngineOptions options,
            string source,
            int iterations,
            int batchSize
        )
        {
            int remaining = iterations;
            while (remaining > 0)
            {
                int count = Math.Min(batchSize, remaining);
                using LuaEngine engine = LuaEngine.Create(options);
                for (int i = 0; i < count; i++)
                {
                    engine.Compile(source, "a6_cold_settle");
                }

                remaining -= count;
            }
        }

        private static (
            double Microseconds,
            long AllocatedBytes,
            int EffectiveBatchSize,
            int EffectiveIterations
        ) MeasureColdBatches(LuaEngineOptions options, string source, int iterations, int batchSize)
        {
            Process process = Process.GetCurrentProcess();
            double bestMicroseconds = double.MaxValue;
            long minimumAllocatedBytes = long.MaxValue;
            int effectiveBatchSize = batchSize;
            int effectiveIterations = iterations;

            for (int round = 0; round < ColdRounds; round++)
            {
                double roundMicroseconds = 0;
                long roundAllocatedBytes = 0;
                int compiled = 0;
                int activeBatchSize = batchSize;

                while (compiled < iterations)
                {
                    // Always run a full batch, including the last one, so a coarse
                    // clock never sees a short tail batch.
                    int count = activeBatchSize;
                    using LuaEngine engine = LuaEngine.Create(options);

                    process.Refresh();
                    long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
                    TimeSpan processorBefore = process.TotalProcessorTime;

                    for (int i = 0; i < count; i++)
                    {
                        engine.Compile(source, "a6_cold");
                    }

                    process.Refresh();
                    long allocatedAfter = GC.GetAllocatedBytesForCurrentThread();
                    TimeSpan processorAfter = process.TotalProcessorTime;

                    double batchMicroseconds =
                        (processorAfter - processorBefore).TotalMilliseconds * 1000.0;
                    if (batchMicroseconds <= 0)
                    {
                        if (activeBatchSize >= MaximumColdBatchSize)
                        {
                            throw new InvalidOperationException(
                                "A cold-load batch was too short to resolve process CPU time."
                            );
                        }

                        // The probe was unlucky or the clock is coarse; grow the batch
                        // and retry this segment instead of aborting the run.
                        activeBatchSize = Math.Min(activeBatchSize * 2, MaximumColdBatchSize);
                        continue;
                    }

                    effectiveBatchSize = Math.Max(effectiveBatchSize, activeBatchSize);
                    roundMicroseconds += batchMicroseconds;
                    roundAllocatedBytes += allocatedAfter - allocatedBefore;
                    compiled += count;
                }

                double microseconds = roundMicroseconds / compiled;
                long allocatedBytes = roundAllocatedBytes / compiled;
                effectiveIterations = Math.Max(effectiveIterations, compiled);
                bestMicroseconds = Math.Min(bestMicroseconds, microseconds);
                minimumAllocatedBytes = Math.Min(minimumAllocatedBytes, allocatedBytes);
            }

            if (bestMicroseconds <= 0)
            {
                throw new InvalidOperationException(
                    "Cold-load rounds were too short to resolve process CPU time."
                );
            }

            return (
                bestMicroseconds,
                minimumAllocatedBytes,
                effectiveBatchSize,
                effectiveIterations
            );
        }

        private static (double Microseconds, long AllocatedBytes, int Iterations) Measure(
            Action operation,
            double targetSeconds,
            int rounds,
            int fixedIterations = 0
        )
        {
            int iterations =
                fixedIterations > 0 ? fixedIterations : Calibrate(operation, targetSeconds);
            Process process = Process.GetCurrentProcess();
            double bestMicroseconds = double.MaxValue;
            long minimumAllocatedBytes = long.MaxValue;

            if (fixedIterations == 0)
            {
                // Let the calibrated iteration count reach its steady-state tier before measuring.
                for (int iteration = 0; iteration < iterations; iteration++)
                {
                    operation();
                }
            }

            for (int round = 0; round < rounds; round++)
            {
                process.Refresh();
                long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
                TimeSpan processorBefore = process.TotalProcessorTime;

                for (int iteration = 0; iteration < iterations; iteration++)
                {
                    operation();
                }

                process.Refresh();
                long allocatedAfter = GC.GetAllocatedBytesForCurrentThread();
                TimeSpan processorAfter = process.TotalProcessorTime;

                double microseconds =
                    (processorAfter - processorBefore).TotalMilliseconds * 1000.0 / iterations;
                long allocatedBytes = (allocatedAfter - allocatedBefore) / iterations;

                bestMicroseconds = Math.Min(bestMicroseconds, microseconds);
                minimumAllocatedBytes = Math.Min(minimumAllocatedBytes, allocatedBytes);
            }

            if (bestMicroseconds <= 0)
            {
                throw new InvalidOperationException(
                    "Measured rounds were too short to resolve process CPU time."
                );
            }

            return (bestMicroseconds, minimumAllocatedBytes, iterations);
        }

        private static int Calibrate(Action operation, double targetSeconds)
        {
            long start = Stopwatch.GetTimestamp();
            int count = 0;
            do
            {
                operation();
                count++;
            } while (count < 3 || Stopwatch.GetElapsedTime(start).TotalSeconds < 0.05);

            double perOperation = Stopwatch.GetElapsedTime(start).TotalSeconds / count;
            int iterations = (int)Math.Ceiling(targetSeconds / perOperation);
            return Math.Clamp(iterations, 10, 100_000);
        }

        private static LuaVersion ParseVersion(string value) =>
            value switch
            {
                "5.1" => LuaVersion.Lua51,
                "5.2" => LuaVersion.Lua52,
                "5.3" => LuaVersion.Lua53,
                "5.4" => LuaVersion.Lua54,
                "5.5" => LuaVersion.Lua55,
                _ => throw new ArgumentException(
                    $"Unsupported Lua version '{value}'. Expected 5.1 through 5.5."
                ),
            };

        private static double ParsePositive(string value, string name)
        {
            if (
                !double.TryParse(
                    value,
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out double parsed
                )
                || parsed <= 0
                || !double.IsFinite(parsed)
            )
            {
                throw new ArgumentException($"{name} must be a positive number.");
            }

            return parsed;
        }

        /// <summary>
        /// Names of the exported workloads, so the Python driver never measures a
        /// stale file left in the output directory.
        /// </summary>
        private sealed class A6Manifest
        {
            /// <summary>Exported string workload names.</summary>
            public List<string> String { get; set; }

            /// <summary>Exported cold-load corpus names.</summary>
            public List<string> ColdLoad { get; set; }
        }

        /// <summary>
        /// One serialized measurement row consumed by the Python driver.
        /// </summary>
        private sealed class A6Measurement
        {
            /// <summary>Measurement family: <c>string</c> or <c>cold</c>.</summary>
            public string Kind { get; set; }

            /// <summary>Workload name shared with the reference Lua driver.</summary>
            public string Workload { get; set; }

            /// <summary>Lua compatibility version measured for this row.</summary>
            public string Version { get; set; }

            /// <summary>Calibrated iterations measured in each round.</summary>
            public int Iterations { get; set; }

            /// <summary>Best per-operation CPU time across measured rounds.</summary>
            public double Microseconds { get; set; }

            /// <summary>
            /// Minimum per-operation allocation across measured rounds. Cold rows use
            /// <see cref="HostAllocatedBytes"/> for the allocation gate; this field is
            /// retained in the JSON/passes sidecar as raw diagnostic data.
            /// </summary>
            public long AllocatedBytes { get; set; }

            /// <summary>Printed workload result used to reject divergent timings.</summary>
            public string Result { get; set; }

            /// <summary>
            /// Fresh-engine CPU time for cold-load rows; otherwise null. Kept in the
            /// JSON/passes sidecar as raw diagnostic data; the Markdown report uses
            /// <see cref="HostAllocatedBytes"/> for the allocation gate.
            /// </summary>
            public double? HostMicroseconds { get; set; }

            /// <summary>Fresh-engine allocation for cold-load rows; otherwise null.</summary>
            public long? HostAllocatedBytes { get; set; }

            /// <summary>First-run CPU time for cold-load rows; otherwise null.</summary>
            public double? FirstRunMicroseconds { get; set; }

            /// <summary>
            /// Compiles per engine for cold-load rows; selected so the process CPU
            /// clock can resolve each batch. Null for string rows.
            /// </summary>
            public int? BatchSize { get; set; }
        }
    }
}
