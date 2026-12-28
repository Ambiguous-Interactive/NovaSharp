namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Smoke
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Reflection;
    using System.Threading.Tasks;
    using System.Xml.Linq;
    using global::TUnit.Assertions;
    using WallstopStudios.NovaSharp.Interop.Generator;
    using WallstopStudios.NovaSharp.Interpreter;

    /// <summary>
    /// Guards the Unity-facing runtime dependency budget and the interop generator's Roslyn
    /// version.
    /// </summary>
    /// <remarks>
    /// Every assembly the interpreter references ships inside the UPM package, so an unused or
    /// heavyweight reference silently grows the Unity payload and can collide with assemblies
    /// the host project already provides. The runtime is expected to reference only the BCL
    /// facade, its own infrastructure assembly, ZString, and the Unsafe helper that already ships
    /// with ZString in the UPM payload.
    /// </remarks>
    internal sealed class RuntimeDependencySurfaceTUnitTests
    {
        private static readonly HashSet<string> AllowedReferences = new(StringComparer.Ordinal)
        {
            "netstandard",
            "System.Runtime.CompilerServices.Unsafe",
            "WallstopStudios.NovaSharp.Interpreter.Infrastructure",
            "ZString",
        };

        // Unity loads only analyzers built against the Roslyn its compiler ships. Unity 6
        // requires Microsoft.CodeAnalysis 4.3 (assembly version 4.3.0.0); a newer reference
        // makes the UPM package's generator fail to load (CS8032) and generate nothing.
        private static readonly Version UnityRoslynVersion = new(4, 3, 0, 0);

        // The assembly versions Microsoft.CodeAnalysis 4.3 itself references, which Unity 6's
        // compiler therefore ships; the generator must not need newer ones.
        private static readonly Dictionary<string, Version> UnityRoslynDependencyVersions = new(
            StringComparer.Ordinal
        )
        {
            ["System.Collections.Immutable"] = new Version(6, 0, 0, 0),
            ["System.Reflection.Metadata"] = new Version(5, 0, 0, 0),
        };

        private static readonly HashSet<string> AllowedPackageReferences = new(
            StringComparer.Ordinal
        )
        {
            "System.Runtime.CompilerServices.Unsafe",
            "ZString",
        };

        // Analyzer packages never contribute runtime assemblies, even when they use
        // PrivateAssets="All". Keep this as an explicit name allow-list: PrivateAssets
        // alone does not prove a package is analyzer-only.
        private static readonly HashSet<string> AllowedAnalyzerPackages = new(
            StringComparer.Ordinal
        )
        {
            "Microsoft.CodeAnalysis.PublicApiAnalyzers",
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

        [global::TUnit.Core.Test]
        public async Task InterpreterProjectDeclaresOnlySupportedRuntimePackages()
        {
            string projectPath = FindInterpreterProjectPath();
            XDocument project = XDocument.Load(projectPath);
            List<string> unexpected = new();

            foreach (XElement element in project.Descendants())
            {
                if (
                    !string.Equals(
                        element.Name.LocalName,
                        "PackageReference",
                        StringComparison.Ordinal
                    )
                )
                {
                    continue;
                }

                string include = (string)element.Attribute("Include");
                if (string.IsNullOrEmpty(include))
                {
                    continue;
                }

                if (
                    !AllowedPackageReferences.Contains(include)
                    && !AllowedAnalyzerPackages.Contains(include)
                )
                {
                    unexpected.Add(include);
                }
            }

            unexpected.Sort(StringComparer.Ordinal);

            await Assert.That(unexpected.Count).IsEqualTo(0).ConfigureAwait(false);
            await Assert
                .That(string.Join(", ", unexpected))
                .IsEqualTo(string.Empty)
                .ConfigureAwait(false);
        }

        [global::TUnit.Core.Test]
        public async Task InteropGeneratorReferencesUnityRoslyn()
        {
            List<string> tooNew = new();
            int roslynReferences = 0;

            foreach (
                AssemblyName reference in typeof(LuaInteropSourceGenerator).Assembly.GetReferencedAssemblies()
            )
            {
                string name = reference.Name;
                Version dependencyVersion;
                if (
                    name != null
                    && UnityRoslynDependencyVersions.TryGetValue(name, out dependencyVersion)
                )
                {
                    if (reference.Version > dependencyVersion)
                    {
                        tooNew.Add(name + " " + reference.Version);
                    }

                    continue;
                }

                if (
                    name == null
                    || !name.StartsWith("Microsoft.CodeAnalysis", StringComparison.Ordinal)
                )
                {
                    continue;
                }

                roslynReferences++;
                if (reference.Version > UnityRoslynVersion)
                {
                    tooNew.Add(name + " " + reference.Version);
                }
            }

            await Assert.That(roslynReferences).IsGreaterThan(0).ConfigureAwait(false);
            await Assert
                .That(string.Join(", ", tooNew))
                .IsEqualTo(string.Empty)
                .ConfigureAwait(false);
        }

        private static string FindInterpreterProjectPath()
        {
            DirectoryInfo directory = new(AppContext.BaseDirectory);
            while (directory != null)
            {
                string candidate = Path.Combine(
                    directory.FullName,
                    "src",
                    "runtime",
                    "WallstopStudios.NovaSharp.Interpreter",
                    "WallstopStudios.NovaSharp.Interpreter.csproj"
                );
                if (File.Exists(candidate))
                {
                    return candidate;
                }

                directory = directory.Parent;
            }

            throw new InvalidOperationException(
                "Could not locate WallstopStudios.NovaSharp.Interpreter.csproj from "
                    + AppContext.BaseDirectory
            );
        }
    }
}
