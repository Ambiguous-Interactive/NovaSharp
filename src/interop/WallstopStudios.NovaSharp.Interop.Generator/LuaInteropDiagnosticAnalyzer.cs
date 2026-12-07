namespace WallstopStudios.NovaSharp.Interop.Generator
{
    using System;
    using System.Collections.Generic;
    using System.Collections.Immutable;
    using System.Globalization;
    using System.Threading;
    using Microsoft.CodeAnalysis;
    using Microsoft.CodeAnalysis.CSharp;
    using Microsoft.CodeAnalysis.CSharp.Syntax;
    using Microsoft.CodeAnalysis.Diagnostics;

    /// <summary>
    /// Validates the public generated interop attribute contract before source generation runs.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class LuaInteropDiagnosticAnalyzer : DiagnosticAnalyzer
    {
        private static readonly ImmutableArray<DiagnosticDescriptor> SupportedDiagnosticDescriptors =
            ImmutableArray.Create(
                LuaInteropDiagnostics.LuaObjectMustBePartial,
                LuaInteropDiagnostics.UnsupportedType,
                LuaInteropDiagnostics.UnsupportedSignatureShape,
                LuaInteropDiagnostics.NameCollision,
                LuaInteropDiagnostics.AsyncReturnRequiresAdapter,
                LuaInteropDiagnostics.MemberRequiresLuaObject,
                LuaInteropDiagnostics.InvalidAttributeArgument
            );

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics
        {
            get { return SupportedDiagnosticDescriptors; }
        }

        /// <inheritdoc />
        public override void Initialize(AnalysisContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSymbolAction(AnalyzeNamedType, SymbolKind.NamedType);
            context.RegisterSyntaxNodeAction(
                AnalyzeAttributedMemberDeclaration,
                SyntaxKind.ConversionOperatorDeclaration,
                SyntaxKind.FieldDeclaration,
                SyntaxKind.IndexerDeclaration,
                SyntaxKind.MethodDeclaration,
                SyntaxKind.OperatorDeclaration,
                SyntaxKind.PropertyDeclaration
            );
            context.RegisterSyntaxNodeAction(
                AnalyzeAttributedAccessorDeclaration,
                SyntaxKind.GetAccessorDeclaration,
                SyntaxKind.InitAccessorDeclaration,
                SyntaxKind.SetAccessorDeclaration
            );
        }

        private static void AnalyzeNamedType(SymbolAnalysisContext context)
        {
            INamedTypeSymbol type = (INamedTypeSymbol)context.Symbol;
            if (!HasAttribute(type, AttributeNames.LuaObject))
            {
                return;
            }

            if (!IsPartial(type, context.CancellationToken))
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        LuaInteropDiagnostics.LuaObjectMustBePartial,
                        GetLocation(type),
                        GetTypeDisplayName(type)
                    )
                );
            }

            if (type.TypeParameters.Length > 0)
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        LuaInteropDiagnostics.UnsupportedSignatureShape,
                        GetLocation(type),
                        GetTypeDisplayName(type),
                        "an open generic LuaObject type"
                    )
                );
            }

            if (type.IsStatic)
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        LuaInteropDiagnostics.UnsupportedSignatureShape,
                        GetLocation(type),
                        GetTypeDisplayName(type),
                        "a static LuaObject type (bind an instance of a type that declares the static members)"
                    )
                );
            }

            IMethodSymbol handWritten = FindHandWrittenCreateLuaValue(type);
            if (handWritten != null)
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        LuaInteropDiagnostics.UnsupportedSignatureShape,
                        GetLocation(handWritten),
                        GetTypeDisplayName(type),
                        "a hand-written CreateLuaValue, which the generated ILuaObject implementation replaces (remove it, or remove [LuaObject])"
                    )
                );
            }

            INamedTypeSymbol handWrittenBase = FindHandWrittenLuaObjectBase(type);
            if (handWrittenBase != null)
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        LuaInteropDiagnostics.UnsupportedSignatureShape,
                        GetLocation(type),
                        GetTypeDisplayName(type),
                        "a base type '"
                            + GetTypeDisplayName(handWrittenBase)
                            + "' that implements ILuaObject by hand, whose binding it would hide (mark the base type [LuaObject] instead)"
                    )
                );
            }

            AnalyzeLuaObjectAttributeContracts(context, type);
            AnalyzeNameCollisions(context, type);
            AnalyzeInheritedMembers(context, type);
            AnalyzeLuaObjectMembers(context, type);
        }

        /// <summary>
        /// Finds a base type that implements <c>ILuaObject</c> itself rather than through the
        /// generator. A derived <c>[LuaObject]</c> re-implements the interface, so it binds the
        /// members of generated bases but would hide a hand-written binding.
        /// </summary>
        private static INamedTypeSymbol FindHandWrittenLuaObjectBase(INamedTypeSymbol type)
        {
            for (
                INamedTypeSymbol baseType = type.BaseType;
                baseType != null;
                baseType = baseType.BaseType
            )
            {
                if (HasAttribute(baseType, AttributeNames.LuaObject))
                {
                    continue;
                }

                // A [LuaObject] base's interfaces are skipped above, so any ILuaObject reached
                // through this type's own interface list was implemented by hand.
                foreach (INamedTypeSymbol implemented in baseType.Interfaces)
                {
                    if (IsNovaSharpType(implemented, "ILuaObject"))
                    {
                        return baseType;
                    }

                    foreach (INamedTypeSymbol inherited in implemented.AllInterfaces)
                    {
                        if (IsNovaSharpType(inherited, "ILuaObject"))
                        {
                            return baseType;
                        }
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Checks the members a <c>[LuaObject]</c> type inherits. The most derived type that
        /// declares a Lua name owns it; a base member under that name must share an owning
        /// member's C# name (NS0004 otherwise), and a base overload the owners neither override
        /// nor hide joins their overloads, so its argument counts must not overlap theirs (NS0004
        /// otherwise). Every inherited member the type binds must be reachable from its generated
        /// code (NS0003 otherwise).
        /// </summary>
        private static void AnalyzeInheritedMembers(
            SymbolAnalysisContext context,
            INamedTypeSymbol type
        )
        {
            Dictionary<string, List<ISymbol>> owners = new Dictionary<string, List<ISymbol>>(
                StringComparer.Ordinal
            );
            AddOwnedLuaNames(type, owners);
            List<ISymbol> ignored = new List<ISymbol>();
            foreach (ISymbol member in type.GetMembers())
            {
                LuaInteropSourceGenerator.AddIgnored(ignored, member);
            }

            for (
                INamedTypeSymbol baseType = type.BaseType;
                baseType != null && baseType.SpecialType != SpecialType.System_Object;
                baseType = baseType.BaseType
            )
            {
                Dictionary<string, List<ISymbol>> level = new Dictionary<string, List<ISymbol>>(
                    StringComparer.Ordinal
                );
                foreach (ISymbol member in baseType.GetMembers())
                {
                    LuaInteropSourceGenerator.AddIgnored(ignored, member);
                    if (
                        member.IsImplicitlyDeclared
                        || HasAttribute(member, AttributeNames.LuaIgnore)
                        || LuaInteropSourceGenerator.IsHiddenByIgnored(member, ignored)
                    )
                    {
                        continue;
                    }

                    foreach (AttributeData attribute in member.GetAttributes())
                    {
                        string luaName = GetLuaName(member, attribute);
                        if (luaName == null)
                        {
                            continue;
                        }

                        // A referenced assembly may have been built without this analyzer; the
                        // generator drops a metamethod Lua never requests, so report it here.
                        if (
                            member.DeclaringSyntaxReferences.Length == 0
                            && IsAttribute(attribute, AttributeNames.LuaMetamethod)
                            && LuaInteropSourceGenerator.IsUnreachableMetamethod(luaName)
                        )
                        {
                            context.ReportDiagnostic(
                                Diagnostic.Create(
                                    LuaInteropDiagnostics.UnsupportedSignatureShape,
                                    GetLocation(type),
                                    GetTypeDisplayName(type),
                                    "inherited member '"
                                        + baseType.Name
                                        + "."
                                        + member.Name
                                        + "' from a referenced assembly, which binds the "
                                        + luaName
                                        + " metamethod that bound values never call"
                                )
                            );
                            continue;
                        }

                        List<ISymbol> ownerSymbols;
                        if (owners.TryGetValue(luaName, out ownerSymbols))
                        {
                            bool collides = !SharesName(ownerSymbols, member.Name);
                            if (
                                !collides
                                && LuaInteropSourceGenerator.JoinsInheritedOverloads(
                                    member,
                                    ownerSymbols
                                )
                            )
                            {
                                collides = !CanOverloadByArgumentCount(
                                    ownerSymbols,
                                    member,
                                    luaName
                                );
                            }
                            else if (!collides)
                            {
                                // An owner overrides or hides this member.
                                continue;
                            }

                            if (collides)
                            {
                                context.ReportDiagnostic(
                                    Diagnostic.Create(
                                        LuaInteropDiagnostics.NameCollision,
                                        GetLocation(type),
                                        GetTypeDisplayName(type),
                                        luaName
                                    )
                                );
                                continue;
                            }
                        }

                        // Source members are checked where they are declared; a referenced
                        // assembly may have been built without this analyzer, so its members are
                        // checked here against their own level as well as the owners.
                        bool fromMetadata = member.DeclaringSyntaxReferences.Length == 0;
                        List<ISymbol> siblings;
                        if (
                            fromMetadata
                            && level.TryGetValue(luaName, out siblings)
                            && !CanOverloadByArgumentCount(siblings, member, luaName)
                        )
                        {
                            context.ReportDiagnostic(
                                Diagnostic.Create(
                                    LuaInteropDiagnostics.NameCollision,
                                    GetLocation(type),
                                    GetTypeDisplayName(type),
                                    luaName
                                )
                            );
                            continue;
                        }

                        if (
                            fromMetadata
                            && !LuaInteropSourceGenerator.CanBindMember(
                                member,
                                luaName,
                                type.TypeKind == TypeKind.Class
                            )
                        )
                        {
                            context.ReportDiagnostic(
                                Diagnostic.Create(
                                    LuaInteropDiagnostics.UnsupportedSignatureShape,
                                    GetLocation(type),
                                    GetTypeDisplayName(type),
                                    "inherited member '"
                                        + baseType.Name
                                        + "."
                                        + member.Name
                                        + "' from a referenced assembly, whose signature generated interop cannot bind"
                                )
                            );
                        }
                        else if (
                            LuaInteropSourceGenerator.GetInheritedReceiver(
                                context.Compilation,
                                type,
                                member
                            ) == null
                        )
                        {
                            context.ReportDiagnostic(
                                Diagnostic.Create(
                                    LuaInteropDiagnostics.UnsupportedSignatureShape,
                                    GetLocation(type),
                                    GetTypeDisplayName(type),
                                    "inherited member '"
                                        + baseType.Name
                                        + "."
                                        + member.Name
                                        + "', which its generated code cannot reach (it is private, internal to another assembly, or protected and shadowed by a derived member of the same name)"
                                )
                            );
                        }

                        LuaInteropSourceGenerator.AddOwner(level, luaName, member);
                    }
                }

                foreach (KeyValuePair<string, List<ISymbol>> pair in level)
                {
                    List<ISymbol> existing;
                    if (owners.TryGetValue(pair.Key, out existing))
                    {
                        existing.AddRange(pair.Value);
                    }
                    else
                    {
                        owners.Add(pair.Key, pair.Value);
                    }
                }
            }
        }

        private static bool SharesName(List<ISymbol> symbols, string name)
        {
            foreach (ISymbol symbol in symbols)
            {
                if (symbol.Name == name)
                {
                    return true;
                }
            }

            return false;
        }

        private static void AddOwnedLuaNames(
            INamedTypeSymbol type,
            Dictionary<string, List<ISymbol>> owners
        )
        {
            foreach (ISymbol member in type.GetMembers())
            {
                if (member.IsImplicitlyDeclared || HasAttribute(member, AttributeNames.LuaIgnore))
                {
                    continue;
                }

                foreach (AttributeData attribute in member.GetAttributes())
                {
                    string luaName = GetLuaName(member, attribute);
                    if (luaName != null)
                    {
                        LuaInteropSourceGenerator.AddOwner(owners, luaName, member);
                    }
                }
            }
        }

        private static bool IsNovaSharpType(ITypeSymbol type, string name)
        {
            return type != null
                && type.Name == name
                && type.ContainingNamespace != null
                && type.ContainingNamespace.ToDisplayString() == "NovaSharp";
        }

        // The generator's own explicit CreateLuaValue lives in this file; real builds analyze it.
        private const string GeneratedInteropFileSuffix = ".NovaSharpLuaInterop.g.cs";

        private static IMethodSymbol FindHandWrittenCreateLuaValue(INamedTypeSymbol type)
        {
            foreach (ISymbol member in type.GetMembers())
            {
                IMethodSymbol method = member as IMethodSymbol;
                if (method == null || method.IsStatic || !IsHandWritten(method))
                {
                    continue;
                }

                foreach (IMethodSymbol implemented in method.ExplicitInterfaceImplementations)
                {
                    if (
                        implemented.Name == "CreateLuaValue"
                        && IsNovaSharpType(implemented.ContainingType, "ILuaObject")
                    )
                    {
                        return method;
                    }
                }

                // Only a method that could implicitly implement ILuaObject.CreateLuaValue
                // conflicts; a private or differently shaped helper does not.
                if (
                    method.Name == "CreateLuaValue"
                    && method.DeclaredAccessibility == Accessibility.Public
                    && !method.IsGenericMethod
                    && method.RefKind == RefKind.None
                    && IsNovaSharpType(method.ReturnType, "LuaValue")
                    && method.Parameters.Length == 1
                    && method.Parameters[0].RefKind == RefKind.None
                    && IsNovaSharpType(method.Parameters[0].Type, "LuaEngine")
                )
                {
                    return method;
                }
            }

            return null;
        }

        private static bool IsHandWritten(ISymbol symbol)
        {
            foreach (Location location in symbol.Locations)
            {
                if (
                    location.IsInSource
                    && !location.SourceTree.FilePath.EndsWith(
                        GeneratedInteropFileSuffix,
                        StringComparison.Ordinal
                    )
                )
                {
                    return true;
                }
            }

            return false;
        }

        private static void AnalyzeAttributedMemberDeclaration(SyntaxNodeAnalysisContext context)
        {
            MemberDeclarationSyntax declaration = (MemberDeclarationSyntax)context.Node;
            if (declaration.AttributeLists.Count == 0)
            {
                return;
            }

            if (!HasLuaInteropAttributeSyntax(context, declaration.AttributeLists))
            {
                return;
            }

            FieldDeclarationSyntax fieldDeclaration = declaration as FieldDeclarationSyntax;
            if (fieldDeclaration != null)
            {
                foreach (
                    VariableDeclaratorSyntax variable in fieldDeclaration.Declaration.Variables
                )
                {
                    AnalyzeMemberRequiresLuaObject(
                        context,
                        context.SemanticModel.GetDeclaredSymbol(variable, context.CancellationToken)
                    );
                }

                return;
            }

            AnalyzeMemberRequiresLuaObject(context, GetDeclaredMemberSymbol(context, declaration));
        }

        private static void AnalyzeAttributedAccessorDeclaration(SyntaxNodeAnalysisContext context)
        {
            AccessorDeclarationSyntax accessor = (AccessorDeclarationSyntax)context.Node;
            if (accessor.AttributeLists.Count == 0)
            {
                return;
            }

            if (!HasLuaInteropAttributeSyntax(context, accessor.AttributeLists))
            {
                return;
            }

            AnalyzeMemberRequiresLuaObject(
                context,
                context.SemanticModel.GetDeclaredSymbol(accessor, context.CancellationToken)
            );
        }

        private static bool HasLuaInteropAttributeSyntax(
            SyntaxNodeAnalysisContext context,
            SyntaxList<AttributeListSyntax> attributeLists
        )
        {
            foreach (AttributeListSyntax attributeList in attributeLists)
            {
                foreach (AttributeSyntax attribute in attributeList.Attributes)
                {
                    if (
                        IsLuaInteropAttributeSyntaxName(attribute.Name)
                        || IsLuaInteropAttributeAliasSyntaxName(context, attribute.Name)
                    )
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool IsLuaInteropAttributeAliasSyntaxName(
            SyntaxNodeAnalysisContext context,
            NameSyntax name
        )
        {
            IAliasSymbol alias = context.SemanticModel.GetAliasInfo(
                name,
                context.CancellationToken
            );
            INamedTypeSymbol target = alias == null ? null : alias.Target as INamedTypeSymbol;
            if (target == null)
            {
                return false;
            }

            return IsAttributeType(target, AttributeNames.LuaMember)
                || IsAttributeType(target, AttributeNames.LuaMetamethod);
        }

        private static bool IsLuaInteropAttributeSyntaxName(NameSyntax name)
        {
            string unqualifiedName = GetUnqualifiedAttributeSyntaxName(name);
            switch (unqualifiedName)
            {
                case "LuaMember":
                case "LuaMemberAttribute":
                case "LuaMetamethod":
                case "LuaMetamethodAttribute":
                    return true;
                default:
                    return false;
            }
        }

        private static string GetUnqualifiedAttributeSyntaxName(NameSyntax name)
        {
            SimpleNameSyntax simpleName = name as SimpleNameSyntax;
            if (simpleName != null)
            {
                return simpleName.Identifier.ValueText;
            }

            QualifiedNameSyntax qualifiedName = name as QualifiedNameSyntax;
            if (qualifiedName != null)
            {
                return qualifiedName.Right.Identifier.ValueText;
            }

            AliasQualifiedNameSyntax aliasQualifiedName = name as AliasQualifiedNameSyntax;
            if (aliasQualifiedName != null)
            {
                return aliasQualifiedName.Name.Identifier.ValueText;
            }

            return null;
        }

        private static ISymbol GetDeclaredMemberSymbol(
            SyntaxNodeAnalysisContext context,
            MemberDeclarationSyntax declaration
        )
        {
            MethodDeclarationSyntax methodDeclaration = declaration as MethodDeclarationSyntax;
            if (methodDeclaration != null)
            {
                return context.SemanticModel.GetDeclaredSymbol(
                    methodDeclaration,
                    context.CancellationToken
                );
            }

            PropertyDeclarationSyntax propertyDeclaration =
                declaration as PropertyDeclarationSyntax;
            if (propertyDeclaration != null)
            {
                return context.SemanticModel.GetDeclaredSymbol(
                    propertyDeclaration,
                    context.CancellationToken
                );
            }

            IndexerDeclarationSyntax indexerDeclaration = declaration as IndexerDeclarationSyntax;
            if (indexerDeclaration != null)
            {
                return context.SemanticModel.GetDeclaredSymbol(
                    indexerDeclaration,
                    context.CancellationToken
                );
            }

            OperatorDeclarationSyntax operatorDeclaration =
                declaration as OperatorDeclarationSyntax;
            if (operatorDeclaration != null)
            {
                return context.SemanticModel.GetDeclaredSymbol(
                    operatorDeclaration,
                    context.CancellationToken
                );
            }

            ConversionOperatorDeclarationSyntax conversionOperatorDeclaration =
                declaration as ConversionOperatorDeclarationSyntax;
            if (conversionOperatorDeclaration != null)
            {
                return context.SemanticModel.GetDeclaredSymbol(
                    conversionOperatorDeclaration,
                    context.CancellationToken
                );
            }

            return null;
        }

        private static void AnalyzeMemberRequiresLuaObject(
            SyntaxNodeAnalysisContext context,
            ISymbol member
        )
        {
            if (member == null)
            {
                return;
            }

            AttributeSet attributes = AttributeSet.Create(member);
            if (!attributes.HasLuaInteropAttribute)
            {
                return;
            }

            if (attributes.HasLuaIgnore)
            {
                return;
            }

            INamedTypeSymbol containingType = member.ContainingType;
            if (containingType == null || !HasAttribute(containingType, AttributeNames.LuaObject))
            {
                string containingName =
                    containingType == null ? "<unknown>" : GetTypeDisplayName(containingType);
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        LuaInteropDiagnostics.MemberRequiresLuaObject,
                        GetLocation(member),
                        GetMemberDisplayName(member),
                        containingName
                    )
                );
                return;
            }
        }

        private static void AnalyzeLuaObjectMembers(
            SymbolAnalysisContext context,
            INamedTypeSymbol type
        )
        {
            foreach (ISymbol member in type.GetMembers())
            {
                if (member.IsImplicitlyDeclared)
                {
                    continue;
                }

                AttributeSet attributes = AttributeSet.Create(member);
                if (!attributes.HasLuaInteropAttribute)
                {
                    continue;
                }

                if (attributes.HasLuaIgnore)
                {
                    continue;
                }

                AnalyzeMemberAttributeContracts(context, member, attributes);

                AnalyzeMemberSignature(context, member, GetLuaBindingName(member, attributes));
            }
        }

        private static void AnalyzeNameCollisions(
            SymbolAnalysisContext context,
            INamedTypeSymbol type
        )
        {
            Dictionary<string, List<ISymbol>> exposedNames = new Dictionary<string, List<ISymbol>>(
                StringComparer.Ordinal
            );
            foreach (ISymbol member in type.GetMembers())
            {
                if (member.IsImplicitlyDeclared)
                {
                    continue;
                }

                AttributeSet attributes = AttributeSet.Create(member);
                if (attributes.HasLuaIgnore)
                {
                    continue;
                }

                bool hasLuaNameAttribute = false;
                bool hasValidLuaName = false;
                foreach (AttributeData attribute in attributes.Attributes)
                {
                    if (
                        IsAttribute(attribute, AttributeNames.LuaMember)
                        || IsAttribute(attribute, AttributeNames.LuaMetamethod)
                    )
                    {
                        hasLuaNameAttribute = true;
                    }

                    string luaName = GetLuaName(member, attribute);
                    if (luaName == null)
                    {
                        continue;
                    }

                    hasValidLuaName = true;
                    AddExposedName(context, type, exposedNames, luaName, member);
                }

                if (hasLuaNameAttribute && !hasValidLuaName)
                {
                    AddExposedName(context, type, exposedNames, member.Name, member);
                }
            }
        }

        private static void AddExposedName(
            SymbolAnalysisContext context,
            INamedTypeSymbol type,
            Dictionary<string, List<ISymbol>> exposedNames,
            string luaName,
            ISymbol member
        )
        {
            List<ISymbol> existing;
            if (!exposedNames.TryGetValue(luaName, out existing))
            {
                exposedNames.Add(luaName, new List<ISymbol> { member });
                return;
            }

            if (!CanOverloadByArgumentCount(existing, member, luaName))
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        LuaInteropDiagnostics.NameCollision,
                        GetLocation(member),
                        GetTypeDisplayName(type),
                        luaName
                    )
                );
                return;
            }

            existing.Add(member);
        }

        /// <summary>
        /// Generated dispatch selects an overload by Lua argument count, so methods may share a
        /// Lua name only when their accepted argument counts are disjoint. A member and a
        /// metamethod never share a name, and only <c>__call</c> overloads, with every overload
        /// static or every overload instance, since operator events pass fixed operands.
        /// </summary>
        private static bool CanOverloadByArgumentCount(
            List<ISymbol> existing,
            ISymbol member,
            string luaName
        )
        {
            IMethodSymbol method = member as IMethodSymbol;
            if (method == null)
            {
                return false;
            }

            bool isMetamethod = HasMetamethodAttribute(method);
            if (isMetamethod && !string.Equals(luaName, "__call", StringComparison.Ordinal))
            {
                return false;
            }

            int required = GetRequiredArgumentCount(method);
            foreach (ISymbol other in existing)
            {
                IMethodSymbol otherMethod = other as IMethodSymbol;
                if (
                    otherMethod == null
                    || HasMetamethodAttribute(otherMethod) != isMetamethod
                    || (isMetamethod && otherMethod.IsStatic != method.IsStatic)
                )
                {
                    return false;
                }

                if (
                    GetRequiredArgumentCount(otherMethod) <= method.Parameters.Length
                    && required <= otherMethod.Parameters.Length
                )
                {
                    return false;
                }
            }

            return true;
        }

        private static bool HasMetamethodAttribute(ISymbol symbol)
        {
            foreach (AttributeData attribute in symbol.GetAttributes())
            {
                if (IsAttribute(attribute, AttributeNames.LuaMetamethod))
                {
                    return true;
                }
            }

            return false;
        }

        private static int GetRequiredArgumentCount(IMethodSymbol method)
        {
            int count = method.Parameters.Length;
            while (count > 0 && method.Parameters[count - 1].IsOptional)
            {
                count--;
            }

            return count;
        }

        private static bool AnalyzeLuaObjectAttributeContracts(
            SymbolAnalysisContext context,
            INamedTypeSymbol type
        )
        {
            bool hasInvalidAttribute = false;
            foreach (AttributeData attribute in type.GetAttributes())
            {
                if (!IsAttribute(attribute, AttributeNames.LuaObject))
                {
                    continue;
                }

                if (
                    TryGetStringConstructorArgument(attribute, out string name)
                    && !IsValidLuaName(name)
                )
                {
                    ReportInvalidAttributeArgument(
                        context,
                        type,
                        attribute,
                        "name",
                        FormatInvalidName(name)
                    );
                    hasInvalidAttribute = true;
                }
            }

            return hasInvalidAttribute;
        }

        private static bool AnalyzeMemberAttributeContracts(
            SymbolAnalysisContext context,
            ISymbol member,
            AttributeSet attributes
        )
        {
            bool hasInvalidAttribute = false;
            foreach (AttributeData attribute in attributes.Attributes)
            {
                if (IsAttribute(attribute, AttributeNames.LuaMember))
                {
                    if (
                        TryGetStringConstructorArgument(attribute, out string name)
                        && !IsValidLuaName(name)
                    )
                    {
                        ReportInvalidAttributeArgument(
                            context,
                            member,
                            attribute,
                            "name",
                            FormatInvalidName(name)
                        );
                        hasInvalidAttribute = true;
                    }
                }
                else if (IsAttribute(attribute, AttributeNames.LuaMetamethod))
                {
                    hasInvalidAttribute |= AnalyzeMetamethodAttributeContract(
                        context,
                        member,
                        attribute
                    );
                }
            }

            return hasInvalidAttribute;
        }

        private static bool AnalyzeMetamethodAttributeContract(
            SymbolAnalysisContext context,
            ISymbol member,
            AttributeData attribute
        )
        {
            if (attribute.ConstructorArguments.Length != 1)
            {
                return false;
            }

            object value = attribute.ConstructorArguments[0].Value;
            string customName = value as string;
            if (customName != null || value == null)
            {
                if (IsValidLuaName(customName))
                {
                    if (!LuaInteropSourceGenerator.IsUnreachableMetamethod(customName))
                    {
                        return false;
                    }

                    ReportUnreachableMetamethod(context, member, customName);
                    return true;
                }

                ReportInvalidAttributeArgument(
                    context,
                    member,
                    attribute,
                    "name",
                    FormatInvalidName(customName)
                );
                return true;
            }

            if (!(value is int))
            {
                return false;
            }

            int kind = (int)value;
            if (IsValidStandardMetamethodKind(kind))
            {
                string name = GetMetamethodName(attribute);
                if (LuaInteropSourceGenerator.IsUnreachableMetamethod(name))
                {
                    ReportUnreachableMetamethod(context, member, name);
                    return true;
                }

                return false;
            }

            ReportInvalidAttributeArgument(
                context,
                member,
                attribute,
                "kind",
                FormatInvalidMetamethodKind(kind)
            );
            return true;
        }

        private static void ReportUnreachableMetamethod(
            SymbolAnalysisContext context,
            ISymbol member,
            string name
        )
        {
            context.ReportDiagnostic(
                Diagnostic.Create(
                    LuaInteropDiagnostics.UnsupportedSignatureShape,
                    GetLocation(member),
                    GetMemberDisplayName(member),
                    name.StartsWith("__", StringComparison.Ordinal)
                        ? string.Concat(
                            "the ",
                            name,
                            " metamethod, which bound values never call (members serve indexing, and the host GC owns their lifetime)"
                        )
                        : string.Concat(
                            "the ",
                            name,
                            " metamethod, which no Lua event requests (bind an ordinary member with [LuaMember])"
                        )
                )
            );
        }

        private static void ReportInvalidAttributeArgument(
            SymbolAnalysisContext context,
            ISymbol symbol,
            AttributeData attribute,
            string argumentName,
            string value
        )
        {
            context.ReportDiagnostic(
                Diagnostic.Create(
                    LuaInteropDiagnostics.InvalidAttributeArgument,
                    GetAttributeLocation(attribute, symbol, context.CancellationToken),
                    GetAttributeDisplayName(attribute),
                    argumentName,
                    value
                )
            );
        }

        private static Location GetAttributeLocation(
            AttributeData attribute,
            ISymbol fallbackSymbol,
            CancellationToken cancellationToken
        )
        {
            SyntaxReference syntaxReference = attribute.ApplicationSyntaxReference;
            if (syntaxReference == null)
            {
                return GetLocation(fallbackSymbol);
            }

            return syntaxReference.GetSyntax(cancellationToken).GetLocation();
        }

        private static string GetAttributeDisplayName(AttributeData attribute)
        {
            INamedTypeSymbol attributeClass = attribute.AttributeClass;
            return attributeClass == null ? "<unknown>" : attributeClass.Name;
        }

        private static string GetMemberDisplayName(ISymbol member)
        {
            return member.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat);
        }

        private static string GetTypeDisplayName(INamedTypeSymbol type)
        {
            return type.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat);
        }

        private static string GetLuaName(ISymbol member, AttributeData attribute)
        {
            if (IsAttribute(attribute, AttributeNames.LuaMember))
            {
                return GetNamedMemberName(attribute, member.Name);
            }

            return IsAttribute(attribute, AttributeNames.LuaMetamethod)
                ? GetMetamethodName(attribute)
                : null;
        }

        private static string GetLuaBindingName(ISymbol member, AttributeSet attributes)
        {
            List<string> luaNames = null;
            foreach (AttributeData attribute in attributes.Attributes)
            {
                string luaName = GetLuaName(member, attribute);
                if (luaName != null)
                {
                    if (luaNames == null)
                    {
                        luaNames = new List<string>();
                    }

                    if (!luaNames.Contains(luaName))
                    {
                        luaNames.Add(luaName);
                    }
                }
            }

            if (luaNames == null)
            {
                return member.Name;
            }

            return luaNames.Count == 1 ? luaNames[0] : string.Join(", ", luaNames);
        }

        private static void AnalyzeMemberSignature(
            SymbolAnalysisContext context,
            ISymbol member,
            string bindingName
        )
        {
            IMethodSymbol method = member as IMethodSymbol;
            if (method != null)
            {
                AnalyzeMethodSignature(context, method, bindingName);
                return;
            }

            IPropertySymbol property = member as IPropertySymbol;
            if (property != null)
            {
                AnalyzePropertySignature(context, property, bindingName);
                return;
            }

            IFieldSymbol field = member as IFieldSymbol;
            if (field != null)
            {
                AnalyzeFieldSignature(context, field, bindingName);
            }
        }

        private static bool HasLuaUsableAccessor(IPropertySymbol property)
        {
            // Mirrors the generator: an accessor with a narrower modifier is hidden, and an
            // instance setter on a value type would write a copy.
            if (LuaInteropSourceGenerator.HasLuaVisibleAccessor(property, setter: false))
            {
                return true;
            }

            return LuaInteropSourceGenerator.HasLuaVisibleAccessor(property, setter: true)
                && (property.IsStatic || !property.ContainingType.IsValueType);
        }

        private static void AnalyzePropertySignature(
            SymbolAnalysisContext context,
            IPropertySymbol property,
            string bindingName
        )
        {
            if (property.ExplicitInterfaceImplementations.Length != 0)
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        LuaInteropDiagnostics.UnsupportedSignatureShape,
                        GetLocation(property),
                        bindingName,
                        ExplicitInterfaceImplementationDetail
                    )
                );
                return;
            }

            if (property.Parameters.Length != 0)
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        LuaInteropDiagnostics.UnsupportedSignatureShape,
                        GetLocation(property),
                        bindingName,
                        "an indexer property (bind explicit get and set methods instead)"
                    )
                );
            }

            if (property.RefKind != RefKind.None)
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        LuaInteropDiagnostics.UnsupportedSignatureShape,
                        GetLocation(property),
                        bindingName,
                        property.RefKind == RefKind.RefReadOnly
                            ? "a ref readonly return"
                            : "a ref return"
                    )
                );
            }

            if (!HasLuaUsableAccessor(property))
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        LuaInteropDiagnostics.UnsupportedSignatureShape,
                        GetLocation(property),
                        bindingName,
                        "a property without a getter, or a writable setter, that has the property's own accessibility"
                    )
                );
            }

            AnalyzeReturnType(context, property, property.Type, bindingName);

            foreach (IParameterSymbol parameter in property.Parameters)
            {
                if (parameter.RefKind != RefKind.None)
                {
                    context.ReportDiagnostic(
                        Diagnostic.Create(
                            LuaInteropDiagnostics.UnsupportedSignatureShape,
                            GetLocation(parameter),
                            bindingName,
                            "a ref, out, or in parameter"
                        )
                    );
                    continue;
                }

                AnalyzeType(context, parameter, parameter.Type, bindingName);
            }
        }

        private const string ExplicitInterfaceImplementationDetail =
            "an explicit interface implementation (bind a member that it calls)";

        private static string DescribeUnboundMethodKind(MethodKind kind)
        {
            switch (kind)
            {
                case MethodKind.ExplicitInterfaceImplementation:
                    return ExplicitInterfaceImplementationDetail;
                case MethodKind.UserDefinedOperator:
                case MethodKind.Conversion:
                    return "an operator (bind a named method, or a metamethod, that it calls)";
                case MethodKind.PropertyGet:
                case MethodKind.PropertySet:
                    return "a property accessor (mark the property instead)";
                case MethodKind.EventAdd:
                case MethodKind.EventRemove:
                case MethodKind.EventRaise:
                    return "an event accessor (events are not bound; bind methods instead)";
                default:
                    return "a method of kind " + kind.ToString();
            }
        }

        private static void AnalyzeMethodSignature(
            SymbolAnalysisContext context,
            IMethodSymbol method,
            string bindingName
        )
        {
            if (method.MethodKind == MethodKind.Constructor)
            {
                return;
            }

            // The generator binds only ordinary methods; report the rest instead of dropping them.
            if (method.MethodKind != MethodKind.Ordinary)
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        LuaInteropDiagnostics.UnsupportedSignatureShape,
                        GetLocation(method),
                        bindingName,
                        DescribeUnboundMethodKind(method.MethodKind)
                    )
                );
                return;
            }

            if (method.IsGenericMethod)
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        LuaInteropDiagnostics.UnsupportedSignatureShape,
                        GetLocation(method),
                        bindingName,
                        "an open generic method"
                    )
                );
            }

            if (method.RefKind != RefKind.None)
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        LuaInteropDiagnostics.UnsupportedSignatureShape,
                        GetLocation(method),
                        bindingName,
                        method.RefKind == RefKind.RefReadOnly
                            ? "a ref readonly return"
                            : "a ref return"
                    )
                );
            }

            if (
                !method.IsStatic
                && method.ContainingType != null
                && method.ContainingType.TypeKind == TypeKind.Struct
                && !method.IsReadOnly
            )
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        LuaInteropDiagnostics.UnsupportedSignatureShape,
                        GetLocation(method),
                        bindingName,
                        "a mutable value-type receiver"
                    )
                );
            }

            if (method.IsAsync && method.ReturnsVoid)
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        LuaInteropDiagnostics.AsyncReturnRequiresAdapter,
                        GetLocation(method),
                        bindingName,
                        "void"
                    )
                );
            }
            else if (method.ReturnsVoid)
            {
                // Void is a valid Lua nil return.
            }
            else
            {
                AnalyzeReturnType(context, method, method.ReturnType, bindingName);
            }

            foreach (IParameterSymbol parameter in method.Parameters)
            {
                if (parameter.RefKind != RefKind.None)
                {
                    context.ReportDiagnostic(
                        Diagnostic.Create(
                            LuaInteropDiagnostics.UnsupportedSignatureShape,
                            GetLocation(parameter),
                            bindingName,
                            "a ref, out, or in parameter"
                        )
                    );
                    continue;
                }

                AnalyzeType(context, parameter, parameter.Type, bindingName);
            }
        }

        private static void AnalyzeFieldSignature(
            SymbolAnalysisContext context,
            IFieldSymbol field,
            string bindingName
        )
        {
            AnalyzeReturnType(context, field, field.Type, bindingName);
        }

        private static void AnalyzeReturnType(
            SymbolAnalysisContext context,
            ISymbol symbol,
            ITypeSymbol type,
            string bindingName
        )
        {
            if (IsAsyncReturnType(type))
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        LuaInteropDiagnostics.AsyncReturnRequiresAdapter,
                        GetLocation(symbol),
                        bindingName,
                        type.ToDisplayString()
                    )
                );
            }
            else
            {
                AnalyzeType(context, symbol, type, bindingName);
            }
        }

        private static void AnalyzeType(
            SymbolAnalysisContext context,
            ISymbol symbol,
            ITypeSymbol type,
            string bindingName
        )
        {
            if (IsPointerType(type))
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        LuaInteropDiagnostics.UnsupportedSignatureShape,
                        GetLocation(symbol),
                        bindingName,
                        "a pointer type"
                    )
                );
                return;
            }

            if (ContainsOpenGenericType(type))
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        LuaInteropDiagnostics.UnsupportedSignatureShape,
                        GetLocation(symbol),
                        bindingName,
                        "an open generic type"
                    )
                );
                return;
            }

            if (!IsSupportedType(type))
            {
                context.ReportDiagnostic(
                    Diagnostic.Create(
                        LuaInteropDiagnostics.UnsupportedType,
                        GetLocation(symbol),
                        bindingName,
                        type.ToDisplayString()
                    )
                );
            }
        }

        private static bool IsPartial(INamedTypeSymbol type, CancellationToken cancellationToken)
        {
            foreach (SyntaxReference reference in type.DeclaringSyntaxReferences)
            {
                SyntaxNode node = reference.GetSyntax(cancellationToken);
                TypeDeclarationSyntax typeDeclaration = node as TypeDeclarationSyntax;
                if (
                    typeDeclaration != null
                    && typeDeclaration.Modifiers.Any(SyntaxKind.PartialKeyword)
                )
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsSupportedType(ITypeSymbol type)
        {
            if (type == null)
            {
                return false;
            }

            switch (type.SpecialType)
            {
                case SpecialType.System_Boolean:
                case SpecialType.System_Byte:
                case SpecialType.System_Double:
                case SpecialType.System_Int16:
                case SpecialType.System_Int32:
                case SpecialType.System_Int64:
                case SpecialType.System_SByte:
                case SpecialType.System_Single:
                case SpecialType.System_String:
                case SpecialType.System_UInt16:
                case SpecialType.System_UInt32:
                case SpecialType.System_UInt64:
                    return true;
            }

            if (type.TypeKind == TypeKind.Enum)
            {
                return true;
            }

            INamedTypeSymbol namedType = type as INamedTypeSymbol;
            if (namedType == null)
            {
                return false;
            }

            return IsNamedType(namedType, "NovaSharp", "LuaValue")
                || IsNamedType(namedType, "NovaSharp", "LuaTable")
                || IsNamedType(namedType, "NovaSharp", "LuaFunction")
                || IsNamedType(namedType, "NovaSharp", "LuaCoroutine")
                || LuaInteropSourceGenerator.IsBindableObjectType(namedType);
        }

        private static bool IsAsyncReturnType(ITypeSymbol type)
        {
            INamedTypeSymbol namedType = type as INamedTypeSymbol;
            if (namedType == null)
            {
                return false;
            }

            INamedTypeSymbol originalDefinition = namedType.OriginalDefinition;
            return IsNamedType(originalDefinition, "System.Threading.Tasks", "Task")
                || IsNamedType(originalDefinition, "System.Threading.Tasks", "ValueTask");
        }

        private static bool ContainsOpenGenericType(ITypeSymbol type)
        {
            if (type == null)
            {
                return false;
            }

            if (type.TypeKind == TypeKind.TypeParameter)
            {
                return true;
            }

            IArrayTypeSymbol arrayType = type as IArrayTypeSymbol;
            if (arrayType != null)
            {
                return ContainsOpenGenericType(arrayType.ElementType);
            }

            INamedTypeSymbol namedType = type as INamedTypeSymbol;
            if (namedType == null)
            {
                return false;
            }

            foreach (ITypeSymbol typeArgument in namedType.TypeArguments)
            {
                if (ContainsOpenGenericType(typeArgument))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsPointerType(ITypeSymbol type)
        {
            if (type == null)
            {
                return false;
            }

            if (type.TypeKind == TypeKind.Pointer)
            {
                return true;
            }

            IArrayTypeSymbol arrayType = type as IArrayTypeSymbol;
            if (arrayType != null)
            {
                return IsPointerType(arrayType.ElementType);
            }

            INamedTypeSymbol namedType = type as INamedTypeSymbol;
            if (namedType != null)
            {
                foreach (ITypeSymbol typeArgument in namedType.TypeArguments)
                {
                    if (IsPointerType(typeArgument))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool HasAttribute(ISymbol symbol, AttributeName name)
        {
            foreach (AttributeData attribute in symbol.GetAttributes())
            {
                if (IsAttribute(attribute, name))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsAttribute(AttributeData attribute, AttributeName name)
        {
            INamedTypeSymbol attributeClass = attribute.AttributeClass;
            if (attributeClass == null)
            {
                return false;
            }

            return IsAttributeType(attributeClass, name);
        }

        private static bool IsAttributeType(INamedTypeSymbol attributeClass, AttributeName name)
        {
            return attributeClass.Name == name.TypeName
                && attributeClass.ContainingNamespace.ToDisplayString() == name.Namespace;
        }

        private static string GetNamedMemberName(AttributeData attribute, string fallback)
        {
            if (attribute.ConstructorArguments.Length == 1)
            {
                object value = attribute.ConstructorArguments[0].Value;
                if (value == null || value is string)
                {
                    string name = value as string;
                    return IsValidLuaName(name) ? name : null;
                }
            }

            return fallback;
        }

        private static string GetMetamethodName(AttributeData attribute)
        {
            if (attribute.ConstructorArguments.Length != 1)
            {
                return null;
            }

            object value = attribute.ConstructorArguments[0].Value;
            string customName = value as string;
            if (customName != null || value == null)
            {
                return IsValidLuaName(customName) ? customName : null;
            }

            if (!(value is int))
            {
                return null;
            }

            int kind = (int)value;
            switch (kind)
            {
                case 1:
                    return "__add";
                case 2:
                    return "__sub";
                case 3:
                    return "__mul";
                case 4:
                    return "__mod";
                case 5:
                    return "__pow";
                case 6:
                    return "__div";
                case 7:
                    return "__idiv";
                case 8:
                    return "__band";
                case 9:
                    return "__bor";
                case 10:
                    return "__bxor";
                case 11:
                    return "__bnot";
                case 12:
                    return "__shl";
                case 13:
                    return "__shr";
                case 14:
                    return "__unm";
                case 15:
                    return "__concat";
                case 16:
                    return "__len";
                case 17:
                    return "__eq";
                case 18:
                    return "__lt";
                case 19:
                    return "__le";
                case 20:
                    return "__index";
                case 21:
                    return "__newindex";
                case 22:
                    return "__call";
                case 23:
                    return "__close";
                case 24:
                    return "__gc";
                case 25:
                    return "__mode";
                case 26:
                    return "__name";
                case 27:
                    return "__pairs";
                case 28:
                    return "__tostring";
                default:
                    return null;
            }
        }

        private static bool TryGetStringConstructorArgument(
            AttributeData attribute,
            out string value
        )
        {
            value = null;
            if (attribute.ConstructorArguments.Length != 1)
            {
                return false;
            }

            object argumentValue = attribute.ConstructorArguments[0].Value;
            if (argumentValue != null && !(argumentValue is string))
            {
                return false;
            }

            value = argumentValue as string;
            return true;
        }

        private static bool IsValidLuaName(string value)
        {
            return !string.IsNullOrWhiteSpace(value);
        }

        private static bool IsValidStandardMetamethodKind(int kind)
        {
            return kind >= 1 && kind <= 28;
        }

        private static string FormatInvalidName(string value)
        {
            if (value == null)
            {
                return "<null>";
            }

            if (value.Length == 0)
            {
                return "<empty>";
            }

            return string.IsNullOrWhiteSpace(value) ? "<whitespace>" : value;
        }

        private static string FormatInvalidMetamethodKind(int kind)
        {
            return kind == 0 ? "Custom" : kind.ToString(CultureInfo.InvariantCulture);
        }

        private static bool IsNamedType(
            INamedTypeSymbol type,
            string namespaceName,
            string typeName
        )
        {
            return type.Name == typeName
                && type.ContainingNamespace.ToDisplayString() == namespaceName;
        }

        private static Location GetLocation(ISymbol symbol)
        {
            if (symbol.Locations.Length == 0)
            {
                return Location.None;
            }

            return symbol.Locations[0];
        }

        private readonly struct AttributeName
        {
            public AttributeName(string namespaceName, string typeName)
            {
                Namespace = namespaceName;
                TypeName = typeName;
            }

            /// <summary>
            /// Gets the namespace that contains the attribute type.
            /// </summary>
            public string Namespace { get; }

            /// <summary>
            /// Gets the CLR attribute type name.
            /// </summary>
            public string TypeName { get; }
        }

        private static class AttributeNames
        {
            public static readonly AttributeName LuaObject = new AttributeName(
                "NovaSharp",
                "LuaObjectAttribute"
            );

            public static readonly AttributeName LuaMember = new AttributeName(
                "NovaSharp",
                "LuaMemberAttribute"
            );

            public static readonly AttributeName LuaMetamethod = new AttributeName(
                "NovaSharp",
                "LuaMetamethodAttribute"
            );

            public static readonly AttributeName LuaIgnore = new AttributeName(
                "NovaSharp",
                "LuaIgnoreAttribute"
            );
        }

        private readonly struct AttributeSet
        {
            private AttributeSet(ImmutableArray<AttributeData> attributes)
            {
                Attributes = attributes;
                HasLuaMember = false;
                HasLuaMetamethod = false;
                HasLuaIgnore = false;

                foreach (AttributeData attribute in attributes)
                {
                    if (IsAttribute(attribute, AttributeNames.LuaMember))
                    {
                        HasLuaMember = true;
                    }
                    else if (IsAttribute(attribute, AttributeNames.LuaMetamethod))
                    {
                        HasLuaMetamethod = true;
                    }
                    else if (IsAttribute(attribute, AttributeNames.LuaIgnore))
                    {
                        HasLuaIgnore = true;
                    }
                }
            }

            /// <summary>
            /// Gets all attributes declared on the member.
            /// </summary>
            public ImmutableArray<AttributeData> Attributes { get; }

            /// <summary>
            /// Gets whether the member has <c>LuaMemberAttribute</c>.
            /// </summary>
            public bool HasLuaMember { get; }

            /// <summary>
            /// Gets whether the member has <c>LuaMetamethodAttribute</c>.
            /// </summary>
            public bool HasLuaMetamethod { get; }

            /// <summary>
            /// Gets whether the member has <c>LuaIgnoreAttribute</c>.
            /// </summary>
            public bool HasLuaIgnore { get; }

            public bool HasLuaInteropAttribute
            {
                get { return HasLuaMember || HasLuaMetamethod || HasLuaIgnore; }
            }

            /// <summary>
            /// Creates an attribute summary for a symbol.
            /// </summary>
            public static AttributeSet Create(ISymbol symbol)
            {
                return new AttributeSet(symbol.GetAttributes());
            }
        }
    }
}
