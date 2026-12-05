namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Smoke
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using System.Threading.Tasks;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interpreter;

    /// <summary>
    /// Guards the Unity-facing runtime dependency budget.
    /// </summary>
    /// <remarks>
    /// Every assembly the interpreter references ships inside the UPM package, so an unused or
    /// heavyweight reference silently grows the Unity payload and can collide with assemblies
    /// the host project already provides. The runtime is expected to reference only the BCL
    /// facade, its own infrastructure assembly, and ZString.
    /// </remarks>
    public sealed class RuntimeDependencySurfaceTUnitTests
    {
        private static readonly HashSet<string> AllowedReferences = new(StringComparer.Ordinal)
        {
            "netstandard",
            "WallstopStudios.NovaSharp.Interpreter.Infrastructure",
            "ZString",
        };

        [global::TUnit.Core.Test]
        public async Task InterpreterReferencesOnlyTheSupportedRuntimeAssemblies()
        {
            List<string> unexpected = new();

            foreach (AssemblyName reference in typeof(Script).Assembly.GetReferencedAssemblies())
            {
                string name = reference.Name;
                if (name != null && !AllowedReferences.Contains(name))
                {
                    unexpected.Add(name);
                }
            }

            unexpected.Sort(StringComparer.Ordinal);

            await Assert.That(unexpected.Count).IsEqualTo(0).ConfigureAwait(false);
            await Assert
                .That(string.Join(", ", unexpected))
                .IsEqualTo(string.Empty)
                .ConfigureAwait(false);
        }
    }
}
