namespace WallstopStudios.NovaSharp.PerfScenarios
{
    using System;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Text.Json;
    using global::NovaSharp;
    using WallstopStudios.NovaSharp.Interpreter.DataTypes;

    /// <summary>
    /// Deterministic hot-path scenario runner used by the callgrind instruction-count
    /// harness and saved-binary A/B workflows.
    /// </summary>
    internal static class Program
    {
        private const int ExecIncrInnerIterations = 256;
        private const int TableEntries = 64;
        private const int DefaultExecIncrIterations = 64;
        private const int DefaultOneResultCallIterations = 4096;
        private const int DefaultCoroutineResumeIterations = 4096;
        private const int DefaultTableGetSetIterations = 256;

        private const uint ScenarioStringHashSeed = 0x6D2B79F5u;

        private static bool WarmupScenarios;

        private static readonly string[] ScenarioNames =
        {
            "ExecIncr",
            "OneResultCall",
            "CoroutineResume",
            "TableGetSet",
        };

        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        };

        /// <summary>
        /// Runs one deterministic scenario and writes its result JSON.
        /// </summary>
        public static int Main(string[] args)
        {
            TableStorage.UseDeterministicStringHashSeedForPerfScenarios(ScenarioStringHashSeed);
            try
            {
                return Run(args);
            }
            catch (ArgumentException exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 2;
            }
            catch (IOException exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 1;
            }
            catch (LuaException exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 1;
            }
        }

        private static int Run(string[] args)
        {
            string scenario = null;
            int iterations = 0;
            string outputPath = null;

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (string.Equals(arg, "--list", StringComparison.Ordinal))
                {
                    foreach (string name in ScenarioNames)
                    {
                        Console.WriteLine(name);
                    }

                    return 0;
                }

                if (string.Equals(arg, "--warmup", StringComparison.Ordinal))
                {
                    WarmupScenarios = true;
                    continue;
                }

                if (TryReadOption(args, ref i, "--scenario", out string scenarioValue))
                {
                    scenario = scenarioValue;
                    continue;
                }

                if (TryReadOption(args, ref i, "--iterations", out string iterationValue))
                {
                    if (
                        !int.TryParse(
                            iterationValue,
                            NumberStyles.None,
                            CultureInfo.InvariantCulture,
                            out iterations
                        )
                        || iterations <= 0
                    )
                    {
                        throw new ArgumentException("--iterations must be a positive integer.");
                    }

                    continue;
                }

                if (TryReadOption(args, ref i, "--out", out string outputValue))
                {
                    outputPath = outputValue;
                    continue;
                }

                throw new ArgumentException($"Unknown argument '{arg}'.");
            }

            if (string.IsNullOrWhiteSpace(scenario))
            {
                throw new ArgumentException(
                    "Usage: WallstopStudios.NovaSharp.PerfScenarios --scenario <ExecIncr|OneResultCall|CoroutineResume|TableGetSet> [--iterations N] [--out PATH] [--warmup]"
                );
            }

            if (iterations == 0)
            {
                iterations = DefaultIterations(scenario);
            }

            ScenarioResult result = RunScenario(scenario, iterations);
            string json = JsonSerializer.Serialize(result, SerializerOptions);
            if (string.IsNullOrWhiteSpace(outputPath))
            {
                Console.WriteLine(json);
            }
            else
            {
                string directory = Path.GetDirectoryName(Path.GetFullPath(outputPath));
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(outputPath, json + "\n");
            }

