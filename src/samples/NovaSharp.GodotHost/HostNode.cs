namespace NovaSharp.GodotHost
{
    using System;
    using System.Diagnostics.CodeAnalysis;
    using System.Globalization;
    using global::NovaSharp;
    using Godot;
    using NovaSharp.HostSamples;

    [GlobalClass]
    public partial class HostNode : Node
    {
        private const string PassPrefix = "NOVASHARP_GODOT_HOST PASS";
        private const string FailPrefix = "NOVASHARP_GODOT_HOST FAIL";

        [SuppressMessage(
            "Design",
            "CA1031:Do not catch general exception types",
            Justification = "The sample host must log every scenario or Godot failure as one machine-readable line."
        )]
        public override void _Ready()
        {
            int exitCode;
            try
            {
                HostConformanceReport report = HostConformance.RunAll();
                for (int index = 0; index < report.Checks.Count; index++)
                {
                    HostConformanceCheck check = report.Checks[index];
                    if (!check.Passed)
                    {
                        GD.PushError(
                            string.Concat(
                                "NovaSharp host conformance failed: ",
                                check.Name,
                                " (",
                                check.Detail,
                                ")"
                            )
                        );
                    }
                    else
                    {
                        GD.Print(string.Concat("NOVASHARP_GODOT_HOST CHECK ", check.Name, " PASS"));
                    }
                }

                if (!report.Passed)
                {
                    GD.Print(FailPrefix);
                    exitCode = 1;
                }
                else
                {
                    int generated = RunGeneratedInterop();
                    if (generated != 84)
                    {
                        GD.Print(
                            string.Concat(
                                FailPrefix,
                                " generated=",
                                generated.ToString(CultureInfo.InvariantCulture)
                            )
                        );
                        exitCode = 2;
                    }
                    else
                    {
                        GD.Print(
                            string.Concat(
                                PassPrefix,
                                " checks=",
                                report.Checks.Count.ToString(CultureInfo.InvariantCulture),
                                " generated=",
                                generated.ToString(CultureInfo.InvariantCulture)
                            )
                        );
                        exitCode = 0;
                    }
                }
            }
            catch (Exception exception)
            {
                GD.PushError(exception.ToString());
                GD.Print(FailPrefix);
                exitCode = 3;
            }

            if (!OS.HasFeature("editor") || DisplayServer.GetName() == "headless")
            {
                GetTree().Quit(exitCode);
            }
        }

        private static int RunGeneratedInterop()
        {
            HostCounter counter = new HostCounter();
            using LuaEngine lua = LuaEngine.Create();
            lua.Globals.Set("host_counter", lua.CreateObject(counter));
            LuaValue result = lua.Run(
                "host_counter:add(40); return host_counter:add(2) + host_counter.value",
                "NovaSharpGodotGeneratedInterop"
            );
            return result.AsInteger() == 84 && counter.Value == 42 ? 84 : -1;
        }
    }

    [LuaObject("host_counter")]
    public sealed partial class HostCounter
    {
        [LuaMember("value")]
        public int Value { get; set; }

        [LuaMember("add")]
        public int Add(int amount)
        {
            Value += amount;
            return Value;
        }
    }
}
