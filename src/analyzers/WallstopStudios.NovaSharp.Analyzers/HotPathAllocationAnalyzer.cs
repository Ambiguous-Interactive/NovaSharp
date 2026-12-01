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
                OperationKind.CollectionExpression,
                OperationKind.Conversion,
                OperationKind.Invocation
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
                if (IsEmptyParamsArray(arrayCreation))
                {
                    // Empty params expansion lowers to Array.Empty<T>() and does not allocate.
                    return null;
                }

                return GetAllocationDescription(arrayCreation.Type);
            }

            if (operation is IObjectCreationOperation objectCreation)
            {
                if (
                    objectCreation.Type is INamedTypeSymbol createdType
                    && IsScriptExecutionContext(createdType)
                )
                {
                    // Creating a value-type context does not allocate; a boxing conversion
                    // of it is reported by the conversion handler below.
                    return createdType.IsValueType ? null : "A ScriptExecutionContext";
                }

                return GetAllocationDescription(objectCreation.Type);
            }

            if (
                operation is IConversionOperation conversion
                && conversion.Type != null
                && conversion.Type.IsReferenceType
                && IsScriptExecutionContextValue(conversion.Operand.Type)
            )
            {
                return "A boxed ScriptExecutionContext";
            }

            if (
                operation is IInvocationOperation invocation
                && invocation.Instance != null
                && invocation.TargetMethod.ContainingType != null
                && invocation.TargetMethod.ContainingType.SpecialType == SpecialType.System_Object
                && IsScriptExecutionContextValue(invocation.Instance.Type)
            )
            {
                // Object methods declared on System.Object require a boxed receiver for a
                // value-type context that does not override them.
                return "A boxed ScriptExecutionContext";
            }

            if (operation is ICollectionExpressionOperation collectionExpression)
            {
                return GetCollectionExpressionAllocation(collectionExpression);
            }

            return null;
        }

        private static bool IsEmptyParamsArray(IArrayCreationOperation arrayCreation)
        {
            return arrayCreation.IsImplicit
                && arrayCreation.Parent is IArgumentOperation argument
                && argument.ArgumentKind == ArgumentKind.ParamArray
                && (
                    arrayCreation.Initializer == null
                    || arrayCreation.Initializer.ElementValues.IsEmpty
                );
        }

        private static string GetCollectionExpressionAllocation(
            ICollectionExpressionOperation collectionExpression
        )
        {
            if (collectionExpression.Type is IArrayTypeSymbol arrayType)
            {
                if (!IsLuaValueType(arrayType.ElementType))
                {
                    return null;
                }

                // An empty array collection expression lowers to Array.Empty<T>().
                return collectionExpression.Elements.IsEmpty ? null : "A LuaValue array";
            }

            if (collectionExpression.Type is not INamedTypeSymbol namedType)
            {
                return null;
            }

            if (TryGetLuaValueSpan(namedType))
            {
                // netstandard2.1 lowers non-empty span collection expressions to a heap array.
                return collectionExpression.Elements.IsEmpty ? null : "A LuaValue array";
            }

            if (!TryGetLuaValueCollectionAllocation(namedType, out string allocation))
            {
                return null;
            }

            if (
                collectionExpression.Elements.IsEmpty
                && namedType.MetadataName != "List`1"
                && namedType.MetadataName != "ICollection`1"
                && namedType.MetadataName != "IList`1"
            )
            {
                // Empty read-only interface targets also lower to Array.Empty<T>().
                return null;
            }

            return allocation;
        }

        private static bool TryGetLuaValueSpan(INamedTypeSymbol type)
        {
            return type.TypeArguments.Length == 1
                && IsLuaValueType(type.TypeArguments[0])
                && type.ContainingNamespace != null
                && type.ContainingNamespace.ToDisplayString() == "System"
                && (type.MetadataName == "Span`1" || type.MetadataName == "ReadOnlySpan`1");
        }

        private static bool TryGetLuaValueCollectionAllocation(
            INamedTypeSymbol type,
            out string allocation
        )
        {
            allocation = null;
            if (
                type.TypeArguments.Length != 1
                || !IsLuaValueType(type.TypeArguments[0])
                || type.ContainingNamespace == null
                || type.ContainingNamespace.ToDisplayString() != "System.Collections.Generic"
            )
            {
                return false;
            }

            switch (type.MetadataName)
            {
                case "List`1":
                case "ICollection`1":
                case "IList`1":
                    allocation = "A List<LuaValue>";
                    return true;
                case "IEnumerable`1":
                case "IReadOnlyCollection`1":
                case "IReadOnlyList`1":
                    allocation = "A LuaValue array";
                    return true;
                default:
                    return false;
            }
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

        private static bool IsScriptExecutionContextValue(ITypeSymbol type)
        {
            if (type is not INamedTypeSymbol namedType || !namedType.IsValueType)
            {
                return false;
            }

            if (
                namedType.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
                && namedType.TypeArguments.Length == 1
            )
            {
                namedType = namedType.TypeArguments[0] as INamedTypeSymbol;
            }

            return namedType != null && IsScriptExecutionContext(namedType);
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