            return 0;
        }

        private static bool TryReadOption(
            string[] args,
            ref int index,
            string name,
            out string value
        )
        {
            string arg = args[index];
            if (string.Equals(arg, name, StringComparison.Ordinal))
            {
                if (index + 1 >= args.Length)
                {
                    throw new ArgumentException(name + " requires a value.");
                }

                value = args[++index];
                return true;
            }

            string prefix = name + "=";
            if (arg.StartsWith(prefix, StringComparison.Ordinal))
            {
                value = arg.Substring(prefix.Length);
                return true;
            }

            value = null;
            return false;
        }

        private static int DefaultIterations(string scenario)
        {
            return scenario switch
            {
                "ExecIncr" => DefaultExecIncrIterations,
                "OneResultCall" => DefaultOneResultCallIterations,
                "CoroutineResume" => DefaultCoroutineResumeIterations,
                "TableGetSet" => DefaultTableGetSetIterations,
                _ => throw new ArgumentException($"Unknown scenario '{scenario}'."),
            };
        }

        private static ScenarioResult RunScenario(string scenario, int iterations)
        {
            return scenario switch
            {
                "ExecIncr" => RunExecIncr(iterations),
                "OneResultCall" => RunOneResultCall(iterations),
                "CoroutineResume" => RunCoroutineResume(iterations),
                "TableGetSet" => RunTableGetSet(iterations),
                _ => throw new ArgumentException($"Unknown scenario '{scenario}'."),
            };
        }

        private static LuaEngine CreateEngine()
        {
            return LuaEngine.Create(
                new LuaEngineOptions { EnableScriptCaching = false, Version = LuaVersion.Lua54 }
            );
        }

        private static ScenarioResult RunExecIncr(int iterations)
        {
            using LuaEngine engine = CreateEngine();
            LuaFunction function = engine
                .Compile(
                    """
                    return function(n)
                        local total = 0
                        for i = 1, n do
                            total = total + i
                        end
                        return total
                    end
                    """,
                    "perf_exec_incr"
                )
                .Run()
                .AsFunction();
            LuaValue argument = LuaValue.FromInteger(ExecIncrInnerIterations);
            const long ExpectedIterationResult =
                (ExecIncrInnerIterations * (ExecIncrInnerIterations + 1L)) / 2L;
            if (WarmupScenarios)
            {
                _ = function.Call(argument);
            }

            long total = 0;
            Stopwatch stopwatch = Stopwatch.StartNew();
            for (int i = 0; i < iterations; i++)
            {
                long value = function.Call(argument).AsInteger();
                if (value != ExpectedIterationResult)
                {
                    throw new InvalidOperationException("ExecIncr returned an unexpected value.");
                }

                total += value;
            }

            stopwatch.Stop();
            return CreateResult("ExecIncr", iterations, total, stopwatch);
        }

        private static ScenarioResult RunOneResultCall(int iterations)
        {
            using LuaEngine engine = CreateEngine();
            LuaFunction inner = engine
                .Compile("return function(x) return x + 1 end", "perf_one_result_inner")
                .Run()
                .AsFunction();
            engine.Globals["one_result_inner"] = inner.ToValue();
            LuaFunction function = engine
                .Compile(
                    "return function(x) local value = one_result_inner(x) return value end",
                    "perf_one_result"
                )
                .Run()
                .AsFunction();
            LuaValue argument = LuaValue.FromInteger(41);
            if (WarmupScenarios)
            {
                _ = function.Call(argument);
            }

            long total = 0;
            Stopwatch stopwatch = Stopwatch.StartNew();
            for (int i = 0; i < iterations; i++)
            {
                long value = function.Call(argument).AsInteger();
                if (value != 42L)
                {
                    throw new InvalidOperationException(
                        "OneResultCall returned an unexpected value."
                    );
                }

                total += value;
            }

            stopwatch.Stop();
            return CreateResult("OneResultCall", iterations, total, stopwatch);
        }

        private static ScenarioResult RunCoroutineResume(int iterations)
        {
            using LuaEngine engine = CreateEngine();
            LuaFunction body = engine
                .Compile(
                    """
                    return function()
                        while true do
                            coroutine.yield(1)
                        end
                    end
                    """,
                    "perf_coroutine_body"
                )
                .Run()
                .AsFunction();
            LuaCoroutine coroutine = engine.CreateCoroutine(body);
            long first = coroutine.Resume().AsInteger();
            if (first != 1L)
            {
                throw new InvalidOperationException(
                    "CoroutineResume warmup returned an unexpected value."
                );
            }

            long total = 0;
            Stopwatch stopwatch = Stopwatch.StartNew();
            for (int i = 0; i < iterations; i++)
            {
                long value = coroutine.Resume().AsInteger();
                if (value != 1L)
                {
                    throw new InvalidOperationException(
                        "CoroutineResume returned an unexpected value."
                    );
                }

                total += value;
            }

            stopwatch.Stop();
            return CreateResult("CoroutineResume", iterations, total, stopwatch);
        }

        private static ScenarioResult RunTableGetSet(int iterations)
        {
            using LuaEngine engine = CreateEngine();
            LuaFunction function = engine
                .Compile(
                    """
                    return function(t, n)
                        local total = 0
                        for i = 1, n do
                            local value = t[i]
                            t[i] = value + 1
                            total = total + value
                        end
                        return total
                    end
                    """,
                    "perf_table_get_set"
                )
                .Run()
                .AsFunction();
            LuaTable table = CreateTable(engine);
            LuaValue tableValue = table.ToValue();
            LuaValue countValue = LuaValue.FromInteger(TableEntries);
            if (WarmupScenarios)
            {
                _ = function.Call(tableValue, countValue);
                table = CreateTable(engine);
                tableValue = table.ToValue();
            }

            long total = 0;
            Stopwatch stopwatch = Stopwatch.StartNew();
            for (int i = 0; i < iterations; i++)
            {
                long value = function.Call(tableValue, countValue).AsInteger();
                total += value;
            }

            stopwatch.Stop();

            long expectedTotal =
                (long)iterations * ((long)TableEntries * (TableEntries + 1) / 2)
                + (long)TableEntries * ((long)iterations * (iterations - 1) / 2);
            if (total != expectedTotal)
            {
                throw new InvalidOperationException("TableGetSet returned an unexpected total.");
            }

            return CreateResult("TableGetSet", iterations, total, stopwatch);
        }

        private static LuaTable CreateTable(LuaEngine engine)
        {
            LuaTable table = engine.CreateTable(TableEntries, 0);
            for (int i = 1; i <= TableEntries; i++)
            {
                table.Set(i, LuaValue.FromInteger(i));
            }

            return table;
        }

        private static ScenarioResult CreateResult(
            string scenario,
            int iterations,
            long total,
            Stopwatch stopwatch
        )
        {
            return new ScenarioResult
            {
                Scenario = scenario,
                Iterations = iterations,
                Result = total,
                ElapsedMilliseconds = Math.Round(stopwatch.Elapsed.TotalMilliseconds, 3),
            };
        }

        /// <summary>
        /// Serialized result of one deterministic scenario run.
        /// </summary>
        internal sealed class ScenarioResult
        {
            /// <summary>
            /// Gets or sets the scenario name.
            /// </summary>
            public string Scenario { get; set; }

            /// <summary>
            /// Gets or sets the outer iteration count.
            /// </summary>
            public int Iterations { get; set; }

            /// <summary>
            /// Gets or sets the accumulated deterministic result value.
            /// </summary>
            public long Result { get; set; }

            /// <summary>
            /// Gets or sets the elapsed wall time; stripped before A/B output comparison.
            /// </summary>
            public double ElapsedMilliseconds { get; set; }
        }
    }
}
