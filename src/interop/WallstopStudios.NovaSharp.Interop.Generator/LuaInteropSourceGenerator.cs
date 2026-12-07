namespace WallstopStudios.NovaSharp.Interop.Generator
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;
    using Microsoft.CodeAnalysis;
    using Microsoft.CodeAnalysis.CSharp;
    using Microsoft.CodeAnalysis.CSharp.Syntax;
    using Microsoft.CodeAnalysis.Text;

    /// <summary>
    /// Emits the first deterministic generated interop shape for valid LuaObject types.
    /// </summary>
    [Generator(LanguageNames.CSharp)]
    public sealed class LuaInteropSourceGenerator : IIncrementalGenerator
    {
        private const string LuaObjectMetadataName = "NovaSharp.LuaObjectAttribute";
        private const string GeneratedCodeTool = "WallstopStudios.NovaSharp.Interop.Generator";
        private const string GeneratedCodeVersion = "3.0.0";

        /// <inheritdoc />
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            IncrementalValuesProvider<LuaObjectModel> luaObjects = context
                .SyntaxProvider.ForAttributeWithMetadataName(
                    LuaObjectMetadataName,
                    static (node, _) => node is TypeDeclarationSyntax,
                    static (attributeContext, cancellationToken) =>
                        CreateModel(attributeContext, cancellationToken)
                )
                .Where(static model => model != null);

            context.RegisterSourceOutput(luaObjects, static (sourceContext, model) =>
                sourceContext.AddSource(
                    model.HintName,
                    SourceText.From(EmitSource(model), Encoding.UTF8)
                )
            );
        }

        private static LuaObjectModel CreateModel(
            GeneratorAttributeSyntaxContext context,
            System.Threading.CancellationToken cancellationToken
        )
        {
            INamedTypeSymbol type = context.TargetSymbol as INamedTypeSymbol;
            if (type == null || type.TypeParameters.Length > 0 || type.ContainingType != null)
            {
                return null;
            }

            TypeDeclarationSyntax declaration = null;
            foreach (SyntaxReference reference in type.DeclaringSyntaxReferences)
            {
                SyntaxNode syntax = reference.GetSyntax(cancellationToken);
                TypeDeclarationSyntax candidate = syntax as TypeDeclarationSyntax;
                if (candidate != null)
                {
                    declaration = candidate;
                    break;
                }
            }

            if (!CanGenerateCompanionPartial(type, declaration))
            {
                return null;
            }

            SortedDictionary<string, MemberModel> members = new SortedDictionary<
                string,
                MemberModel
            >(StringComparer.Ordinal);
            SortedDictionary<string, EnumModel> enums = new SortedDictionary<string, EnumModel>(
                StringComparer.Ordinal
            );
            bool isReferenceType = type.TypeKind == TypeKind.Class;
            Dictionary<string, List<ISymbol>> owners = new Dictionary<string, List<ISymbol>>(
                StringComparer.Ordinal
            );
            List<ISymbol> ignored = new List<ISymbol>();
            foreach (ISymbol member in type.GetMembers())
            {
                AddIgnored(ignored, member);
                AddLuaMember(members, enums, member, isReferenceType, null, owners);
            }

            // Members a base type binds are bound too. The most derived type that declares a
            // Lua name owns it, as C# virtual dispatch and hiding pick the most derived member,
            // and a base overload the owners neither override nor hide joins their overloads.
            // The analyzer reports NS0004 when an unrelated base member shares the name or an
            // overload's argument counts overlap, and NS0003 for a base member this type cannot
            // reach.
            InheritedScope scope = new InheritedScope(
                owners,
                members,
                ignored,
                context.SemanticModel.Compilation,
                type
            );
            for (
                INamedTypeSymbol baseType = type.BaseType;
                baseType != null && baseType.SpecialType != SpecialType.System_Object;
                baseType = baseType.BaseType
            )
            {
                SortedDictionary<string, MemberModel> levelMembers = new SortedDictionary<
                    string,
                    MemberModel
                >(StringComparer.Ordinal);
                Dictionary<string, List<ISymbol>> levelOwners = new Dictionary<
                    string,
                    List<ISymbol>
                >(StringComparer.Ordinal);
                foreach (ISymbol member in baseType.GetMembers())
                {
                    AddIgnored(ignored, member);
                    AddLuaMember(levelMembers, enums, member, isReferenceType, scope, levelOwners);
                }

                foreach (KeyValuePair<string, MemberModel> pair in levelMembers)
                {
                    members[pair.Key] = pair.Value;
                }

                foreach (KeyValuePair<string, List<ISymbol>> pair in levelOwners)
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

            string namespaceName = type.ContainingNamespace.IsGlobalNamespace
                ? string.Empty
                : type.ContainingNamespace.ToDisplayString();
            return new LuaObjectModel(
                namespaceName,
                GetTypeKeyword(type),
                type.Name,
                GetLuaObjectName(type),
                type.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat),
                ToArray(members),
                ToArray(enums, members.Keys)
            );
        }

        /// <summary>
        /// Adds a member's Lua bindings and records it in <paramref name="bound"/> under each Lua
        /// name it binds. For an inherited member, <paramref name="inherited"/> holds the Lua
        /// names more derived types own; the receiver is resolved only for a member that has a
        /// Lua name, because base types such as <c>MonoBehaviour</c> declare many others.
        /// </summary>
        private static void AddLuaMember(
            SortedDictionary<string, MemberModel> members,
            SortedDictionary<string, EnumModel> enums,
            ISymbol member,
            bool isReferenceType,
            InheritedScope inherited,
            Dictionary<string, List<ISymbol>> bound
        )
        {
            if (
                member.IsImplicitlyDeclared
                || HasAttribute(member, AttributeNames.LuaIgnore)
                || (inherited != null && IsHiddenByIgnored(member, inherited.Ignored))
            )
            {
                return;
            }

            string receiver = null;
            bool exposed = false;
            foreach (AttributeData attribute in member.GetAttributes())
            {
                string luaName = GetLuaName(member, attribute);
                if (luaName == null)
                {
                    continue;
                }

                MemberModel ownedGroup = null;
                List<ISymbol> owners;
                if (inherited != null && inherited.Owners.TryGetValue(luaName, out owners))
                {
                    if (
                        !JoinsInheritedOverloads(member, owners)
                        || !inherited.Members.TryGetValue(luaName, out ownedGroup)
                        || ownedGroup.BindingKind != MemberBindingKind.Method
                    )
                    {
                        continue;
                    }
                }

                if (receiver == null)
                {
                    receiver =
                        inherited == null
                            ? GetReceiver(member)
                            : GetInheritedReceiver(
                                inherited.Compilation,
                                inherited.BoundType,
                                member
                            );
                    if (receiver == null)
                    {
                        // The analyzer reports NS0003 for an inherited member the type cannot reach.
                        return;
                    }
                }

                exposed = true;
                MemberModel candidate = CreateMemberModel(
                    member,
                    luaName,
                    isReferenceType,
                    receiver
                );
                candidate.IsStatic = member.IsStatic;
                candidate.IsMetamethod = IsAttribute(attribute, AttributeNames.LuaMetamethod);
                AddOwner(bound, luaName, member);
                if (ownedGroup != null)
                {
                    // The analyzer reports NS0004 when the argument counts overlap.
                    if (candidate.BindingKind == MemberBindingKind.Method)
                    {
                        ownedGroup.TryAddOverload(candidate);
                    }

                    continue;
                }

                MemberModel existing;
                if (
                    !members.TryGetValue(luaName, out existing)
                    || candidate.BindingPriority > existing.BindingPriority
                )
                {
                    members[luaName] = candidate;
                }
                else if (
                    existing.BindingKind == MemberBindingKind.Method
                    && candidate.BindingKind == MemberBindingKind.Method
                )
                {
                    // Overloads Lua can tell apart by argument count share one name. The
                    // analyzer reports NS0004 for the rest, so dropping them here is safe.
                    existing.TryAddOverload(candidate);
                }
            }

            if (exposed)
            {
                AddReferencedEnums(member, enums);
            }
        }

        /// <summary>
        /// Whether an inherited <paramref name="member"/> joins the overloads that more derived
        /// <paramref name="owners"/> bind under its Lua name: it must be a method that shares an
        /// owner's C# name, as C# overloads do, and no owner may override or hide it by declaring
        /// the same parameter list. Any other member under an owned name is superseded (an owner
        /// shares its C# name) or collides with the owners (NS0004).
        /// </summary>
        internal static bool JoinsInheritedOverloads(ISymbol member, List<ISymbol> owners)
        {
            IMethodSymbol method = member as IMethodSymbol;
            if (method == null)
            {
                return false;
            }

            bool sharesName = false;
            foreach (ISymbol owner in owners)
            {
                IMethodSymbol ownerMethod = owner as IMethodSymbol;
                if (ownerMethod == null)
                {
                    if (owner.Name == method.Name)
                    {
                        return false;
                    }

                    continue;
                }

                if (ownerMethod.Name != method.Name)
                {
                    continue;
                }

                if (HasSameParameters(ownerMethod, method))
                {
                    return false;
                }

                sharesName = true;
            }

            return sharesName;
        }

        private static bool HasSameParameters(IMethodSymbol left, IMethodSymbol right)
        {
            // Generic arity is part of a C# method signature: Run<T>(int) does not hide Run(int).
            if (left.Arity != right.Arity || left.Parameters.Length != right.Parameters.Length)
            {
                return false;
            }

            for (int i = 0; i < left.Parameters.Length; i++)
            {
                if (
                    left.Parameters[i].RefKind != right.Parameters[i].RefKind
                    || !SymbolEqualityComparer.Default.Equals(
                        left.Parameters[i].Type,
                        right.Parameters[i].Type
                    )
                )
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Records that <paramref name="member"/> is bound under <paramref name="luaName"/>.
        /// </summary>
        internal static void AddOwner(
            Dictionary<string, List<ISymbol>> owners,
            string luaName,
            ISymbol member
        )
        {
            List<ISymbol> symbols;
            if (!owners.TryGetValue(luaName, out symbols))
            {
                symbols = new List<ISymbol>();
                owners.Add(luaName, symbols);
            }

            symbols.Add(member);
        }

        /// <summary>
        /// Records a member marked <c>[LuaIgnore]</c>, which removes the inherited bindings it
        /// overrides or hides.
        /// </summary>
        internal static void AddIgnored(List<ISymbol> ignored, ISymbol member)
        {
            if (!member.IsImplicitlyDeclared && HasAttribute(member, AttributeNames.LuaIgnore))
            {
                ignored.Add(member);
            }
        }

        /// <summary>
        /// Whether a more derived <c>[LuaIgnore]</c> member overrides or hides
        /// <paramref name="member"/>: it shares the C# name and, when both are methods, the
        /// parameter list. Binding the base member would let Lua reach the ignored override
        /// through virtual dispatch.
        /// </summary>
        internal static bool IsHiddenByIgnored(ISymbol member, List<ISymbol> ignored)
        {
            IMethodSymbol method = member as IMethodSymbol;
            foreach (ISymbol other in ignored)
            {
                if (other.Name != member.Name)
                {
                    continue;
                }

                IMethodSymbol otherMethod = other as IMethodSymbol;
                if (method == null || otherMethod == null || HasSameParameters(method, otherMethod))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// What binding an inherited member needs: the Lua names and member groups more derived
        /// types own, and the <c>[LuaObject]</c> type whose generated code reaches the member.
        /// </summary>
        private sealed class InheritedScope
        {
            public InheritedScope(
                Dictionary<string, List<ISymbol>> owners,
                SortedDictionary<string, MemberModel> members,
                List<ISymbol> ignored,
                Compilation compilation,
                INamedTypeSymbol boundType
            )
            {
                Owners = owners;
                Members = members;
                Ignored = ignored;
                Compilation = compilation;
                BoundType = boundType;
            }

            /// <summary>Gets the members more derived types bind, by Lua name.</summary>
            public Dictionary<string, List<ISymbol>> Owners { get; }

            /// <summary>Gets the member groups more derived types bind, by Lua name.</summary>
            public SortedDictionary<string, MemberModel> Members { get; }

            /// <summary>Gets the <c>[LuaIgnore]</c> members of more derived types.</summary>
            public List<ISymbol> Ignored { get; }

            /// <summary>Gets the compilation that resolves member accessibility.</summary>
            public Compilation Compilation { get; }

            /// <summary>Gets the <c>[LuaObject]</c> type whose generated code binds the member.</summary>
            public INamedTypeSymbol BoundType { get; }
        }

        /// <summary>
        /// Gets the expression generated code in <paramref name="type"/> uses to reach a member
        /// it inherits, or <c>null</c> when it cannot reach the member.
        /// </summary>
        /// <remarks>
        /// An instance member is reached through a cast to its declaring type, so C# looks it up
        /// there and a derived member that hides it or adds overloads cannot capture the call;
        /// virtual calls still dispatch to the most derived override. A protected member cannot
        /// be reached through a base-typed expression, so it uses the bound instance, which is
        /// exact only while no type between the two declares another member of that name.
        /// </remarks>
        internal static string GetInheritedReceiver(
            Compilation compilation,
            INamedTypeSymbol type,
            ISymbol member
        )
        {
            INamedTypeSymbol declaringType = member.ContainingType;
            if (member.IsStatic)
            {
                return compilation.IsSymbolAccessibleWithin(member, type)
                    ? GetTypeSyntax(declaringType)
                    : null;
            }

            if (compilation.IsSymbolAccessibleWithin(member, type, declaringType))
            {
                return "((" + GetTypeSyntax(declaringType) + ")instance)";
            }

            if (!compilation.IsSymbolAccessibleWithin(member, type, type))
            {
                return null;
            }

            IMethodSymbol method = member as IMethodSymbol;

            for (
                INamedTypeSymbol between = type;
                between != null && !SymbolEqualityComparer.Default.Equals(between, declaringType);
                between = between.BaseType
            )
            {
                foreach (ISymbol other in between.GetMembers(member.Name))
                {
                    // C# name lookup from the bound type skips members it cannot access, and
                    // overload resolution skips a method that cannot take the generated call's
                    // arguments (one per parameter of the bound method).
                    IMethodSymbol otherMethod = other as IMethodSymbol;
                    if (
                        other.IsOverride
                        || !compilation.IsSymbolAccessibleWithin(other, type)
                        || (
                            method != null
                            && otherMethod != null
                            && !AcceptsArgumentCount(otherMethod, method.Parameters.Length)
                        )
                    )
                    {
                        continue;
                    }

                    return null;
                }
            }

            return "instance";
        }

        private static bool HasExplicitCreateLuaValue(INamedTypeSymbol type)
        {
            foreach (ISymbol member in type.GetMembers())
            {
                IMethodSymbol method = member as IMethodSymbol;
                if (method == null)
                {
                    continue;
                }

                foreach (IMethodSymbol implemented in method.ExplicitInterfaceImplementations)
                {
                    if (
                        implemented.Name == "CreateLuaValue"
                        && implemented.ContainingType.ToDisplayString() == "NovaSharp.ILuaObject"
                    )
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool CanGenerateCompanionPartial(
            INamedTypeSymbol type,
            TypeDeclarationSyntax declaration
        )
        {
            if (declaration == null)
            {
                return false;
            }

            if (
                !(declaration is ClassDeclarationSyntax)
                && !(declaration is StructDeclarationSyntax)
                && !(declaration is RecordDeclarationSyntax)
            )
            {
                return false;
            }

            if (type.TypeKind != TypeKind.Class && type.TypeKind != TypeKind.Struct)
            {
                return false;
            }

            // A static class cannot implement ILuaObject, and a hand-written explicit
            // CreateLuaValue would duplicate the generated one; the analyzer reports NS0003.
            if (type.IsStatic || HasExplicitCreateLuaValue(type))
            {
                return false;
            }

            return declaration.Modifiers.Any(SyntaxKind.PartialKeyword);
        }

        private static string GetTypeKeyword(INamedTypeSymbol type)
        {
            if (type.IsRecord)
            {
                return type.TypeKind == TypeKind.Struct ? "record struct" : "record";
            }

            return type.TypeKind == TypeKind.Struct ? "struct" : "class";
        }

        private static void AddReferencedEnums(
            ISymbol member,
            SortedDictionary<string, EnumModel> enums
        )
        {
            IFieldSymbol field = member as IFieldSymbol;
            if (field != null)
            {
                AddEnumType(field.Type, enums);
                return;
            }

            IPropertySymbol property = member as IPropertySymbol;
            if (property != null)
            {
                AddEnumType(property.Type, enums);
                foreach (IParameterSymbol parameter in property.Parameters)
                {
                    AddEnumType(parameter.Type, enums);
                }

                return;
            }

            IMethodSymbol method = member as IMethodSymbol;
            if (method != null)
            {
                if (!method.ReturnsVoid)
                {
                    AddEnumType(method.ReturnType, enums);
                }

                foreach (IParameterSymbol parameter in method.Parameters)
                {
                    AddEnumType(parameter.Type, enums);
                }
            }
        }

        private static void AddEnumType(ITypeSymbol type, SortedDictionary<string, EnumModel> enums)
        {
            if (type == null || type.TypeKind != TypeKind.Enum)
            {
                return;
            }

            INamedTypeSymbol enumType = type as INamedTypeSymbol;
            if (enumType == null || HasAttribute(enumType, AttributeNames.LuaIgnore))
            {
                return;
            }

            string displayName = enumType.ToDisplayString(
                SymbolDisplayFormat.CSharpErrorMessageFormat
            );
            if (enums.ContainsKey(displayName))
            {
                return;
            }

            List<EnumMemberModel> members = new List<EnumMemberModel>();
            foreach (ISymbol member in enumType.GetMembers())
            {
                IFieldSymbol field = member as IFieldSymbol;
                if (
                    field == null
                    || field.IsImplicitlyDeclared
                    || !field.HasConstantValue
                    || HasAttribute(field, AttributeNames.LuaIgnore)
                )
                {
                    continue;
                }

                members.Add(new EnumMemberModel(field.Name, CreateLuaValueExpression(field)));
            }

            enums.Add(displayName, new EnumModel(displayName, enumType.Name, members.ToArray()));
        }

        /// <summary>
        /// Whether generated code supports <paramref name="member"/>'s shape. The analyzer
        /// uses it for inherited members declared in referenced assemblies, whose own
        /// declarations it never analyzes.
        /// </summary>
        internal static bool CanBindMember(ISymbol member, string luaName, bool isReferenceType)
        {
            // Metadata does not mark async methods, so an `async void` one is recognized by
            // its state machine; Lua would get nil before it finished and never see its errors.
            IMethodSymbol method = member as IMethodSymbol;
            if (method != null && method.ReturnsVoid && HasAsyncStateMachine(method))
            {
                return false;
            }

            return CreateMemberModel(member, luaName, isReferenceType, "instance").BindingKind
                != MemberBindingKind.Unsupported;
        }

        private static bool HasAsyncStateMachine(IMethodSymbol method)
        {
            foreach (AttributeData attribute in method.GetAttributes())
            {
                if (
                    attribute.AttributeClass != null
                    && attribute.AttributeClass.ToDisplayString()
                        == "System.Runtime.CompilerServices.AsyncStateMachineAttribute"
                )
                {
                    return true;
                }
            }

            return false;
        }

        private static bool AcceptsArgumentCount(IMethodSymbol method, int count)
        {
            int parameterCount = method.Parameters.Length;
            bool hasParams = parameterCount > 0 && method.Parameters[parameterCount - 1].IsParams;
            int required = 0;
            foreach (IParameterSymbol parameter in method.Parameters)
            {
                if (!parameter.IsOptional && !parameter.IsParams)
                {
                    required++;
                }
            }

            return count >= required && (count <= parameterCount || hasParams);
        }

        private static MemberModel CreateMemberModel(
            ISymbol member,
            string luaName,
            bool isReferenceType,
            string receiver
        )
        {
            IMethodSymbol method = member as IMethodSymbol;
            if (method != null)
            {
                return CreateMethodMemberModel(method, luaName, isReferenceType, receiver);
            }

            IPropertySymbol property = member as IPropertySymbol;
            if (property != null)
            {
                return CreatePropertyMemberModel(property, luaName, isReferenceType, receiver);
            }

            IFieldSymbol field = member as IFieldSymbol;
            if (field != null)
            {
                return CreateFieldMemberModel(field, luaName, isReferenceType, receiver);
            }

            return MemberModel.Unsupported(luaName);
        }

        private static MemberModel CreateMethodMemberModel(
            IMethodSymbol method,
            string luaName,
            bool isReferenceType,
            string receiver
        )
        {
            if (!CanEmitMethod(method, isReferenceType))
            {
                return MemberModel.Unsupported(luaName);
            }

            ParameterModel[] parameters = new ParameterModel[method.Parameters.Length];
            for (int i = 0; i < method.Parameters.Length; i++)
            {
                IParameterSymbol parameter = method.Parameters[i];
                TypeModel parameterType = CreateTypeModel(parameter.Type);
                if (!parameterType.IsSupported)
                {
                    return MemberModel.Unsupported(luaName);
                }

                parameters[i] = new ParameterModel(
                    parameterType,
                    parameter.IsOptional
                        ? CreateDefaultValueExpression(parameter, parameterType)
                        : null
                );
            }

            TypeModel returnType = method.ReturnsVoid
                ? TypeModel.Unsupported
                : CreateTypeModel(method.ReturnType);
            if (!method.ReturnsVoid && !returnType.IsSupportedReturn)
            {
                return MemberModel.Unsupported(luaName);
            }

            return new MemberModel(
                luaName,
                MemberBindingKind.Method,
                isDispatchable: true,
                EscapeIdentifier(method.Name),
                parameters,
                method.ReturnsVoid,
                returnType,
                canRead: false,
                canWrite: false,
                receiver
            );
        }

        private static MemberModel CreatePropertyMemberModel(
            IPropertySymbol property,
            string luaName,
            bool isReferenceType,
            string receiver
        )
        {
            if (
                property.Parameters.Length != 0
                || property.RefKind != RefKind.None
                || property.ExplicitInterfaceImplementations.Length != 0
            )
            {
                return MemberModel.Unsupported(luaName);
            }

            TypeModel propertyType = CreateTypeModel(property.Type);
            if (!propertyType.IsSupportedReturn)
            {
                return MemberModel.Unsupported(luaName);
            }

            bool canRead = HasLuaVisibleAccessor(property, setter: false);
            // A static member has no copied receiver, so value types can write it too.
            bool canWrite =
                (isReferenceType || property.IsStatic)
                && HasLuaVisibleAccessor(property, setter: true);
            if (!canRead && !canWrite)
            {
                return MemberModel.Unsupported(luaName);
            }

            return new MemberModel(
                luaName,
                MemberBindingKind.Property,
                isDispatchable: true,
                EscapeIdentifier(property.Name),
                Array.Empty<ParameterModel>(),
                returnsVoid: false,
                propertyType,
                canRead,
                canWrite,
                receiver
            );
        }

        private static MemberModel CreateFieldMemberModel(
            IFieldSymbol field,
            string luaName,
            bool isReferenceType,
            string receiver
        )
        {
            TypeModel fieldType = CreateTypeModel(field.Type);
            if (!fieldType.IsSupportedReturn)
            {
                return MemberModel.Unsupported(luaName);
            }

            return new MemberModel(
                luaName,
                MemberBindingKind.Field,
                isDispatchable: true,
                EscapeIdentifier(field.Name),
                Array.Empty<ParameterModel>(),
                returnsVoid: false,
                fieldType,
                canRead: true,
                canWrite: (isReferenceType || field.IsStatic)
                    && !field.IsReadOnly
                    && !field.IsConst,
                receiver
            );
        }

        /// <summary>
        /// Creates the C# expression for an optional parameter's default value. Roslyn reports
        /// the constant the C# compiler would pass, so the binding matches a C# call that omits
        /// the argument, including <c>null</c>, enum, and <c>default(T)</c> defaults.
        /// </summary>
        private static string CreateDefaultValueExpression(
            IParameterSymbol parameter,
            TypeModel type
        )
        {
            object value = parameter.HasExplicitDefaultValue
                ? parameter.ExplicitDefaultValue
                : null;
            if (value == null)
            {
                return string.Concat("default(", type.CodeType, ")");
            }

            return string.Concat("((", type.CodeType, ")(", FormatConstant(value), "))");
        }

        private static string FormatConstant(object value)
        {
            switch (value)
            {
                case bool boolean:
                    return boolean ? "true" : "false";
                case string text:
                    StringBuilder builder = new StringBuilder(text.Length + 3);
                    AppendStringLiteral(builder, text);
                    return builder.ToString();
                case double number:
                    if (double.IsNaN(number))
                    {
                        return "global::System.Double.NaN";
                    }

                    if (double.IsInfinity(number))
                    {
                        return number > 0
                            ? "global::System.Double.PositiveInfinity"
                            : "global::System.Double.NegativeInfinity";
                    }

                    if (number == 0d && 1d / number < 0d)
                    {
                        // .NET Framework formats negative zero as "0".
                        return "-0D";
                    }

                    string doubleText = number.ToString("R", CultureInfo.InvariantCulture);
                    if (double.Parse(doubleText, CultureInfo.InvariantCulture) != number)
                    {
                        // .NET Framework's "R" does not always round-trip; G17 does.
                        doubleText = number.ToString("G17", CultureInfo.InvariantCulture);
                    }

                    return string.Concat(doubleText, "D");
                case float number:
                    if (float.IsNaN(number))
                    {
                        return "global::System.Single.NaN";
                    }

                    if (float.IsInfinity(number))
                    {
                        return number > 0
                            ? "global::System.Single.PositiveInfinity"
                            : "global::System.Single.NegativeInfinity";
                    }

                    if (number == 0f && 1f / number < 0f)
                    {
                        return "-0F";
                    }

                    string singleText = number.ToString("R", CultureInfo.InvariantCulture);
                    if (float.Parse(singleText, CultureInfo.InvariantCulture) != number)
                    {
                        singleText = number.ToString("G9", CultureInfo.InvariantCulture);
                    }

                    return string.Concat(singleText, "F");
                case long number:
                    return string.Concat(number.ToString(CultureInfo.InvariantCulture), "L");
                case ulong number:
                    return string.Concat(number.ToString(CultureInfo.InvariantCulture), "UL");
                case uint number:
                    return string.Concat(number.ToString(CultureInfo.InvariantCulture), "U");
                case IFormattable number:
                    // sbyte, byte, short, ushort, and int fit an int literal.
                    return number.ToString(null, CultureInfo.InvariantCulture);
                default:
                    throw new InvalidOperationException(
                        string.Concat(
                            "Unsupported optional parameter default of type ",
                            value.GetType().FullName,
                            "."
                        )
                    );
            }
        }

        /// <summary>
        /// Gets the expression generated dispatch uses to reach a member: the bound instance, or
        /// the containing type for static and const members, which every bound value shares.
        /// </summary>
        private static string GetReceiver(ISymbol member)
        {
            return member.IsStatic ? GetTypeSyntax(member.ContainingType) : "instance";
        }

        /// <summary>
        /// Whether Lua can use a property's getter or setter. An override may declare one
        /// accessor and inherit the other, which C# callers still use, so the search follows
        /// the overridden properties to the one that declares the accessor.
        /// </summary>
        internal static bool HasLuaVisibleAccessor(IPropertySymbol property, bool setter)
        {
            for (
                IPropertySymbol current = property;
                current != null;
                current = current.OverriddenProperty
            )
            {
                IMethodSymbol accessor = setter ? current.SetMethod : current.GetMethod;
                if (accessor != null)
                {
                    return IsLuaVisibleAccessor(current, accessor)
                        && !(setter && accessor.IsInitOnly);
                }
            }

            return false;
        }

        private static bool IsLuaVisibleAccessor(IPropertySymbol property, IMethodSymbol accessor)
        {
            // An accessor with its own narrower modifier, such as `private set`, stays
            // hidden from Lua even though the generated partial could call it.
            return accessor != null
                && accessor.DeclaredAccessibility == property.DeclaredAccessibility;
        }

        private static bool CanEmitMethod(IMethodSymbol method, bool isReferenceType)
        {
            if (method.MethodKind != MethodKind.Ordinary || method.IsGenericMethod)
            {
                return false;
            }

            if (method.RefKind != RefKind.None)
            {
                return false;
            }

            if (!isReferenceType && !method.IsStatic && !method.IsReadOnly)
            {
                return false;
            }

            if (IsAsyncReturnType(method.ReturnType))
            {
                return false;
            }

            foreach (IParameterSymbol parameter in method.Parameters)
            {
                if (parameter.RefKind != RefKind.None)
                {
                    return false;
                }
            }

            // Struct instances are captured by value, so non-readonly methods would mutate
            // a copy and changes would not persist across calls. Only dispatch readonly methods.
            INamedTypeSymbol containingType = method.ContainingType;
            if (
                !method.IsStatic
                && containingType != null
                && containingType.TypeKind == TypeKind.Struct
                && !method.IsReadOnly
            )
            {
                return false;
            }

            return true;
        }

        private static TypeModel CreateTypeModel(ITypeSymbol type)
        {
            if (type == null)
            {
                return TypeModel.Unsupported;
            }

            switch (type.SpecialType)
            {
                case SpecialType.System_Boolean:
                    return new TypeModel(LuaInteropTypeKind.Boolean, GetTypeSyntax(type));
                case SpecialType.System_Byte:
                    return new TypeModel(LuaInteropTypeKind.Byte, GetTypeSyntax(type));
                case SpecialType.System_Double:
                    return new TypeModel(LuaInteropTypeKind.Double, GetTypeSyntax(type));
                case SpecialType.System_Int16:
                    return new TypeModel(LuaInteropTypeKind.Int16, GetTypeSyntax(type));
                case SpecialType.System_Int32:
                    return new TypeModel(LuaInteropTypeKind.Int32, GetTypeSyntax(type));
                case SpecialType.System_Int64:
                    return new TypeModel(LuaInteropTypeKind.Int64, GetTypeSyntax(type));
                case SpecialType.System_SByte:
                    return new TypeModel(LuaInteropTypeKind.SByte, GetTypeSyntax(type));
                case SpecialType.System_Single:
                    return new TypeModel(LuaInteropTypeKind.Single, GetTypeSyntax(type));
                case SpecialType.System_String:
                    return new TypeModel(LuaInteropTypeKind.String, GetTypeSyntax(type));
                case SpecialType.System_UInt16:
                    return new TypeModel(LuaInteropTypeKind.UInt16, GetTypeSyntax(type));
                case SpecialType.System_UInt32:
                    return new TypeModel(LuaInteropTypeKind.UInt32, GetTypeSyntax(type));
                case SpecialType.System_UInt64:
                    return new TypeModel(LuaInteropTypeKind.UInt64, GetTypeSyntax(type));
            }

            INamedTypeSymbol namedType = type as INamedTypeSymbol;
            if (namedType == null)
            {
                return TypeModel.Unsupported;
            }

            if (type.TypeKind == TypeKind.Enum)
            {
                ITypeSymbol underlyingType = namedType.EnumUnderlyingType;
                if (underlyingType == null)
                {
                    return TypeModel.Unsupported;
                }

                return new TypeModel(
                    LuaInteropTypeKind.Enum,
                    GetTypeSyntax(type),
                    IsUnsignedEnumUnderlyingType(underlyingType),
                    GetTypeSyntax(underlyingType)
                );
            }

            if (IsNamedType(namedType, "NovaSharp", "LuaValue"))
            {
                return new TypeModel(LuaInteropTypeKind.LuaValue, GetTypeSyntax(type));
            }

            if (IsNamedType(namedType, "NovaSharp", "LuaTable"))
            {
                return new TypeModel(LuaInteropTypeKind.LuaTable, GetTypeSyntax(type));
            }

            if (IsNamedType(namedType, "NovaSharp", "LuaFunction"))
            {
                return new TypeModel(LuaInteropTypeKind.LuaFunction, GetTypeSyntax(type));
            }

            if (IsNamedType(namedType, "NovaSharp", "LuaCoroutine"))
            {
                return new TypeModel(LuaInteropTypeKind.LuaCoroutine, GetTypeSyntax(type));
            }

            if (IsBindableObjectType(namedType))
            {
                return new TypeModel(
                    LuaInteropTypeKind.LuaObject,
                    GetTypeSyntax(type),
                    objectLuaName: GetLuaObjectName(namedType)
                );
            }

            return TypeModel.Unsupported;
        }

        /// <summary>
        /// Whether a parameter or return type is a <c>[LuaObject]</c> type that implements
        /// <c>ILuaObject</c>: in metadata it must already do so, and in source the generator
        /// adds the interface to the companion partial.
        /// </summary>
        /// <summary>
        /// Whether a metatable key is one a bound value never consults as a function: members
        /// serve <c>__index</c> and <c>__newindex</c>, the host GC owns lifetime (<c>__gc</c>,
        /// <c>__mode</c>), and <c>__name</c> is a string.
        /// </summary>
        internal static bool IsUnreachableMetamethod(string name)
        {
            // Lua requests only "__"-prefixed events; an ordinary name belongs on [LuaMember].
            if (name != null && !name.StartsWith("__", StringComparison.Ordinal))
            {
                return true;
            }

            switch (name)
            {
                case "__index":
                case "__newindex":
                case "__gc":
                case "__mode":
                case "__name":
                    return true;
                default:
                    return false;
            }
        }

        internal static bool IsBindableObjectType(INamedTypeSymbol type)
        {
            if (!HasAttribute(type, AttributeNames.LuaObject))
            {
                return false;
            }

            foreach (INamedTypeSymbol implemented in type.AllInterfaces)
            {
                if (IsNamedType(implemented, "NovaSharp", "ILuaObject"))
                {
                    return true;
                }
            }

            if (type.TypeParameters.Length > 0 || type.ContainingType != null || type.IsStatic)
            {
                return false;
            }

            foreach (SyntaxReference reference in type.DeclaringSyntaxReferences)
            {
                if (
                    reference.GetSyntax() is TypeDeclarationSyntax declaration
                    && CanGenerateCompanionPartial(type, declaration)
                )
                {
                    return true;
                }
            }

            return false;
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

        private static string GetTypeSyntax(ITypeSymbol type)
        {
            return type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        }

        private static string EscapeIdentifier(string name)
        {
            if (
                SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None
                || SyntaxFacts.GetContextualKeywordKind(name) != SyntaxKind.None
            )
            {
                return string.Concat("@", name);
            }

            return name;
        }

        private static MemberModel[] ToArray(SortedDictionary<string, MemberModel> values)
        {
            MemberModel[] result = new MemberModel[values.Count];
            int index = 0;
            foreach (KeyValuePair<string, MemberModel> pair in values)
            {
                result[index++] = pair.Value;
            }

            return result;
        }

        private static EnumModel[] ToArray(
            SortedDictionary<string, EnumModel> values,
            ICollection<string> reservedNames
        )
        {
            Dictionary<string, int> tableNameCounts = new Dictionary<string, int>(
                StringComparer.Ordinal
            );
            HashSet<string> usedNames = new HashSet<string>(reservedNames, StringComparer.Ordinal);
            foreach (KeyValuePair<string, EnumModel> pair in values)
            {
                IncrementCount(tableNameCounts, pair.Value.TableName);
            }

            EnumModel[] result = new EnumModel[values.Count];
            int index = 0;
            foreach (KeyValuePair<string, EnumModel> pair in values)
            {
                EnumModel value = pair.Value;
                string tableName = CreateUniqueEnumTableName(value, tableNameCounts, usedNames);
                result[index++] = new EnumModel(value.DisplayName, tableName, value.Members);
            }

            return result;
        }

        private static string CreateUniqueEnumTableName(
            EnumModel value,
            Dictionary<string, int> tableNameCounts,
            HashSet<string> usedNames
        )
        {
            string tableName =
                tableNameCounts[value.TableName] > 1 || usedNames.Contains(value.TableName)
                    ? value.DisplayName
                    : value.TableName;
            if (usedNames.Add(tableName))
            {
                return tableName;
            }

            string prefix = string.Concat("enum:", value.DisplayName);
            tableName = prefix;
            int suffix = 2;
            while (!usedNames.Add(tableName))
            {
                tableName = string.Concat(
                    prefix,
                    "#",
                    suffix.ToString(CultureInfo.InvariantCulture)
                );
                suffix++;
            }

            return tableName;
        }

        private static void IncrementCount(Dictionary<string, int> values, string key)
        {
            if (values.TryGetValue(key, out int count))
            {
                values[key] = count + 1;
                return;
            }

            values.Add(key, 1);
        }

        private static string CreateLuaValueExpression(IFieldSymbol field)
        {
            INamedTypeSymbol enumType = field.ContainingType;
            if (enumType == null || enumType.EnumUnderlyingType == null)
            {
                return "global::NovaSharp.LuaValue.Nil";
            }

            object value = field.ConstantValue;
            if (IsUnsignedEnumUnderlyingType(enumType.EnumUnderlyingType))
            {
                ulong unsignedValue = Convert.ToUInt64(value, CultureInfo.InvariantCulture);
                if (unsignedValue <= long.MaxValue)
                {
                    return string.Concat(
                        "global::NovaSharp.LuaValue.FromInteger(",
                        unsignedValue.ToString(CultureInfo.InvariantCulture),
                        "L)"
                    );
                }

                return string.Concat(
                    "global::NovaSharp.LuaValue.FromNumber(",
                    unsignedValue.ToString(CultureInfo.InvariantCulture),
                    "d)"
                );
            }

            long signedValue = Convert.ToInt64(value, CultureInfo.InvariantCulture);
            if (signedValue == long.MinValue)
            {
                return "global::NovaSharp.LuaValue.FromInteger(global::System.Int64.MinValue)";
            }

            return string.Concat(
                "global::NovaSharp.LuaValue.FromInteger(",
                signedValue.ToString(CultureInfo.InvariantCulture),
                "L)"
            );
        }

        private static bool IsUnsignedEnumUnderlyingType(ITypeSymbol type)
        {
            switch (type.SpecialType)
            {
                case SpecialType.System_Byte:
                case SpecialType.System_UInt16:
                case SpecialType.System_UInt32:
                case SpecialType.System_UInt64:
                    return true;
                default:
                    return false;
            }
        }

        private static string EmitSource(LuaObjectModel model)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("// <auto-generated />");
            if (model.NamespaceName.Length > 0)
            {
                builder.Append("namespace ");
                builder.AppendLine(model.NamespaceName);
                builder.AppendLine("{");
                builder.Append("    ");
            }

            builder.Append("partial ");
            builder.Append(model.TypeKeyword);
            builder.Append(' ');
            builder.Append(model.TypeName);
            builder.AppendLine(" : global::NovaSharp.ILuaObject");
            builder.Append(model.NamespaceName.Length > 0 ? "    {" : "{");
            builder.AppendLine();
            AppendGeneratedRegistrationMethod(builder, model);
            builder.AppendLine();
            AppendGeneratedLuaType(builder, model);
            if (NeedsUnsignedReturnHelper(model))
            {
                AppendUnsignedReturnHelper(builder, model);
            }

            if (NeedsUnsignedArgumentHelper(model))
            {
                AppendUnsignedArgumentHelper(builder, model);
            }

            AppendGeneratedCodeAttribute(builder, model.NamespaceName.Length > 0 ? 2 : 1);
            AppendIndent(builder, model.NamespaceName.Length > 0 ? 2 : 1);
            builder.AppendLine("private static string __NovaSharpGeneratedManifest");
            AppendIndent(builder, model.NamespaceName.Length > 0 ? 2 : 1);
            builder.AppendLine("{");
            AppendIndent(builder, model.NamespaceName.Length > 0 ? 3 : 2);
            builder.AppendLine("get");
            AppendIndent(builder, model.NamespaceName.Length > 0 ? 3 : 2);
            builder.AppendLine("{");
            AppendIndent(builder, model.NamespaceName.Length > 0 ? 4 : 3);
            builder.Append("return ");
            AppendStringLiteral(builder, CreateManifest(model));
            builder.AppendLine(";");
            AppendIndent(builder, model.NamespaceName.Length > 0 ? 3 : 2);
            builder.AppendLine("}");
            AppendIndent(builder, model.NamespaceName.Length > 0 ? 2 : 1);
            builder.AppendLine("}");
            builder.Append(model.NamespaceName.Length > 0 ? "    }" : "}");
            builder.AppendLine();
            if (model.NamespaceName.Length > 0)
            {
                builder.AppendLine("}");
            }

            return builder.ToString();
        }

        private static bool NeedsUnsignedReturnHelper(LuaObjectModel model)
        {
            foreach (MemberModel member in model.Members)
            {
                if (!member.IsDispatchable)
                {
                    continue;
                }

                foreach (MemberModel overload in member.Overloads)
                {
                    if (!overload.ReturnsVoid && NeedsUnsignedArgumentRead(overload.ReturnType))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool NeedsUnsignedArgumentHelper(LuaObjectModel model)
        {
            foreach (MemberModel member in model.Members)
            {
                if (!member.IsDispatchable)
                {
                    continue;
                }

                if (member.BindingKind != MemberBindingKind.Method)
                {
                    if (member.CanWrite && NeedsUnsignedArgumentRead(member.ReturnType))
                    {
                        return true;
                    }

                    continue;
                }

                foreach (MemberModel overload in member.Overloads)
                {
                    foreach (ParameterModel parameter in overload.Parameters)
                    {
                        if (NeedsUnsignedArgumentRead(parameter.Type))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }

        private static bool NeedsUnsignedArgumentRead(TypeModel type)
        {
            return type.Kind == LuaInteropTypeKind.UInt64
                || (type.Kind == LuaInteropTypeKind.Enum && type.IsUnsigned);
        }

        private static void AppendUnsignedReturnHelper(StringBuilder builder, LuaObjectModel model)
        {
            int memberIndent = model.NamespaceName.Length > 0 ? 2 : 1;
            int bodyIndent = model.NamespaceName.Length > 0 ? 3 : 2;

            AppendGeneratedCodeAttribute(builder, memberIndent);
            AppendIndent(builder, memberIndent);
            builder.AppendLine(
                "private static global::NovaSharp.LuaValue __NovaSharpGeneratedToLuaValue(ulong value)"
            );
            AppendIndent(builder, memberIndent);
            builder.AppendLine("{");
            AppendIndent(builder, bodyIndent);
            builder.AppendLine("if (value <= (ulong)global::System.Int64.MaxValue)");
            AppendIndent(builder, bodyIndent);
            builder.AppendLine("{");
            AppendIndent(builder, bodyIndent + 1);
            builder.AppendLine("return global::NovaSharp.LuaValue.FromInteger((long)value);");
            AppendIndent(builder, bodyIndent);
            builder.AppendLine("}");
            builder.AppendLine();
            AppendIndent(builder, bodyIndent);
            builder.AppendLine("return global::NovaSharp.LuaValue.FromNumber((double)value);");
            AppendIndent(builder, memberIndent);
            builder.AppendLine("}");
            builder.AppendLine();
        }

        private static void AppendUnsignedArgumentHelper(
            StringBuilder builder,
            LuaObjectModel model
        )
        {
            int memberIndent = model.NamespaceName.Length > 0 ? 2 : 1;
            int bodyIndent = model.NamespaceName.Length > 0 ? 3 : 2;

            AppendGeneratedCodeAttribute(builder, memberIndent);
            AppendIndent(builder, memberIndent);
            builder.AppendLine(
                "private static ulong __NovaSharpGeneratedReadUInt64(global::NovaSharp.LuaValue value)"
            );
            AppendIndent(builder, memberIndent);
            builder.AppendLine("{");
            AppendIndent(builder, bodyIndent);
            builder.AppendLine("if (value.Kind == global::NovaSharp.LuaKind.Integer)");
            AppendIndent(builder, bodyIndent);
            builder.AppendLine("{");
            AppendIndent(builder, bodyIndent + 1);
            builder.AppendLine("return checked((ulong)value.AsInteger());");
            AppendIndent(builder, bodyIndent);
            builder.AppendLine("}");
            builder.AppendLine();
            AppendIndent(builder, bodyIndent);
            builder.AppendLine("double number = value.AsNumber();");
            AppendIndent(builder, bodyIndent);
            builder.AppendLine(
                "if (number < 0d || number >= 18446744073709551616d || number != global::System.Math.Truncate(number))"
            );
            AppendIndent(builder, bodyIndent);
            builder.AppendLine("{");
            AppendIndent(builder, bodyIndent + 1);
            builder.AppendLine(
                "throw new global::System.OverflowException(@\"Lua value is outside the range of System.UInt64.\");"
            );
            AppendIndent(builder, bodyIndent);
            builder.AppendLine("}");
            builder.AppendLine();
            AppendIndent(builder, bodyIndent);
            builder.AppendLine("return checked((ulong)number);");
            AppendIndent(builder, memberIndent);
            builder.AppendLine("}");
            builder.AppendLine();
        }

        private static void AppendNullCheck(StringBuilder builder, int indent, string parameterName)
        {
            AppendIndent(builder, indent);
            builder.Append("if (");
            builder.Append(parameterName);
            builder.AppendLine(" == null)");
            AppendIndent(builder, indent);
            builder.AppendLine("{");
            AppendIndent(builder, indent + 1);
            builder.Append("throw new global::System.ArgumentNullException(nameof(");
            builder.Append(parameterName);
            builder.AppendLine("));");
            AppendIndent(builder, indent);
            builder.AppendLine("}");
        }

        private static string CreateManifest(LuaObjectModel model)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append("object:");
            builder.Append(model.LuaName);
            builder.Append("|type:");
            builder.Append(model.TypeDisplayName);
            foreach (MemberModel member in model.Members)
            {
                if (!member.IsDispatchable)
                {
                    continue;
                }

                builder.Append("|member:");
                builder.Append(member.LuaName);
            }

            foreach (EnumModel enumModel in model.ReferencedEnums)
            {
                builder.Append("|enum:");
                builder.Append(enumModel.DisplayName);
            }

            return builder.ToString();
        }

        private static void AppendGeneratedRegistrationMethod(
            StringBuilder builder,
            LuaObjectModel model
        )
        {
            int memberIndent = model.NamespaceName.Length > 0 ? 2 : 1;
            AppendGeneratedCodeAttribute(builder, memberIndent);
            AppendLine(
                builder,
                memberIndent,
                "global::NovaSharp.LuaValue global::NovaSharp.ILuaObject.CreateLuaValue(global::NovaSharp.LuaEngine engine)"
            );
            AppendLine(builder, memberIndent, "{");
            AppendLine(
                builder,
                memberIndent + 1,
                "return __NovaSharpGeneratedLuaType.Instance.CreateValue(engine, this);"
            );
            AppendLine(builder, memberIndent, "}");
        }

        /// <summary>
        /// Emits the nested <c>LuaObjectType&lt;T&gt;</c> subclass: one instance per bound type
        /// whose methods and metamethods, created once per engine, serve every bound value.
        /// </summary>
        private static void AppendGeneratedLuaType(StringBuilder builder, LuaObjectModel model)
        {
            int classIndent = model.NamespaceName.Length > 0 ? 2 : 1;
            int memberIndent = classIndent + 1;
            List<MemberModel> callables = new List<MemberModel>();
            foreach (MemberModel member in model.Members)
            {
                if (member.IsDispatchable && member.BindingKind == MemberBindingKind.Method)
                {
                    callables.Add(member);
                }
            }

            AppendGeneratedCodeAttribute(builder, classIndent);
            AppendLine(
                builder,
                classIndent,
                "private sealed class __NovaSharpGeneratedLuaType : global::NovaSharp.LuaObjectType<"
                    + model.TypeName
                    + ">"
            );
            AppendLine(builder, classIndent, "{");
            AppendLine(
                builder,
                memberIndent,
                "internal static readonly __NovaSharpGeneratedLuaType Instance = new __NovaSharpGeneratedLuaType();"
            );
            builder.AppendLine();
            AppendLine(builder, memberIndent, "private __NovaSharpGeneratedLuaType()");
            AppendLine(builder, memberIndent + 1, ": base(" + Literal(model.LuaName) + ")");
            AppendLine(builder, memberIndent, "{");
            AppendLine(builder, memberIndent, "}");
            builder.AppendLine();
            AppendTryGetMember(builder, model, callables, memberIndent);
            AppendTrySetMember(builder, model, memberIndent);
            AppendTryGetMetamethod(builder, callables, memberIndent);
            AppendInvoke(builder, model, callables, memberIndent);
            AppendCreateTable(builder, model, memberIndent);
            AppendLine(builder, classIndent, "}");
            builder.AppendLine();
        }

        private static void AppendTryGetMember(
            StringBuilder builder,
            LuaObjectModel model,
            List<MemberModel> callables,
            int indent
        )
        {
            AppendLine(
                builder,
                indent,
                "protected override bool TryGetMember(global::NovaSharp.LuaContext context, object self, string name, out global::NovaSharp.LuaValue value)"
            );
            AppendLine(builder, indent, "{");
            AppendLine(builder, indent + 1, "switch (name)");
            AppendLine(builder, indent + 1, "{");
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            foreach (MemberModel member in model.Members)
            {
                if (!member.IsDispatchable || member.IsMetamethod)
                {
                    continue;
                }

                if (member.BindingKind == MemberBindingKind.Method)
                {
                    names.Add(member.LuaName);
                    AppendLine(builder, indent + 2, "case " + Literal(member.LuaName) + ":");
                    AppendLine(
                        builder,
                        indent + 3,
                        "value = " + GetMethodCall(callables.IndexOf(member), member) + ";"
                    );
                    AppendLine(builder, indent + 3, "return true;");
                    continue;
                }

                names.Add(member.LuaName);
                if (!member.CanRead)
                {
                    continue;
                }

                AppendLine(builder, indent + 2, "case " + Literal(member.LuaName) + ":");
                AppendLine(builder, indent + 2, "{");
                if (!member.IsStatic)
                {
                    AppendLine(builder, indent + 3, CreateInstanceDeclaration(model, "self"));
                }

                AppendIndent(builder, indent + 3);
                builder.Append("value = ");
                AppendReturnValue(
                    builder,
                    member.ReturnType,
                    member.Receiver + "." + member.ClrName
                );
                builder.AppendLine(";");
                AppendLine(builder, indent + 3, "return true;");
                AppendLine(builder, indent + 2, "}");
            }

            for (int i = 0; i < model.ReferencedEnums.Length; i++)
            {
                EnumModel enumModel = model.ReferencedEnums[i];
                if (!names.Add(enumModel.TableName))
                {
                    continue;
                }

                AppendLine(builder, indent + 2, "case " + Literal(enumModel.TableName) + ":");
                AppendLine(
                    builder,
                    indent + 3,
                    "value = GetTable(context, " + i.ToString(CultureInfo.InvariantCulture) + ");"
                );
                AppendLine(builder, indent + 3, "return true;");
            }

            AppendLine(builder, indent + 1, "}");
            builder.AppendLine();
            AppendLine(builder, indent + 1, "value = global::NovaSharp.LuaValue.Nil;");
            AppendLine(builder, indent + 1, "return false;");
            AppendLine(builder, indent, "}");
            builder.AppendLine();
        }

        private static void AppendTrySetMember(
            StringBuilder builder,
            LuaObjectModel model,
            int indent
        )
        {
            AppendLine(
                builder,
                indent,
                "protected override bool TrySetMember(global::NovaSharp.LuaContext context, object self, string name, global::NovaSharp.LuaValue value)"
            );
            AppendLine(builder, indent, "{");
            bool any = false;
            foreach (MemberModel member in model.Members)
            {
                if (!member.IsDispatchable || member.BindingKind == MemberBindingKind.Method)
                {
                    continue;
                }

                if (!any)
                {
                    AppendLine(builder, indent + 1, "switch (name)");
                    AppendLine(builder, indent + 1, "{");
                    any = true;
                }

                AppendLine(builder, indent + 2, "case " + Literal(member.LuaName) + ":");
                if (!member.CanWrite)
                {
                    AppendLine(
                        builder,
                        indent + 3,
                        "throw new global::NovaSharp.LuaRuntimeException("
                            + Literal(
                                string.Concat("Lua member '", member.LuaName, "' is read-only.")
                            )
                            + ");"
                    );
                    continue;
                }

                AppendLine(builder, indent + 2, "{");
                if (!member.IsStatic)
                {
                    AppendLine(builder, indent + 3, CreateInstanceDeclaration(model, "self"));
                }

                AppendIndent(builder, indent + 3);
                builder.Append(member.Receiver);
                builder.Append('.');
                builder.Append(member.ClrName);
                builder.Append(" = ");
                AppendArgumentRead(builder, member.ReturnType, "value", 3, member.LuaName);
                builder.AppendLine(";");
                AppendLine(builder, indent + 3, "return true;");
                AppendLine(builder, indent + 2, "}");
            }

            if (any)
            {
                AppendLine(builder, indent + 1, "}");
                builder.AppendLine();
            }

            AppendLine(builder, indent + 1, "return false;");
            AppendLine(builder, indent, "}");
            builder.AppendLine();
        }

        private static void AppendTryGetMetamethod(
            StringBuilder builder,
            List<MemberModel> callables,
            int indent
        )
        {
            bool any = false;
            for (int i = 0; i < callables.Count; i++)
            {
                if (!callables[i].IsMetamethod)
                {
                    continue;
                }

                if (!any)
                {
                    AppendLine(
                        builder,
                        indent,
                        "protected override bool TryGetMetamethod(global::NovaSharp.LuaContext context, string name, out global::NovaSharp.LuaValue value)"
                    );
                    AppendLine(builder, indent, "{");
                    AppendLine(builder, indent + 1, "switch (name)");
                    AppendLine(builder, indent + 1, "{");
                    any = true;
                }

                AppendLine(builder, indent + 2, "case " + Literal(callables[i].LuaName) + ":");
                AppendLine(builder, indent + 3, "value = " + GetMethodCall(i, callables[i]) + ";");
                AppendLine(builder, indent + 3, "return true;");
            }

            if (!any)
            {
                return;
            }

            AppendLine(builder, indent + 1, "}");
            builder.AppendLine();
            AppendLine(builder, indent + 1, "value = global::NovaSharp.LuaValue.Nil;");
            AppendLine(builder, indent + 1, "return false;");
            AppendLine(builder, indent, "}");
            builder.AppendLine();
        }

        private static void AppendInvoke(
            StringBuilder builder,
            LuaObjectModel model,
            List<MemberModel> callables,
            int indent
        )
        {
            AppendLine(
                builder,
                indent,
                "protected override global::NovaSharp.LuaValue Invoke(global::NovaSharp.LuaContext context, int id, global::System.ReadOnlySpan<global::NovaSharp.LuaValue> args)"
            );
            AppendLine(builder, indent, "{");
            if (callables.Count > 0)
            {
                AppendLine(builder, indent + 1, "switch (id)");
                AppendLine(builder, indent + 1, "{");
                for (int i = 0; i < callables.Count; i++)
                {
                    MemberModel member = callables[i];
                    bool usesInstance = false;
                    bool allStatic = true;
                    foreach (MemberModel overload in member.Overloads)
                    {
                        usesInstance |= !overload.IsStatic;
                        allStatic &= overload.IsStatic;
                    }

                    AppendLine(
                        builder,
                        indent + 2,
                        "case " + i.ToString(CultureInfo.InvariantCulture) + ":"
                    );
                    AppendLine(builder, indent + 2, "{");

                    // Methods take the bound value as argument 1 (obj:m(x) is obj.m(obj, x)).
                    // Static metamethods receive every operand in Lua's order instead, so a
                    // binary operator can find the bound value on either side.
                    if (!member.IsMetamethod || !allStatic)
                    {
                        string self = "GetSelf(args, " + Literal(member.LuaName) + ")";
                        AppendLine(
                            builder,
                            indent + 3,
                            usesInstance ? CreateInstanceDeclaration(model, self) : self + ";"
                        );
                        AppendLine(builder, indent + 3, "args = args.Slice(1);");
                    }

                    AppendDispatchCase(builder, indent + 3, member);
                    AppendLine(builder, indent + 2, "}");
                }

                AppendLine(builder, indent + 1, "}");
                builder.AppendLine();
            }

            AppendLine(builder, indent + 1, "return global::NovaSharp.LuaValue.Nil;");
            AppendLine(builder, indent, "}");
        }

        private static void AppendCreateTable(
            StringBuilder builder,
            LuaObjectModel model,
            int indent
        )
        {
            if (model.ReferencedEnums.Length == 0)
            {
                return;
            }

            builder.AppendLine();
            AppendLine(
                builder,
                indent,
                "protected override global::NovaSharp.LuaTable CreateTable(global::NovaSharp.LuaEngine engine, int id)"
            );
            AppendLine(builder, indent, "{");
            AppendLine(builder, indent + 1, "switch (id)");
            AppendLine(builder, indent + 1, "{");
            for (int i = 0; i < model.ReferencedEnums.Length; i++)
            {
                EnumModel enumModel = model.ReferencedEnums[i];
                AppendLine(
                    builder,
                    indent + 2,
                    "case " + i.ToString(CultureInfo.InvariantCulture) + ":"
                );
                AppendLine(builder, indent + 2, "{");
                AppendLine(
                    builder,
                    indent + 3,
                    "global::NovaSharp.LuaTable table = engine.CreateTable(0, "
                        + enumModel.Members.Length.ToString(CultureInfo.InvariantCulture)
                        + ");"
                );
                foreach (EnumMemberModel member in enumModel.Members)
                {
                    AppendLine(
                        builder,
                        indent + 3,
                        "table.Set("
                            + Literal(member.Name)
                            + ", "
                            + member.LuaValueExpression
                            + ");"
                    );
                }

                AppendLine(builder, indent + 3, "return table;");
                AppendLine(builder, indent + 2, "}");
            }

            AppendLine(builder, indent + 1, "}");
            builder.AppendLine();
            AppendLine(builder, indent + 1, "return base.CreateTable(engine, id);");
            AppendLine(builder, indent, "}");
        }

        private static string CreateInstanceDeclaration(LuaObjectModel model, string storage)
        {
            // A value type is bound as a copy that members read and write in place.
            return model.IsValueType
                ? "ref " + model.TypeName + " instance = ref GetInstanceReference(" + storage + ");"
                : model.TypeName + " instance = GetInstance(" + storage + ");";
        }

        private static string GetMethodCall(int id, MemberModel member)
        {
            return "GetMethod(context, "
                + id.ToString(CultureInfo.InvariantCulture)
                + ", "
                + Literal(member.LuaName)
                + ")";
        }

        private static string Literal(string value)
        {
            StringBuilder builder = new StringBuilder();
            AppendStringLiteral(builder, value);
            return builder.ToString();
        }

        private static void AppendLine(StringBuilder builder, int indent, string text)
        {
            AppendIndent(builder, indent);
            builder.AppendLine(text);
        }

        private static void AppendDispatchCase(
            StringBuilder builder,
            int bodyIndent,
            MemberModel member
        )
        {
            if (member.Overloads.Length == 1 && member.IsMetamethod)
            {
                // Lua passes metamethods extra operands (the operand twice for unary events in
                // 5.2+, the error for __close), which they ignore, as Lua functions do. Trim them
                // before the arity check, so optional parameters keep their defaults and a
                // required one never takes an extra operand.
                int operands = GetMetamethodOperandCount(member.LuaName);
                if (operands >= 0 && !member.IsStatic)
                {
                    operands--;
                }

                if (operands >= 0 && member.Parameters.Length > operands)
                {
                    string count = operands.ToString(CultureInfo.InvariantCulture);
                    AppendLine(builder, bodyIndent, "if (args.Length > " + count + ")");
                    AppendLine(builder, bodyIndent, "{");
                    AppendLine(builder, bodyIndent + 1, "args = args.Slice(0, " + count + ");");
                    AppendLine(builder, bodyIndent, "}");
                }

                int required = member.RequiredParameterCount;
                if (required > 0)
                {
                    AppendLine(
                        builder,
                        bodyIndent,
                        "if (args.Length < " + required.ToString(CultureInfo.InvariantCulture) + ")"
                    );
                    AppendLine(builder, bodyIndent, "{");
                    AppendArityError(builder, bodyIndent + 1, member);
                    AppendLine(builder, bodyIndent, "}");
                }

                AppendOverloadCall(builder, bodyIndent, member);
                return;
            }

            if (member.Overloads.Length == 1)
            {
                AppendIndent(builder, bodyIndent);
                builder.Append("if (");
                AppendArityCondition(builder, member, matches: false);
                builder.AppendLine(")");
                AppendIndent(builder, bodyIndent);
                builder.AppendLine("{");
                AppendArityError(builder, bodyIndent + 1, member);
                AppendIndent(builder, bodyIndent);
                builder.AppendLine("}");
                AppendOverloadCall(builder, bodyIndent, member);
                return;
            }

            // Overload arity ranges are disjoint, so at most one condition matches.
            foreach (MemberModel overload in member.Overloads)
            {
                AppendIndent(builder, bodyIndent);
                builder.Append("if (");
                AppendArityCondition(builder, overload, matches: true);
                builder.AppendLine(")");
                AppendIndent(builder, bodyIndent);
                builder.AppendLine("{");
                AppendOverloadCall(builder, bodyIndent + 1, overload);
                AppendIndent(builder, bodyIndent);
                builder.AppendLine("}");
            }

            AppendArityError(builder, bodyIndent, member);
        }

        /// <summary>
        /// Gets how many operands Lua's event passes a metamethod, receiver included, or -1 when
        /// the count is open (<c>__call</c> and custom names).
        /// </summary>
        private static int GetMetamethodOperandCount(string name)
        {
            switch (name)
            {
                case "__unm":
                case "__len":
                case "__bnot":
                case "__tostring":
                    return 1;
                case "__add":
                case "__sub":
                case "__mul":
                case "__div":
                case "__mod":
                case "__pow":
                case "__idiv":
                case "__band":
                case "__bor":
                case "__bxor":
                case "__shl":
                case "__shr":
                case "__concat":
                case "__eq":
                case "__lt":
                case "__le":
                case "__close":
                    return 2;
                default:
                    return -1;
            }
        }

        private static void AppendArityCondition(
            StringBuilder builder,
            MemberModel overload,
            bool matches
        )
        {
            string maximum = overload.Parameters.Length.ToString(CultureInfo.InvariantCulture);
            int requiredCount = overload.RequiredParameterCount;
            if (requiredCount == overload.Parameters.Length)
            {
                builder.Append(matches ? "args.Length == " : "args.Length != ");
                builder.Append(maximum);
                return;
            }

            if (requiredCount == 0)
            {
                builder.Append(matches ? "args.Length <= " : "args.Length > ");
                builder.Append(maximum);
                return;
            }

            string required = requiredCount.ToString(CultureInfo.InvariantCulture);
            builder.Append(matches ? "args.Length >= " : "args.Length < ");
            builder.Append(required);
            builder.Append(matches ? " && args.Length <= " : " || args.Length > ");
            builder.Append(maximum);
        }

        private static void AppendArityError(StringBuilder builder, int indent, MemberModel member)
        {
            StringBuilder message = new StringBuilder();
            message.Append("Lua member '");
            message.Append(member.LuaName);
            message.Append("' expects ");
            MemberModel[] overloads = member.Overloads;
            for (int i = 0; i < overloads.Length; i++)
            {
                if (i > 0)
                {
                    message.Append(overloads.Length > 2 ? ", " : " ");
                }

                if (i > 0 && i == overloads.Length - 1)
                {
                    message.Append("or ");
                }

                int requiredCount = overloads[i].RequiredParameterCount;
                int maximum = overloads[i].Parameters.Length;
                message.Append(requiredCount.ToString(CultureInfo.InvariantCulture));
                if (requiredCount != maximum)
                {
                    message.Append(" to ");
                    message.Append(maximum.ToString(CultureInfo.InvariantCulture));
                }
            }

            message.Append(" argument(s).");
            AppendIndent(builder, indent);
            builder.Append("throw new global::NovaSharp.LuaRuntimeException(");
            AppendStringLiteral(builder, message.ToString());
            builder.AppendLine(");");
        }

        private static void AppendOverloadCall(
            StringBuilder builder,
            int indent,
            MemberModel member
        )
        {
            AppendIndent(builder, indent);
            if (member.ReturnsVoid)
            {
                builder.Append(member.Receiver);
                builder.Append('.');
                builder.Append(member.ClrName);
                AppendArgumentList(builder, member);
                builder.AppendLine(";");
                AppendIndent(builder, indent);
                builder.AppendLine("return global::NovaSharp.LuaValue.Nil;");
                return;
            }

            builder.Append("return ");
            AppendReturnValue(
                builder,
                member.ReturnType,
                CreateCallExpression(member.Receiver + "." + member.ClrName, member)
            );
            builder.AppendLine(";");
        }

        private static void AppendArgumentList(StringBuilder builder, MemberModel member)
        {
            builder.Append('(');
            for (int i = 0; i < member.Parameters.Length; i++)
            {
                if (i > 0)
                {
                    builder.Append(", ");
                }

                ParameterModel parameter = member.Parameters[i];
                string argument = string.Concat(
                    "args[",
                    i.ToString(CultureInfo.InvariantCulture),
                    "]"
                );

                // Lua numbers arguments from 1, after the receiver when there is one.
                int position = member.IsMetamethod && member.IsStatic ? i + 1 : i + 2;
                if (!parameter.IsOptional)
                {
                    AppendArgumentRead(builder, parameter.Type, argument, position, member.LuaName);
                    continue;
                }

                // Like luaL_opt*, a missing argument or nil selects the C# default.
                string index = i.ToString(CultureInfo.InvariantCulture);
                builder.Append("(args.Length > ");
                builder.Append(index);
                builder.Append(" && !args[");
                builder.Append(index);
                builder.Append("].IsNil ? ");
                AppendArgumentRead(builder, parameter.Type, argument, position, member.LuaName);
                builder.Append(" : ");
                builder.Append(parameter.DefaultExpression);
                builder.Append(')');
            }

            builder.Append(')');
        }

        private static void AppendReturnValue(
            StringBuilder builder,
            TypeModel returnType,
            string valueExpression
        )
        {
            switch (returnType.Kind)
            {
                case LuaInteropTypeKind.Boolean:
                    builder.Append("global::NovaSharp.LuaValue.FromBoolean(");
                    builder.Append(valueExpression);
                    builder.Append(')');
                    return;
                case LuaInteropTypeKind.Byte:
                case LuaInteropTypeKind.Int16:
                case LuaInteropTypeKind.Int32:
                case LuaInteropTypeKind.Int64:
                case LuaInteropTypeKind.SByte:
                case LuaInteropTypeKind.UInt16:
                case LuaInteropTypeKind.UInt32:
                    builder.Append("global::NovaSharp.LuaValue.FromInteger((long)");
                    builder.Append(valueExpression);
                    builder.Append(')');
                    return;
                case LuaInteropTypeKind.UInt64:
                    builder.Append("__NovaSharpGeneratedToLuaValue((ulong)");
                    builder.Append(valueExpression);
                    builder.Append(')');
                    return;
                case LuaInteropTypeKind.Double:
                case LuaInteropTypeKind.Single:
                    builder.Append("global::NovaSharp.LuaValue.FromNumber((double)");
                    builder.Append(valueExpression);
                    builder.Append(')');
                    return;
                case LuaInteropTypeKind.String:
                    builder.Append("global::NovaSharp.LuaValue.FromString(");
                    builder.Append(valueExpression);
                    builder.Append(')');
                    return;
                case LuaInteropTypeKind.LuaValue:
                    builder.Append(valueExpression);
                    return;
                case LuaInteropTypeKind.LuaObject:
                    builder.Append("CreateObjectValue(context, ");
                    builder.Append(valueExpression);
                    builder.Append(')');
                    return;
                case LuaInteropTypeKind.LuaTable:
                case LuaInteropTypeKind.LuaFunction:
                case LuaInteropTypeKind.LuaCoroutine:
                    builder.Append(valueExpression);
                    builder.Append(".ToValue()");
                    return;
                case LuaInteropTypeKind.Enum:
                    if (returnType.IsUnsigned)
                    {
                        builder.Append("__NovaSharpGeneratedToLuaValue((ulong)");
                    }
                    else
                    {
                        builder.Append("global::NovaSharp.LuaValue.FromInteger((long)");
                    }

                    builder.Append(valueExpression);
                    builder.Append(')');
                    return;
                default:
                    builder.Append("global::NovaSharp.LuaValue.Nil");
                    return;
            }
        }

        private static string CreateCallExpression(string callTarget, MemberModel member)
        {
            StringBuilder builder = new StringBuilder();
            builder.Append(callTarget);
            AppendArgumentList(builder, member);
            return builder.ToString();
        }

        private static void AppendArgumentRead(
            StringBuilder builder,
            TypeModel type,
            string argument,
            int position,
            string memberName
        )
        {
            switch (type.Kind)
            {
                case LuaInteropTypeKind.LuaObject:
                    builder.Append("GetObjectArgument<");
                    builder.Append(type.CodeType);
                    builder.Append(">(");
                    builder.Append(argument);
                    builder.Append(", ");
                    builder.Append(position.ToString(CultureInfo.InvariantCulture));
                    builder.Append(", ");
                    AppendStringLiteral(builder, memberName);
                    builder.Append(", ");
                    AppendStringLiteral(builder, type.ObjectLuaName);
                    builder.Append(')');
                    return;
                case LuaInteropTypeKind.Boolean:
                    builder.Append(argument);
                    builder.Append(".AsBoolean()");
                    return;
                case LuaInteropTypeKind.Byte:
                case LuaInteropTypeKind.Int16:
                case LuaInteropTypeKind.Int32:
                case LuaInteropTypeKind.Int64:
                case LuaInteropTypeKind.SByte:
                case LuaInteropTypeKind.UInt16:
                case LuaInteropTypeKind.UInt32:
                    builder.Append("checked((");
                    builder.Append(type.CodeType);
                    builder.Append(')');
                    builder.Append(argument);
                    builder.Append(".AsInteger())");
                    return;
                case LuaInteropTypeKind.UInt64:
                    builder.Append("__NovaSharpGeneratedReadUInt64(");
                    builder.Append(argument);
                    builder.Append(')');
                    return;
                case LuaInteropTypeKind.Double:
                    builder.Append(argument);
                    builder.Append(".AsNumber()");
                    return;
                case LuaInteropTypeKind.Single:
                    builder.Append("(float)");
                    builder.Append(argument);
                    builder.Append(".AsNumber()");
                    return;
                case LuaInteropTypeKind.String:
                    builder.Append(argument);
                    builder.Append(".AsString()");
                    return;
                case LuaInteropTypeKind.LuaValue:
                    builder.Append(argument);
                    return;
                case LuaInteropTypeKind.LuaTable:
                    builder.Append(argument);
                    builder.Append(".AsTable()");
                    return;
                case LuaInteropTypeKind.LuaFunction:
                    builder.Append(argument);
                    builder.Append(".AsFunction()");
                    return;
                case LuaInteropTypeKind.LuaCoroutine:
                    builder.Append(argument);
                    builder.Append(".AsCoroutine()");
                    return;
                case LuaInteropTypeKind.Enum:
                    builder.Append('(');
                    builder.Append(type.CodeType);
                    builder.Append(')');
                    if (type.IsUnsigned)
                    {
                        builder.Append("checked((");
                        builder.Append(type.EnumUnderlyingCodeType);
                        builder.Append(')');
                        builder.Append("__NovaSharpGeneratedReadUInt64(");
                        builder.Append(argument);
                        builder.Append("))");
                        return;
                    }

                    builder.Append("checked((");
                    builder.Append(type.EnumUnderlyingCodeType);
                    builder.Append(')');
                    builder.Append(argument);
                    builder.Append(".AsInteger()");
                    builder.Append(')');
                    return;
                default:
                    builder.Append("default(");
                    builder.Append(type.CodeType);
                    builder.Append(')');
                    return;
            }
        }

        private static void AppendGeneratedCodeAttribute(StringBuilder builder, int indent)
        {
            AppendIndent(builder, indent);
            builder.Append("[global::System.CodeDom.Compiler.GeneratedCode(");
            AppendStringLiteral(builder, GeneratedCodeTool);
            builder.Append(", ");
            AppendStringLiteral(builder, GeneratedCodeVersion);
            builder.AppendLine(")]");
        }

        private static void AppendIndent(StringBuilder builder, int count)
        {
            for (int i = 0; i < count; i++)
            {
                builder.Append("    ");
            }
        }

        private static void AppendStringLiteral(StringBuilder builder, string value)
        {
            builder.Append('@');
            builder.Append('"');
            foreach (char character in value)
            {
                builder.Append(character);
                if (character == '"')
                {
                    builder.Append('"');
                }
            }

            builder.Append('"');
        }

        private static string GetLuaObjectName(INamedTypeSymbol type)
        {
            foreach (AttributeData attribute in type.GetAttributes())
            {
                if (!IsAttribute(attribute, AttributeNames.LuaObject))
                {
                    continue;
                }

                if (attribute.ConstructorArguments.Length == 1)
                {
                    object value = attribute.ConstructorArguments[0].Value;
                    if (value == null || value is string)
                    {
                        string name = value as string;
                        if (IsValidLuaName(name))
                        {
                            return name;
                        }
                    }
                }
            }

            return type.Name;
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
                return IsValidLuaName(customName) && !IsUnreachableMetamethod(customName)
                    ? customName
                    : null;
            }

            if (!(value is int))
            {
                return null;
            }

            // __index, __newindex, __gc, __mode, and __name are not bound: members serve
            // indexing, the host GC owns lifetime, and the analyzer reports NS0003.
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
                case 22:
                    return "__call";
                case 23:
                    return "__close";
                case 27:
                    return "__pairs";
                case 28:
                    return "__tostring";
                default:
                    return null;
            }
        }

        private static bool IsValidLuaName(string value)
        {
            return !string.IsNullOrWhiteSpace(value);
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

            return attributeClass.Name == name.TypeName
                && attributeClass.ContainingNamespace.ToDisplayString() == name.Namespace;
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

        private sealed class LuaObjectModel
        {
            public LuaObjectModel(
                string namespaceName,
                string typeKeyword,
                string typeName,
                string luaName,
                string typeDisplayName,
                MemberModel[] members,
                EnumModel[] referencedEnums
            )
            {
                NamespaceName = namespaceName;
                TypeKeyword = typeKeyword;
                TypeName = typeName;
                LuaName = luaName;
                TypeDisplayName = typeDisplayName;
                Members = members;
                ReferencedEnums = referencedEnums;
                HintName = CreateHintName(namespaceName, typeName);
            }

            /// <summary>
            /// Gets the namespace that contains the generated companion partial type.
            /// </summary>
            public string NamespaceName { get; }

            /// <summary>
            /// Gets the source keyword used for the companion partial type.
            /// </summary>
            public string TypeKeyword { get; }

            /// <summary>
            /// Gets the CLR type name for the companion partial type.
            /// </summary>
            public string TypeName { get; }

            /// <summary>
            /// Gets the Lua-visible object name.
            /// </summary>
            public string LuaName { get; }

            /// <summary>
            /// Gets the diagnostic CLR display name for the generated manifest.
            /// </summary>
            public string TypeDisplayName { get; }

            /// <summary>
            /// Gets the sorted Lua-visible member models.
            /// </summary>
            public MemberModel[] Members { get; }

            /// <summary>
            /// Gets the sorted enum types referenced by exposed members.
            /// </summary>
            public EnumModel[] ReferencedEnums { get; }

            /// <summary>
            /// Gets the generated-source hint name.
            /// </summary>
            public string HintName { get; }

            /// <summary>
            /// Gets whether the bound type is a value type, which binds as a copy.
            /// </summary>
            public bool IsValueType
            {
                get { return TypeKeyword.EndsWith("struct", StringComparison.Ordinal); }
            }

            private static string CreateHintName(string namespaceName, string typeName)
            {
                if (namespaceName.Length == 0)
                {
                    return string.Concat(typeName, ".NovaSharpLuaInterop.g.cs");
                }

                return string.Concat(namespaceName, ".", typeName, ".NovaSharpLuaInterop.g.cs");
            }
        }

        private sealed class MemberModel
        {
            private MemberModel[] _overloads;

            public MemberModel(
                string luaName,
                MemberBindingKind bindingKind,
                bool isDispatchable,
                string clrName,
                ParameterModel[] parameters,
                bool returnsVoid,
                TypeModel returnType,
                bool canRead,
                bool canWrite,
                string receiver
            )
            {
                Receiver = receiver;
                LuaName = luaName;
                BindingKind = bindingKind;
                IsDispatchable = isDispatchable;
                ClrName = clrName;
                Parameters = parameters == null ? Array.Empty<ParameterModel>() : parameters;
                ReturnsVoid = returnsVoid;
                ReturnType = returnType;
                CanRead = canRead;
                CanWrite = canWrite;
            }

            /// <summary>
            /// Creates an unsupported member placeholder that can still reserve a Lua-visible name.
            /// </summary>
            public static MemberModel Unsupported(string luaName)
            {
                return new MemberModel(
                    luaName,
                    MemberBindingKind.Unsupported,
                    isDispatchable: false,
                    null,
                    null,
                    false,
                    TypeModel.Unsupported,
                    canRead: false,
                    canWrite: false,
                    receiver: null
                );
            }

            /// <summary>
            /// Gets the generated expression that receives member access: <c>instance</c>, or
            /// the containing type for static members.
            /// </summary>
            public string Receiver { get; }

            /// <summary>
            /// Gets the Lua-visible member name.
            /// </summary>
            public string LuaName { get; }

            /// <summary>
            /// Gets the generated binding kind.
            /// </summary>
            public MemberBindingKind BindingKind { get; }

            /// <summary>
            /// Gets the priority used when duplicate Lua names are present.
            /// </summary>
            public int BindingPriority
            {
                get
                {
                    switch (BindingKind)
                    {
                        case MemberBindingKind.Method:
                            return 2;
                        case MemberBindingKind.Property:
                        case MemberBindingKind.Field:
                            return 1;
                        default:
                            return 0;
                    }
                }
            }

            /// <summary>
            /// Gets whether this member can be emitted as a generated callback.
            /// </summary>
            public bool IsDispatchable { get; }

            /// <summary>
            /// Gets the CLR member name.
            /// </summary>
            public string ClrName { get; }

            /// <summary>
            /// Gets the ordered parameter models.
            /// </summary>
            public ParameterModel[] Parameters { get; }

            /// <summary>
            /// Gets the method overloads bound to this Lua name, ordered by required argument
            /// count. A member that is not overloaded is its own only overload.
            /// </summary>
            public MemberModel[] Overloads
            {
                get
                {
                    if (_overloads == null)
                    {
                        _overloads = new MemberModel[] { this };
                    }

                    return _overloads;
                }
            }

            /// <summary>
            /// Adds a method overload whose Lua argument counts do not overlap any existing one.
            /// </summary>
            /// <returns>False when Lua could not tell the overload apart by argument count.</returns>
            public bool TryAddOverload(MemberModel overload)
            {
                MemberModel[] overloads = Overloads;
                foreach (MemberModel existing in overloads)
                {
                    if (
                        existing.RequiredParameterCount <= overload.Parameters.Length
                        && overload.RequiredParameterCount <= existing.Parameters.Length
                    )
                    {
                        return false;
                    }
                }

                MemberModel[] merged = new MemberModel[overloads.Length + 1];
                int target = 0;
                bool inserted = false;
                foreach (MemberModel existing in overloads)
                {
                    if (
                        !inserted
                        && overload.RequiredParameterCount < existing.RequiredParameterCount
                    )
                    {
                        merged[target++] = overload;
                        inserted = true;
                    }

                    merged[target++] = existing;
                }

                if (!inserted)
                {
                    merged[target] = overload;
                }

                _overloads = merged;
                return true;
            }

            /// <summary>
            /// Gets the number of arguments Lua callers must pass: every parameter up to the last
            /// required one. <c>[Optional]</c> may precede a required parameter, and Lua then
            /// passes nil to select its default.
            /// </summary>
            public int RequiredParameterCount
            {
                get
                {
                    int count = Parameters.Length;
                    while (count > 0 && Parameters[count - 1].IsOptional)
                    {
                        count--;
                    }

                    return count;
                }
            }

            /// <summary>
            /// Gets whether the method returns void.
            /// </summary>
            public bool ReturnsVoid { get; }

            /// <summary>
            /// Gets the return type model when the method returns a value.
            /// </summary>
            public TypeModel ReturnType { get; }

            /// <summary>
            /// Gets whether this generated accessor supports reads.
            /// </summary>
            public bool CanRead { get; }

            /// <summary>
            /// Gets whether this generated accessor supports writes.
            /// </summary>
            public bool CanWrite { get; }

            /// <summary>
            /// Gets or sets whether the CLR member is static, so it needs no receiver instance.
            /// </summary>
            public bool IsStatic { get; set; }

            /// <summary>
            /// Gets or sets whether the member is a <c>[LuaMetamethod]</c>, which Lua reaches
            /// through the type's metatable events instead of a member read.
            /// </summary>
            public bool IsMetamethod { get; set; }
        }

        private sealed class ParameterModel
        {
            public ParameterModel(TypeModel type, string defaultExpression)
            {
                Type = type;
                DefaultExpression = defaultExpression;
            }

            /// <summary>
            /// Gets the parameter type model.
            /// </summary>
            public TypeModel Type { get; }

            /// <summary>
            /// Gets the C# default value expression for an optional parameter, or null.
            /// </summary>
            public string DefaultExpression { get; }

            /// <summary>
            /// Gets whether Lua callers may omit this argument or pass nil.
            /// </summary>
            public bool IsOptional
            {
                get { return DefaultExpression != null; }
            }
        }

        private readonly struct TypeModel
        {
            public static readonly TypeModel Unsupported = new TypeModel(
                LuaInteropTypeKind.Unsupported,
                "object"
            );

            public TypeModel(
                LuaInteropTypeKind kind,
                string codeType,
                bool isUnsigned = false,
                string enumUnderlyingCodeType = "",
                string objectLuaName = ""
            )
            {
                Kind = kind;
                CodeType = codeType;
                IsUnsigned = isUnsigned;
                EnumUnderlyingCodeType = enumUnderlyingCodeType;
                ObjectLuaName = objectLuaName;
            }

            /// <summary>
            /// Gets the Lua name of a <c>[LuaObject]</c> type, for argument errors.
            /// </summary>
            public string ObjectLuaName { get; }

            /// <summary>
            /// Gets the generated interop type kind.
            /// </summary>
            public LuaInteropTypeKind Kind { get; }

            /// <summary>
            /// Gets the C# type syntax used in generated source.
            /// </summary>
            public string CodeType { get; }

            /// <summary>
            /// Gets whether this type is represented with an unsigned runtime value.
            /// </summary>
            public bool IsUnsigned { get; }

            /// <summary>
            /// Gets the generated C# syntax for this enum type's underlying integral type.
            /// </summary>
            public string EnumUnderlyingCodeType { get; }

            /// <summary>
            /// Gets whether this type is supported for generated argument unpacking.
            /// </summary>
            public bool IsSupported
            {
                get { return Kind != LuaInteropTypeKind.Unsupported; }
            }

            /// <summary>
            /// Gets whether this type is supported for generated return wrapping.
            /// </summary>
            public bool IsSupportedReturn
            {
                get { return IsSupported; }
            }
        }

        private enum LuaInteropTypeKind
        {
            Unsupported,
            Boolean,
            Byte,
            Double,
            Enum,
            Int16,
            Int32,
            Int64,
            LuaCoroutine,
            LuaFunction,
            LuaObject,
            LuaTable,
            LuaValue,
            SByte,
            Single,
            String,
            UInt16,
            UInt32,
            UInt64,
        }

        private enum MemberBindingKind
        {
            Unsupported,
            Method,
            Property,
            Field,
        }

        private sealed class EnumModel
        {
            public EnumModel(string displayName, string tableName, EnumMemberModel[] members)
            {
                DisplayName = displayName;
                TableName = tableName;
                Members = members;
            }

            /// <summary>
            /// Gets the diagnostic CLR display name for the enum.
            /// </summary>
            public string DisplayName { get; }

            /// <summary>
            /// Gets the Lua table key used to expose this enum.
            /// </summary>
            public string TableName { get; }

            /// <summary>
            /// Gets the enum members exposed as string-keyed table entries.
            /// </summary>
            public EnumMemberModel[] Members { get; }
        }

        private sealed class EnumMemberModel
        {
            public EnumMemberModel(string name, string luaValueExpression)
            {
                Name = name;
                LuaValueExpression = luaValueExpression;
            }

            /// <summary>
            /// Gets the CLR enum member name.
            /// </summary>
            public string Name { get; }

            /// <summary>
            /// Gets the generated LuaValue expression for the enum member value.
            /// </summary>
            public string LuaValueExpression { get; }
        }
    }
}
