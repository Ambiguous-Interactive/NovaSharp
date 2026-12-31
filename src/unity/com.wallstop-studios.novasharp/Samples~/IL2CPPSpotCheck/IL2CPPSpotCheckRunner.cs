namespace WallstopStudios.NovaSharp.Unity.Samples
{
    using System;
    using System.Globalization;
    using System.IO;
    using System.Text;
    using global::NovaSharp;
    using global::NovaSharp.HostSamples;
    using UnityEngine;
    using Stopwatch = System.Diagnostics.Stopwatch;

    /// <summary>
    /// Runs a minimal NovaSharp workload intended for IL2CPP player smoke checks.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class IL2CPPSpotCheckRunner : MonoBehaviour
    {
        private const string PassPrefix = "NOVASHARP_IL2CPP_SPOTCHECK PASS";
        private const string FailPrefix = "NOVASHARP_IL2CPP_SPOTCHECK FAIL";

        private const string BenchmarkScript =
            @"
local tableValue = {}
local counter = 0

function nova_tick()
    counter = counter + 1
    return counter
end

function nova_table()
    local key = (counter % 64) + 1
    tableValue[key] = (tableValue[key] or 0) + 1
    return tableValue[key]
end

function nova_callback()
    return host_add(counter, 7)
end
";

        [SerializeField]
        private bool _runOnStart = true;

        [SerializeField]
        private int _warmupCount = 256;

        [SerializeField]
        private int _iterationCount = 5000;

        [SerializeField]
        private bool _runClrCallbackCheck = true;

        private LuaEngine _lua;
        private LuaFunction _tickFunction;
        private LuaFunction _tableFunction;
        private LuaFunction _callbackFunction;
        private MemoryStream _standardOutput;

        private void Start()
        {
            if (_runOnStart)
            {
                RunSpotCheck();
            }
        }

        /// <summary>
        /// Executes the spot check and logs one machine-readable pass or fail line.
        /// </summary>
        [ContextMenu("Run NovaSharp IL2CPP Spot Check")]
        public void RunSpotCheck()
        {
            try
            {
                string conformance = RunHostConformanceChecks();
                EnsureScript();

                int warmups = Math.Max(0, _warmupCount);
                for (int i = 0; i < warmups; i++)
                {
                    RunOneIteration();
                }

                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();

                long managedBytesBefore = GC.GetTotalMemory(false);
                int iterations = Math.Max(1, _iterationCount);
                double checksum = 0;
                Stopwatch stopwatch = Stopwatch.StartNew();
                for (int i = 0; i < iterations; i++)
                {
                    checksum += RunOneIteration();
                }
                stopwatch.Stop();
                long managedBytesAfter = GC.GetTotalMemory(false);
#if UNITY_6000_0_OR_NEWER
                string generated = RunGeneratedInteropCheck()
                    .ToString(CultureInfo.InvariantCulture);
#else
                // The package's [LuaObject] source generator needs Unity 6 (Roslyn 4.3).
                const string generated = "unsupported";
#endif

                int callsPerIteration = _runClrCallbackCheck ? 3 : 2;
                long callCount = (long)iterations * callsPerIteration;
                double nanosecondsPerCall =
                    stopwatch.Elapsed.TotalMilliseconds * 1000000.0 / callCount;

                Debug.Log(
                    string.Concat(
                        PassPrefix,
                        " iterations=",
                        iterations.ToString(CultureInfo.InvariantCulture),
                        " calls=",
                        callCount.ToString(CultureInfo.InvariantCulture),
                        " elapsedMs=",
                        stopwatch.Elapsed.TotalMilliseconds.ToString(
                            "F3",
                            CultureInfo.InvariantCulture
                        ),
                        " nsPerCall=",
                        nanosecondsPerCall.ToString("F1", CultureInfo.InvariantCulture),
                        " managedBytesDelta=",
                        (managedBytesAfter - managedBytesBefore).ToString(
                            CultureInfo.InvariantCulture
                        ),
                        " checksum=",
                        checksum.ToString("F0", CultureInfo.InvariantCulture),
                        " generated=",
                        generated,
                        " conformance=",
                        conformance,
                        " stdio=ok"
                    )
                );
            }
            catch (Exception ex)
            {
                Debug.Log(FormatFailure(ex));
            }
        }

        private static string RunHostConformanceChecks()
        {
            HostConformanceReport report = HostConformance.RunAll();
            if (!report.Passed)
            {
                string failures = string.Empty;
                for (int index = 0; index < report.Checks.Count; index++)
                {
                    HostConformanceCheck check = report.Checks[index];
                    if (check.Passed)
                    {
                        continue;
                    }

                    failures = string.Concat(
                        failures,
                        failures.Length == 0 ? string.Empty : "; ",
                        check.Name,
                        ": ",
                        check.Detail
                    );
                }

                throw new InvalidOperationException(
                    string.Concat("Host conformance failed: ", failures)
                );
            }

            string count = report.Checks.Count.ToString(CultureInfo.InvariantCulture);
            return string.Concat(count, "/", count);
        }

        private static string FormatFailure(Exception exception)
        {
            string exceptionType = exception.GetType().FullName ?? exception.GetType().Name;
            string message = ToSingleLogLine(exception.Message);
            if (string.IsNullOrEmpty(message))
            {
                message = "<no-message>";
            }

            return string.Concat(FailPrefix, " errorType=", exceptionType, " message=", message);
        }

        private static string ToSingleLogLine(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return value.Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        private void EnsureScript()
        {
            if (_lua != null)
            {
                return;
            }

            _standardOutput = new MemoryStream();
            LuaEngine lua = LuaEngine.Create(
                new LuaEngineOptions { StandardOutput = _standardOutput }
            );
            lua.Globals.Set("host_add", lua.CreateCallback(HostAdd, "host_add"));
            lua.Run(BenchmarkScript, "NovaSharpIL2CPPSpotCheck");
            RunStdIoCheck(lua);

            LuaFunction tickFunction = lua.Globals.Get("nova_tick").AsFunction();
            LuaFunction tableFunction = lua.Globals.Get("nova_table").AsFunction();
            LuaFunction callbackFunction = lua.Globals.Get("nova_callback").AsFunction();

            _tickFunction = tickFunction;
            _tableFunction = tableFunction;
            _callbackFunction = callbackFunction;
            _lua = lua;
        }

#if UNITY_6000_0_OR_NEWER
        /// <summary>
        /// Binds a <c>[LuaObject]</c> type, which the package's source generator implements,
        /// and calls it with Lua method syntax.
        /// </summary>
        private long RunGeneratedInteropCheck()
        {
            SpotCheckCounter counter = new SpotCheckCounter();
            _lua.Globals.Set("spot_counter", _lua.CreateObject(counter));
            LuaValue result = _lua.Run(
                "spot_counter:add(40); return spot_counter:add(2) + spot_counter.total",
                "NovaSharpIL2CPPGeneratedInterop"
            );
            if (result.AsInteger() != 84 || counter.Total != 42)
            {
                throw new InvalidOperationException(
                    string.Concat(
                        "Generated interop returned ",
                        result.ToString(),
                        " with total ",
                        counter.Total.ToString(CultureInfo.InvariantCulture)
                    )
                );
            }

            return counter.Total;
        }
#endif

        /// <summary>
        /// Verifies the limited-platform stdio-only io table against the host-supplied
        /// standard output stream. File-system entry points must stay absent.
        /// </summary>
        private void RunStdIoCheck(LuaEngine lua)
        {
            LuaValue result = lua.Run(
                "assert(io.open == nil and io.popen == nil and io.tmpfile == nil)\n"
                    + "assert(not pcall(io.input, 'path'))\n"
                    + "assert(io.type(io.stdout) == 'file' and io.type(io.stderr) == 'file')\n"
                    + "io.write('spotcheck')\n"
                    + "io.flush()\n"
                    + "return true",
                "NovaSharpIL2CPPStdIo"
            );
            string text = Encoding.UTF8.GetString(_standardOutput.ToArray());
            if (!result.AsBoolean() || text != "spotcheck")
            {
                throw new InvalidOperationException(
                    string.Concat(
                        "Stdio check returned '",
                        result.ToString(),
                        "' and wrote '",
                        text,
                        "'"
                    )
                );
            }
        }

        private double RunOneIteration()
        {
            LuaValue tickResult = _tickFunction.Call();
            LuaValue tableResult = _tableFunction.Call();
            if (!_runClrCallbackCheck)
            {
                return tickResult.AsNumber() + tableResult.AsNumber();
            }

            LuaValue callbackResult = _callbackFunction.Call();
            return tickResult.AsNumber() + tableResult.AsNumber() + callbackResult.AsNumber();
        }

        private static LuaValue HostAdd(LuaContext context, ReadOnlySpan<LuaValue> args)
        {
            long left = args[0].AsInteger();
            long right = args[1].AsInteger();
            return LuaValue.FromInteger(left + right);
        }

        private void OnDestroy()
        {
            _lua?.Dispose();
            _standardOutput?.Dispose();
        }
    }
}
