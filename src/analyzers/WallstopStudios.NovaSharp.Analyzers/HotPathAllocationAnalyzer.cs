namespace WallstopStudios.NovaSharp.Analyzers
{
    using System;
    using System.Collections.Immutable;
    using Microsoft.CodeAnalysis;
    using Microsoft.CodeAnalysis.Diagnostics;
    using Microsoft.CodeAnalysis.Operations;

    /// <summary>
    /// Reports heap allocations of LuaValue argument buffers, LuaValue collections,
    /// and ScriptExecutionContext instances inside VM and Lua-call hot paths.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class HotPathAllocationAnalyzer : DiagnosticAnalyzer
    {
        private const string RuntimeRoot = "src/runtime/WallstopStudios.NovaSharp.Interpreter/";
        private const string CallbackFunctionPath = "DataTypes/CallbackFunction.cs";
        private const string ScriptExecutionContextPath = "Execution/ScriptExecutionContext.cs";
        private const string ProcessorDirectory = "Execution/VM/";
        private const string LuaValueMetadataName = "NovaSharp.LuaValue";
        private const string ScriptExecutionContextMetadataName =
            "WallstopStudios.NovaSharp.Interpreter.Execution.ScriptExecutionContext";

        private static readonly ImmutableArray<DiagnosticDescriptor> SupportedDiagnosticDescriptors =
            ImmutableArray.Create(NovaSharpDiagnostics.HotPathAllocation);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics
        {
            get { return SupportedDiagnosticDescriptors; }
        }

        public override void Initialize(AnalysisContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterOperationAction(
                AnalyzeOperation,
                OperationKind.ObjectCreation,
                OperationKind.ArrayCreation,
                OperationKind.CollectionExpression
            );
        }

        private static void AnalyzeOperation(OperationAnalysisContext context)
        {
            IOperation operation = context.Operation;
            if (!IsHotPath(operation.Syntax.SyntaxTree.FilePath))
            {
                return;
            }

            string allocation = GetAllocationDescription(operation);
            if (allocation == null)
            {
                return;
            }

            context.ReportDiagnostic(
                Diagnostic.Create(
                    NovaSharpDiagnostics.HotPathAllocation,
                    operation.Syntax.GetLocation(),
                    allocation
                )
            );
        }

        private static string GetAllocationDescription(IOperation operation)
        {
            if (operation is IArrayCreationOperation arrayCreation)
            {
                if (
                    arrayCreation.IsImplicit
                    && (
                        arrayCreation.Initializer == null
                        || arrayCreation.Initializer.ElementValues.IsEmpty
                    )
                )
                {
                    // Empty params expansion lowers to Array.Empty<T>() and does not allocate.
                    return null;
                }

                return GetAllocationDescription(arrayCreation.Type);
            }

            if (operation is IObjectCreationOperation objectCreation)
            {
                return GetAllocationDescription(objectCreation.Type);
            }

            if (operation is ICollectionExpressionOperation collectionExpression)
            {
                return GetAllocationDescription(collectionExpression.Type);
            }

            return null;
        }

        private static string GetAllocationDescription(ITypeSymbol type)
        {
            if (type is IArrayTypeSymbol arrayType && IsLuaValueType(arrayType.ElementType))
            {
                return "A LuaValue array";
            }

            if (type is not INamedTypeSymbol namedType)
            {
                return null;
            }

            if (IsLuaValueList(namedType))
            {
                return "A List<LuaValue>";
            }

            if (IsScriptExecutionContext(namedType))
            {
                return "A ScriptExecutionContext";
            }

            return null;
        }

        private static bool IsLuaValueList(INamedTypeSymbol type)
        {
            return type.MetadataName == "List`1"
                && type.ContainingNamespace != null
                && type.ContainingNamespace.ToDisplayString() == "System.Collections.Generic"
                && type.TypeArguments.Length == 1
                && IsLuaValueType(type.TypeArguments[0]);
        }

        private static bool IsScriptExecutionContext(INamedTypeSymbol type)
        {
            return type.ToDisplayString() == ScriptExecutionContextMetadataName;
        }

        private static bool IsLuaValueType(ITypeSymbol type)
        {
            return type.ToDisplayString() == LuaValueMetadataName;
        }

        private static bool IsHotPath(string filePath)
        {
            if (string.IsNullOrEmpty(filePath))
            {
                return false;
            }

            string normalizedPath = filePath.Replace('\\', '/');
            int rootIndex = normalizedPath.IndexOf(RuntimeRoot, StringComparison.OrdinalIgnoreCase);
            if (rootIndex < 0)
            {
                return false;
            }

            string relativePath = normalizedPath.Substring(rootIndex + RuntimeRoot.Length);
            return string.Equals(
                    relativePath,
                    CallbackFunctionPath,
                    StringComparison.OrdinalIgnoreCase
                )
                || string.Equals(
                    relativePath,
                    ScriptExecutionContextPath,
                    StringComparison.OrdinalIgnoreCase
                )
                || relativePath.StartsWith(ProcessorDirectory, StringComparison.OrdinalIgnoreCase);
        }
    }
}
