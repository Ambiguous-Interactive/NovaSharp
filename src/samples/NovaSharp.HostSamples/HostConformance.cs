namespace NovaSharp.HostSamples
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using System.IO;
    using System.Text;
    using NovaSharp;

    internal sealed class HostConformanceCheck
    {
        public HostConformanceCheck(string name, bool passed, string detail)
        {
            Name = name;
            Passed = passed;
            Detail = detail;
        }

        public string Name { get; }

        public bool Passed { get; }

        public string Detail { get; }
    }

    internal sealed class HostConformanceReport
    {
        public HostConformanceReport(IReadOnlyList<HostConformanceCheck> checks)
        {
            Checks = checks;
        }

        public IReadOnlyList<HostConformanceCheck> Checks { get; }

        public bool Passed
        {
            get
            {
                for (int index = 0; index < Checks.Count; index++)
                {
                    if (!Checks[index].Passed)
                    {
                        return false;
                    }
                }

                return true;
            }
        }
    }

    internal static class HostConformance
    {
        private static readonly LuaVersion[] Versions =
        {
            LuaVersion.Lua51,
            LuaVersion.Lua52,
            LuaVersion.Lua53,
            LuaVersion.Lua54,
            LuaVersion.Lua55,
        };

        public static HostConformanceReport RunAll()
        {
            List<HostConformanceCheck> checks = new List<HostConformanceCheck>
            {
                RunForAllVersions("engine.execute", CheckEngineExecute),
                RunForAllVersions("host.callback", CheckHostCallback),
                RunForAllVersions("lua.call", CheckLuaCall),
                RunForAllVersions("sandbox.isolation", CheckSandboxIsolation),
                RunForAllVersions("chunk.roundtrip", CheckChunkRoundtrip),
                RunForAllVersions("error.translation", CheckErrorTranslation),
                RunForAllVersions("coroutine.yield", CheckCoroutineYield),
                RunForAllVersions("stdio.capture", CheckStdIoCapture),
            };
            return new HostConformanceReport(checks);
        }

        [SuppressMessage(
            "Design",
            "CA1031:Do not catch general exception types",
            Justification = "A host conformance scenario must record any failure with its Lua version and continue reporting other scenarios."
        )]
        private static HostConformanceCheck RunForAllVersions(
            string scenario,
            Func<LuaVersion, string> check
        )
        {
            for (int index = 0; index < Versions.Length; index++)
            {
                LuaVersion version = Versions[index];
                string failure;
                try
                {
                    failure = check(version);
                }
                catch (Exception exception)
                {
                    failure = string.Concat(exception.GetType().Name, ": ", exception.Message);
                }

                if (failure != null)
                {
                    return new HostConformanceCheck(
                        scenario,
                        false,
                        string.Concat(version.ToString(), ": ", failure)
                    );
                }
            }

            return new HostConformanceCheck(scenario, true, "lua=5.1..5.5");
        }

        private static LuaEngine CreateEngine(LuaVersion version)
        {
            return LuaEngine.Create(new LuaEngineOptions { Version = version });
        }

        private static string CheckEngineExecute(LuaVersion version)
        {
            using LuaEngine lua = CreateEngine(version);
            LuaValue result = lua.Run("return 40 + 2", "host-conformance-execute");
            return result.AsInteger() == 42
                ? null
                : string.Concat("expected 42, got ", result.ToString());
        }

        private static string CheckHostCallback(LuaVersion version)
        {
            using LuaEngine lua = CreateEngine(version);
            bool sameEngine = false;
            lua.Globals.Set(
                "host_add",
                lua.CreateCallback(
                    (context, args) =>
                    {
                        sameEngine = ReferenceEquals(context.Engine, lua);
                        return LuaValue.FromInteger(args[0].AsInteger() + args[1].AsInteger());
                    },
                    "host_add"
                )
            );
            LuaValue result = lua.Run("return host_add(20, 22)", "host-conformance-callback");
            if (!sameEngine)
            {
                return "callback received a different engine";
            }

            return result.AsInteger() == 42
                ? null
                : string.Concat("expected 42, got ", result.ToString());
        }

        private static string CheckLuaCall(LuaVersion version)
        {
            using LuaEngine lua = CreateEngine(version);
            LuaFunction add = lua.Run("return function(a, b) return a + b end").AsFunction();
            LuaValue result = lua.Call(add, LuaValue.FromInteger(19), LuaValue.FromInteger(23));
            return result.AsInteger() == 42
                ? null
                : string.Concat("expected 42, got ", result.ToString());
        }

        private static string CheckSandboxIsolation(LuaVersion version)
        {
            LuaEngineOptions options = LuaEngineOptions.HardSandbox;
            options.Version = version;
            using LuaEngine lua = LuaEngine.Create(options);
            lua.Globals["host_name"] = "NovaSharp";
            LuaValue result = lua.Run(
                "return type(io) == 'nil' and type(load) == 'nil' and host_name == 'NovaSharp'",
                "host-conformance-sandbox"
            );
            return result.AsBoolean() ? null : "hard sandbox exposed io/load or lost host globals";
        }

        private static string CheckChunkRoundtrip(LuaVersion version)
        {
            byte[] bytes;
            using (LuaEngine compiler = CreateEngine(version))
            {
                LuaChunk compiled = compiler.Compile("return 40 + 2", "host-conformance-chunk");
                using MemoryStream stream = new MemoryStream();
                compiled.Dump(stream);
                bytes = stream.ToArray();
            }

            using LuaEngine loader = CreateEngine(version);
            LuaChunk loaded = loader.Load(bytes, "host-conformance-chunk");
            LuaValue result = loaded.Run();
            return result.AsInteger() == 42
                ? null
                : string.Concat("expected 42, got ", result.ToString());
        }

        private static string CheckErrorTranslation(LuaVersion version)
        {
            using LuaEngine lua = CreateEngine(version);
            string message;
            try
            {
                lua.Run("error('conformance boom')", "host-conformance-error");
                return "expected LuaRuntimeException";
            }
            catch (LuaRuntimeException exception)
            {
                message = exception.Message;
            }

            return message.Contains("conformance boom", StringComparison.Ordinal)
                ? null
                : string.Concat("message did not contain payload: ", message);
        }

        private static string CheckCoroutineYield(LuaVersion version)
        {
            using LuaEngine lua = CreateEngine(version);
            LuaValue result = lua.Run(
                "local step = coroutine.wrap(function() local value = coroutine.yield(7); return value + 2 end); return step() + step(9)",
                "host-conformance-coroutine"
            );
            return result.AsInteger() == 18
                ? null
                : string.Concat("expected 18, got ", result.ToString());
        }

        private static string CheckStdIoCapture(LuaVersion version)
        {
            string text;
            using (MemoryStream output = new MemoryStream())
            {
                LuaEngineOptions options = new LuaEngineOptions
                {
                    Version = version,
                    StandardOutput = output,
                };
                using (LuaEngine lua = LuaEngine.Create(options))
                {
                    lua.Run("print('host-stdio'); io.write(':ok')", "host-conformance-stdio");
                }

                text = Encoding.UTF8.GetString(output.ToArray());
            }

            string normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal);
            return normalized == "host-stdio\n:ok"
                ? null
                : string.Concat(
                    "unexpected output: ",
                    text.Replace("\r", "\\r", StringComparison.Ordinal)
                        .Replace("\n", "\\n", StringComparison.Ordinal)
                );
        }
    }
}
