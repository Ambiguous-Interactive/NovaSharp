namespace WallstopStudios.NovaSharp.Interpreter.Tests.TUnit.Units.Analyzers
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Globalization;
    using System.IO;
    using System.Threading.Tasks;
    using global::TUnit.Core;
    using Microsoft.CodeAnalysis;
    using Microsoft.CodeAnalysis.CSharp;
    using Microsoft.CodeAnalysis.Diagnostics;
    using WallstopStudios.NovaSharp.Analyzers;

    internal sealed class HotPathAllocationAnalyzerTUnitTests
    {
        private const string HotPath =
            "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/VM/Processor/Fixture.cs";
        private const string CallbackPath =
            "src/runtime/WallstopStudios.NovaSharp.Interpreter/DataTypes/CallbackFunction.cs";
        private const string ExecutionContextPath =
            "src/runtime/WallstopStudios.NovaSharp.Interpreter/Execution/ScriptExecutionContext.cs";
        private const string ColdPath =
            "src/tests/WallstopStudios.NovaSharp.Interpreter.Tests/Fixture.cs";

        [Test]
        public async Task ReportsLuaValueArrayAllocationInHotPath()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
namespace Fixtures
{
    internal static class Allocations
    {
        public static NovaSharp.LuaValue[] Create(int count)
        {
            return new NovaSharp.LuaValue[count];
        }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "A LuaValue array")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task ReportsTargetTypedLuaValueArrayInitializerInHotPath()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
namespace Fixtures
{
    internal static class Allocations
    {
        public static NovaSharp.LuaValue[] Create()
        {
            NovaSharp.LuaValue[] values = { NovaSharp.LuaValue.Nil, NovaSharp.LuaValue.Nil };
            return values;
        }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "A LuaValue array")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task ReportsImplicitLuaValueArrayCreationInHotPath()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
namespace Fixtures
{
    internal static class Allocations
    {
        public static NovaSharp.LuaValue[] Create()
        {
            return new[] { NovaSharp.LuaValue.Nil };
        }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "A LuaValue array")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task ReportsLuaValueArrayCollectionExpressionInHotPath()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
namespace Fixtures
{
    internal static class Allocations
    {
        public static NovaSharp.LuaValue[] Create()
        {
            return [NovaSharp.LuaValue.Nil];
        }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "A LuaValue array")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task ReportsLuaValueListCollectionExpressionInHotPath()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System.Collections.Generic;

namespace Fixtures
{
    internal static class Allocations
    {
        public static List<NovaSharp.LuaValue> Create()
        {
            return [NovaSharp.LuaValue.Nil];
        }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "A List<LuaValue>")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task ReportsEmptyLuaValueArrayInitializerInHotPath()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
namespace Fixtures
{
    internal static class Allocations
    {
        public static NovaSharp.LuaValue[] Create()
        {
            NovaSharp.LuaValue[] values = { };
            return values;
        }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "A LuaValue array")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task ReportsLuaValueSpanCollectionExpressionInHotPath()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System;

namespace Fixtures
{
    internal static class Allocations
    {
        public static void Create()
        {
            ReadOnlySpan<NovaSharp.LuaValue> values = [NovaSharp.LuaValue.Nil];
            Consume(values);
        }

        private static void Consume(ReadOnlySpan<NovaSharp.LuaValue> values) { }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "A LuaValue array")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task IgnoresEmptyLuaValueSpanCollectionExpression()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System;

namespace Fixtures
{
    internal static class Allocations
    {
        public static void Create()
        {
            ReadOnlySpan<NovaSharp.LuaValue> values = [];
            Consume(values);
        }

        private static void Consume(ReadOnlySpan<NovaSharp.LuaValue> values) { }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task IgnoresEmptyLuaValueArrayCollectionExpression()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
namespace Fixtures
{
    internal static class Allocations
    {
        public static NovaSharp.LuaValue[] Create()
        {
            return [];
        }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task ReportsLuaValueListInterfaceCollectionExpressionInHotPath()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System.Collections.Generic;

namespace Fixtures
{
    internal static class Allocations
    {
        public static IList<NovaSharp.LuaValue> Create()
        {
            return [NovaSharp.LuaValue.Nil];
        }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "A List<LuaValue>")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task ReportsEmptyLuaValueMutableInterfaceCollectionExpressionInHotPath()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System.Collections.Generic;

namespace Fixtures
{
    internal static class Allocations
    {
        public static ICollection<NovaSharp.LuaValue> Create()
        {
            return [];
        }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "A List<LuaValue>")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task IgnoresEmptyLuaValueReadOnlyInterfaceCollectionExpression()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System.Collections.Generic;

namespace Fixtures
{
    internal static class Allocations
    {
        public static IEnumerable<NovaSharp.LuaValue> Create()
        {
            return [];
        }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task ReportsNonEmptyLuaValueReadOnlyInterfaceCollectionExpression()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System.Collections.Generic;

namespace Fixtures
{
    internal static class Allocations
    {
        public static IEnumerable<NovaSharp.LuaValue> Create()
        {
            return [NovaSharp.LuaValue.Nil];
        }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "A LuaValue array")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task IgnoresEmptyParamsArrayExpansion()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
namespace Fixtures
{
    internal static class Allocations
    {
        private static void Consume(params NovaSharp.LuaValue[] values) { }

        public static void Call()
        {
            Consume();
        }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task ReportsNonEmptyParamsArrayExpansion()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
namespace Fixtures
{
    internal static class Allocations
    {
        private static void Consume(params NovaSharp.LuaValue[] values) { }

        public static void Call()
        {
            Consume(NovaSharp.LuaValue.Nil);
        }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "A LuaValue array")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task ReportsLuaValueListAllocationInHotPath()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System.Collections.Generic;

namespace Fixtures
{
    internal static class Allocations
    {
        public static List<NovaSharp.LuaValue> Create(int capacity)
        {
            return new List<NovaSharp.LuaValue>(capacity);
        }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "A List<LuaValue>")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task ReportsHeapAllocatedScriptExecutionContextInHotPath()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
namespace Fixtures
{
    internal static class Allocations
    {
        public static object Create()
        {
            return new WallstopStudios.NovaSharp.Interpreter.Execution.ScriptExecutionContext();
        }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "A ScriptExecutionContext")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task IgnoresValueTypeScriptExecutionContextInHotPath()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
namespace Fixtures
{
    internal static class Allocations
    {
        public static void Create()
        {
            WallstopStudios.NovaSharp.Interpreter.Execution.ScriptExecutionContext context = new();
        }
    }
}
",
                    HotPath,
                    executionContextIsClass: false
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task ReportsBoxedValueTypeScriptExecutionContextInHotPath()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
namespace Fixtures
{
    internal static class Allocations
    {
        public static object Create()
        {
            return new WallstopStudios.NovaSharp.Interpreter.Execution.ScriptExecutionContext();
        }
    }
}
",
                    HotPath,
                    executionContextIsClass: false
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "A boxed ScriptExecutionContext")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task ReportsBoxedExistingScriptExecutionContextValueInHotPath()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
namespace Fixtures
{
    internal static class Allocations
    {
        public static object Create(
            WallstopStudios.NovaSharp.Interpreter.Execution.ScriptExecutionContext context)
        {
            return context;
        }
    }
}
",
                    HotPath,
                    executionContextIsClass: false
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "A boxed ScriptExecutionContext")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task ReportsBoxedNullableScriptExecutionContextValueInHotPath()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
namespace Fixtures
{
    internal static class Allocations
    {
        public static object Create(
            WallstopStudios.NovaSharp.Interpreter.Execution.ScriptExecutionContext? context)
        {
            return context;
        }
    }
}
",
                    HotPath,
                    executionContextIsClass: false
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "A boxed ScriptExecutionContext")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task ReportsObjectMethodInvocationOnScriptExecutionContextInHotPath()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
namespace Fixtures
{
    internal static class Allocations
    {
        public static System.Type Create(
            WallstopStudios.NovaSharp.Interpreter.Execution.ScriptExecutionContext context)
        {
            return context.GetType();
        }
    }
}
",
                    HotPath,
                    executionContextIsClass: false
                )
                .ConfigureAwait(false);

            await AssertSingleDiagnosticAsync(diagnostics, "A boxed ScriptExecutionContext")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task ReportsCallbackAndExecutionContextFileScopes()
        {
            Diagnostic[] callbackDiagnostics = await AnalyzeAsync(
                    @"
namespace Fixtures
{
    internal static class Allocations
    {
        public static NovaSharp.LuaValue[] Create(int count)
        {
            return new NovaSharp.LuaValue[count];
        }
    }
}
",
                    CallbackPath
                )
                .ConfigureAwait(false);
            Diagnostic[] contextDiagnostics = await AnalyzeAsync(
                    @"
namespace Fixtures
{
    internal static class Allocations
    {
        public static object Create()
        {
            return new WallstopStudios.NovaSharp.Interpreter.Execution.ScriptExecutionContext();
        }
    }
}
",
                    ExecutionContextPath
                )
                .ConfigureAwait(false);

            await Assert.That(callbackDiagnostics.Length).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(contextDiagnostics.Length).IsEqualTo(1).ConfigureAwait(false);
            await AssertSingleDiagnosticAsync(callbackDiagnostics, "A LuaValue array")
                .ConfigureAwait(false);
            await AssertSingleDiagnosticAsync(contextDiagnostics, "A ScriptExecutionContext")
                .ConfigureAwait(false);
        }

        [Test]
        public async Task IgnoresAllocationsOutsideHotPaths()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System.Collections.Generic;

namespace Fixtures
{
    internal static class Allocations
    {
        public static object Create(int count)
        {
            NovaSharp.LuaValue[] values = new NovaSharp.LuaValue[count];
            List<NovaSharp.LuaValue> list = new List<NovaSharp.LuaValue>();
            object context = new WallstopStudios.NovaSharp.Interpreter.Execution.ScriptExecutionContext();
            return new object[] { values, list, context };
        }
    }
}
",
                    ColdPath
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task IgnoresNonHotPathAllocationTypes()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System.Collections.Generic;

namespace Fixtures
{
    internal static class Allocations
    {
        public static object Create(int count)
        {
            int[] numbers = new int[count];
            List<string> names = new List<string>();
            string[] texts = { ""one"", ""two"" };
            return new object[] { numbers, names, texts };
        }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task IgnoresSimilarFileNamesOutsideTheRuntimeRoot()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
namespace Fixtures
{
    internal static class Allocations
    {
        public static NovaSharp.LuaValue[] Create(int count)
        {
            return new NovaSharp.LuaValue[count];
        }
    }
}
",
                    "src/analyzers/WallstopStudios.NovaSharp.Interpreter/DataTypes/CallbackFunction.cs"
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task HonorsDocumentedSuppression()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System.Diagnostics.CodeAnalysis;

namespace Fixtures
{
    internal static class Allocations
    {
        [SuppressMessage(""NovaSharp.Performance"", ""NS1001"", Justification = ""Fixture documents the escape hatch."")]
        public static NovaSharp.LuaValue[] Create(int count)
        {
            return new NovaSharp.LuaValue[count];
        }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task HonorsPragmaSuppression()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
namespace Fixtures
{
    internal static class Allocations
    {
        public static NovaSharp.LuaValue[] Create(int count)
        {
#pragma warning disable NS1001 // Fixture documents the line-scoped escape hatch.
            return new NovaSharp.LuaValue[count];
#pragma warning restore NS1001
        }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(0).ConfigureAwait(false);
        }

        [Test]
        public async Task ReportsEveryTrackedAllocationKind()
        {
            Diagnostic[] diagnostics = await AnalyzeAsync(
                    @"
using System.Collections.Generic;

namespace Fixtures
{
    internal static class Allocations
    {
        public static object Create(int count)
        {
            NovaSharp.LuaValue[] values = new NovaSharp.LuaValue[count];
            List<NovaSharp.LuaValue> list = new List<NovaSharp.LuaValue>();
            object context = new WallstopStudios.NovaSharp.Interpreter.Execution.ScriptExecutionContext();
            return new object[] { values, list, context };
        }
    }
}
",
                    HotPath
                )
                .ConfigureAwait(false);

            await Assert.That(diagnostics.Length).IsEqualTo(3).ConfigureAwait(false);
            HashSet<string> messages = new HashSet<string>(StringComparer.Ordinal);
            foreach (Diagnostic diagnostic in diagnostics)
            {
                await Assert.That(diagnostic.Id).IsEqualTo("NS1001").ConfigureAwait(false);
                messages.Add(diagnostic.GetMessage(CultureInfo.InvariantCulture));
            }

            await Assert.That(messages.Count).IsEqualTo(3).ConfigureAwait(false);
        }

        private static async Task AssertSingleDiagnosticAsync(
            Diagnostic[] diagnostics,
            string expectedAllocation
        )
        {
            await Assert.That(diagnostics.Length).IsEqualTo(1).ConfigureAwait(false);
            await Assert.That(diagnostics[0].Id).IsEqualTo("NS1001").ConfigureAwait(false);
            await Assert
                .That(diagnostics[0].GetMessage(CultureInfo.InvariantCulture))
                .Contains(expectedAllocation)
                .ConfigureAwait(false);
        }

        private static async Task<Diagnostic[]> AnalyzeAsync(
            string source,
            string filePath,
            bool executionContextIsClass = true
        )
        {
            CSharpParseOptions parseOptions = CSharpParseOptions.Default.WithLanguageVersion(
                LanguageVersion.CSharp12
            );
            CSharpCompilationOptions compilationOptions = new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary
            );
            SyntaxTree sourceTree = CSharpSyntaxTree.ParseText(
                source,
                parseOptions,
                path: filePath
            );
            string executionContextDeclaration = executionContextIsClass
                ? "public sealed class ScriptExecutionContext"
                : "public struct ScriptExecutionContext";
            string stubsSource =
                @"
namespace NovaSharp
{
    internal readonly struct LuaValue
    {
        public static LuaValue Nil
        {
            get { return default(LuaValue); }
        }
    }
}

namespace WallstopStudios.NovaSharp.Interpreter.Execution
{
    "
                + executionContextDeclaration
                + @"
    {
        public ScriptExecutionContext() { }
    }
}
";
            SyntaxTree stubs = CSharpSyntaxTree.ParseText(
                stubsSource,
                parseOptions,
                path: "src/runtime/WallstopStudios.NovaSharp.Interpreter/Stubs.cs"
            );
            CSharpCompilation compilation = CSharpCompilation.Create(
                "HotPathAllocationAnalyzerFixture",
                new[] { sourceTree, stubs },
                GetMetadataReferences(),
                compilationOptions
            );
            ThrowIfCompilationHasErrors(compilation.GetDiagnostics());

            ImmutableArray<DiagnosticAnalyzer> analyzers =
                ImmutableArray.Create<DiagnosticAnalyzer>(new HotPathAllocationAnalyzer());
            CompilationWithAnalyzers compilationWithAnalyzers = compilation.WithAnalyzers(
                analyzers
            );
            ImmutableArray<Diagnostic> diagnostics = await compilationWithAnalyzers
                .GetAnalyzerDiagnosticsAsync()
                .ConfigureAwait(false);
            List<Diagnostic> hotPathDiagnostics = new List<Diagnostic>();
            foreach (Diagnostic diagnostic in diagnostics)
            {
                if (diagnostic.Id == "AD0001")
                {
                    throw new InvalidOperationException(
                        "Analyzer threw while analyzing the fixture: "
                            + diagnostic.GetMessage(CultureInfo.InvariantCulture)
                    );
                }

                if (diagnostic.Id == "NS1001")
                {
                    hotPathDiagnostics.Add(diagnostic);
                }
            }

            return hotPathDiagnostics.ToArray();
        }

        private static void ThrowIfCompilationHasErrors(ImmutableArray<Diagnostic> diagnostics)
        {
            List<Diagnostic> compilerErrors = new List<Diagnostic>();
            foreach (Diagnostic diagnostic in diagnostics)
            {
                if (diagnostic.Severity == DiagnosticSeverity.Error)
                {
                    compilerErrors.Add(diagnostic);
                }
            }

            if (compilerErrors.Count == 0)
            {
                return;
            }

            throw new InvalidOperationException(
                "Analyzer fixture failed to compile: "
                    + string.Join(Environment.NewLine, compilerErrors)
            );
        }

        private static MetadataReference[] GetMetadataReferences()
        {
            string trustedPlatformAssemblies =
                AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") as string;
            if (string.IsNullOrEmpty(trustedPlatformAssemblies))
            {
                throw new InvalidOperationException(
                    "Analyzer tests require a .NET test host that exposes TRUSTED_PLATFORM_ASSEMBLIES."
                );
            }

            List<MetadataReference> references = new List<MetadataReference>();
            foreach (string path in trustedPlatformAssemblies.Split(Path.PathSeparator))
            {
                references.Add(MetadataReference.CreateFromFile(path));
            }

            return references.ToArray();
        }
    }
}
