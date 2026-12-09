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
        /// <summary>
        /// Allocated bytes per <c>Script.LoadString</c> for the large corpus in the
        /// 2025-12-06 container baseline
        /// (<c>docs/performance-history/container-baseline-2025-12-06</c>).
        /// The cold-load allocation gate requires at least a 5x reduction.
        /// </summary>
        internal const long ColdLoadAllocationBaselineBytes = 3_179_074;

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
        private const double StringWarmupSeconds = 2.0;
        private const double ColdWarmupSeconds = 2.0;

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

            // Replace the generated directories so a removed workload cannot remain
            // discoverable and break the next run with a missing measurement.
            if (Directory.Exists(stringDirectory))
            {
                Directory.Delete(stringDirectory, recursive: true);
            }

            if (Directory.Exists(coldDirectory))
            {
                Directory.Delete(coldDirectory, recursive: true);
            }

            Directory.CreateDirectory(stringDirectory);
            Directory.CreateDirectory(coldDirectory);

            foreach (ScriptScenario scenario in StringScenarios)
            {
                File.WriteAllText(
                    Path.Combine(
                        stringDirectory,
                        BenchmarkScripts.GetScenarioName(scenario) + ".lua"
                    ),
                    BenchmarkScripts.GetScript(scenario)
                );
            }

            foreach (ScriptComplexity complexity in ColdLoadSizes)
            {
                File.WriteAllText(
                    Path.Combine(coldDirectory, complexity + ".lua"),
                    LuaScriptCorpus.GetCompilationScript(complexity)
                );
            }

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
            using LuaEngine engine = LuaEngine.Create(options);

            long warmupStart = Stopwatch.GetTimestamp();
            do
            {
                engine.Compile(source, "a6_cold_warmup");
            } while (Stopwatch.GetElapsedTime(warmupStart).TotalSeconds < ColdWarmupSeconds);

            (double microseconds, long allocatedBytes, int iterations) = Measure(
                () => engine.Compile(source, "a6_cold"),
                targetSeconds,
                ColdRounds
            );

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

            return new A6Measurement
            {
                Kind = "cold",
                Workload = complexity.ToString(),
                Version = versionLabel,
                Iterations = iterations,
                Microseconds = microseconds,
                AllocatedBytes = allocatedBytes,
                HostMicroseconds = hostMicroseconds,
                HostAllocatedBytes = hostAllocatedBytes,
            };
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

            /// <summary>Minimum per-operation allocation across measured rounds.</summary>
            public long AllocatedBytes { get; set; }

            /// <summary>Fresh-engine CPU time for cold-load rows; otherwise null.</summary>
            public double? HostMicroseconds { get; set; }

            /// <summary>Fresh-engine allocation for cold-load rows; otherwise null.</summary>
            public long? HostAllocatedBytes { get; set; }
        }
    }
}
