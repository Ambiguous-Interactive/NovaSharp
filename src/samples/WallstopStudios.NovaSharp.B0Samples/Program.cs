namespace WallstopStudios.NovaSharp.B0Samples
{
    using System;
    using global::NovaSharp.HostSamples;

    internal static class Program
    {
        public static int Main()
        {
            HelloWorldResult hello = HelloWorldSample.Run();
            double elapsed = PerFrameCallSample.Run(frameCount: 120, deltaTime: 1.0 / 60.0);
            SandboxedHostResult sandbox = SandboxedHostSample.Run();
            GeneratedInteropResult generated = GeneratedInteropSample.Run();
            HostConformanceReport conformance = HostConformance.RunAll();

            Console.WriteLine(
                FormattableString.Invariant($"hello: {hello.PrintedLine}; answer={hello.Answer}")
            );
            Console.WriteLine(FormattableString.Invariant($"per-frame: elapsed={elapsed:0.000}"));
            Console.WriteLine(
                FormattableString.Invariant(
                    $"sandbox: host={sandbox.HostName}; io={sandbox.IoKind}; load={sandbox.LoadKind}"
                )
            );
            Console.WriteLine(
                FormattableString.Invariant(
                    $"generated: name={generated.Name}; remaining={generated.Remaining}; healed={generated.Healed}; health={generated.Health}; described={generated.Described}; callback={generated.CallbackHealth}"
                )
            );
            for (int index = 0; index < conformance.Checks.Count; index++)
            {
                HostConformanceCheck check = conformance.Checks[index];
                Console.WriteLine(
                    FormattableString.Invariant(
                        $"conformance: {check.Name}; passed={check.Passed}; detail={check.Detail}"
                    )
                );
            }

            if (hello.Answer != 42 || hello.PrintedLine.Length == 0)
            {
                return 1;
            }

            if (elapsed <= 0)
            {
                return 2;
            }

            if (sandbox.IoKind != "nil" || sandbox.LoadKind != "nil")
            {
                return 3;
            }

            if (
                generated.Name != "champion"
                || generated.Remaining != 75
                || generated.Healed != 85
                || generated.Health != 85
                || generated.Described != "champion at 85"
                || generated.CallbackHealth != 85
            )
            {
                return 4;
            }

            return conformance.Passed ? 0 : 5;
        }
    }
}
