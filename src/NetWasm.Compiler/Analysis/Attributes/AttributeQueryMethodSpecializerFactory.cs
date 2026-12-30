// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Attributes;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Attributes;

// Abstract Factory: compose bounded attribute lowering for one compilation.
// Metadata selection, provenance, construction and rewriting stay in their actors.
internal sealed class AttributeQueryMethodSpecializerFactory(
    IMetadataCompilationMaterializationFactory materializations,
    ITypeNamesakeResolver namesakes) : IAttributeQueryMethodSpecializerFactory
{
    private readonly ITypeNamesakeResolver _namesakes = namesakes ?? throw new ArgumentNullException(nameof(namesakes));

    public AttributeQueryServices Create(
        IMethodSpecializer specializer,
        MetadataCompilationSnapshot metadata,
        ITypeRepository typeRepository,
        IFieldRepository fieldRepository,
        IMethodRepository methodRepository,
        ITypeFinder typeFinder,
        ITypeDefinitionResolver typeDefinitions,
        ITypeIdentityResolver typeIdentities,
        IMethodInstanceResolver methodInstances,
        ITypeRelationshipClassifier relationships,
        IBaseTypeResolver baseTypes,
        ICalledMethodResolver calls,
        ITypeOperandResolver types,
        ISymbolFormatter symbols)
    {
        // A System library without the queries needs none of the types below, so it may leave them out.
        if (!new MethodDeclarationDetector(methodRepository)
                .Detect(metadata.Types, AttributeQueryApis.OwnerTypes, AttributeQueryApis.Operations))
        {
            return new(specializer, NoAttributeQueries.Instance, EmptyProgramReducer.Instance,
                NoUnplannedAttributeQueries.Instance);
        }

        var attributeType = typeFinder.FindType("System.Attribute", "a query of a type's or member's attributes");
        var typeType = typeFinder.FindType("System.Type", "a query of a type's or member's attributes");
        var memberType = typeFinder.FindType("System.Reflection.MemberInfo", "a query of a type's or member's attributes");
        // Assembly attribute queries need CoreLib's Assembly, the RuntimeAssembly.Of<T>() that Assembly.GetExecutingAssembly()
        // becomes, and Type.Assembly.
        var assemblyType = metadata.Types.SingleOrDefault(type => type.Key.Assembly == attributeType.Key.Assembly &&
            type.FullName == "System.Reflection.Assembly");
        var assemblyOf = metadata.Types.SingleOrDefault(type => type.Key.Assembly == attributeType.Key.Assembly &&
                type.FullName == "System.Reflection.RuntimeAssembly")?.Methods.Select(methodRepository.GetMethod)
            .SingleOrDefault(method => method.Name == "Of" && method.IsStatic);
        var typeAssembly = typeType.Methods.Select(methodRepository.GetMethod)
            .SingleOrDefault(method => method.Name == "get_Assembly" && !method.IsStatic);
        // Module queries need Type.Module and Assembly.ManifestModule, which name a known assembly's module.
        var moduleType = metadata.Types.SingleOrDefault(type => type.Key.Assembly == attributeType.Key.Assembly &&
            type.FullName == "System.Reflection.Module");
        var typeModule = typeType.Methods.Select(methodRepository.GetMethod)
            .SingleOrDefault(method => method.Name == "get_Module" && !method.IsStatic);
        var manifestModule = assemblyType?.Methods.Select(methodRepository.GetMethod)
            .SingleOrDefault(method => method.Name == "get_ManifestModule" && !method.IsStatic);
        var assemblies = assemblyType is null || assemblyOf is null || typeAssembly is null
            ? null
            : new AttributeAssemblySources(typeDefinitions, assemblyOf.Key, typeAssembly.Key, typeModule?.Key,
                manifestModule?.Key);
        var queryOwners = metadata.Types
            .Where(type => type.Key.Assembly == attributeType.Key.Assembly && AttributeQueryApis.OwnerTypes.Contains(type.FullName))
            .Where(type => type.FullName is not ("System.Reflection.Assembly" or "System.Reflection.Module") || assemblies is not null)
            .ToImmutableDictionary(type => type.Key, type => type.FullName switch
            {
                "System.Attribute" => AttributeQueryApiKind.AttributeStatic,
                "System.Reflection.CustomAttributeExtensions" => AttributeQueryApiKind.Extension,
                _ => AttributeQueryApiKind.Instance,
            });
        var nullable = typeFinder.FindType("System.Nullable", "a query of a type's or member's attributes");
        var nullableDefinition = typeIdentities.GetTypeIdentity(typeFinder.FindType("System.Nullable`1",
            "a query of a type's or member's attributes").Key);
        var unwrapMethods = nullable.Methods.Select(methodRepository.GetMethod)
            .Where(method => method.Name == "GetUnderlyingType" && method.IsStatic)
            .Select(method => method.Key).ToImmutableHashSet();
        var ambiguity = typeFinder.FindType("System.Reflection.AmbiguousMatchException", "a query of a type's or member's attributes").Methods
            .Select(methodRepository.GetMethod)
            .ContractMember(method => method.Name == ".ctor" && !method.IsStatic && method.Signature.ParameterTypes.IsEmpty,
                "System.Reflection.AmbiguousMatchException", ".ctor", "of no parameters");
        var objectIdentity = typeIdentities.GetTypeIdentity(typeFinder.FindType("System.Object", "a query of a type's or member's attributes").Key);
        var attributeIdentity = typeIdentities.GetTypeIdentity(attributeType.Key);
        // The attributes desktop adds to a type's own from its flags, each built by its parameterless constructor.
        AttributeConstructionPlan? Pseudo(string name)
        {
            var type = typeFinder.FindType(name, "a query of a type's or member's attributes");
            var constructor = type.Methods.Select(methodRepository.GetMethod)
                .SingleOrDefault(method => method.Name == ".ctor" && method.Signature.ParameterTypes.IsEmpty);
            return constructor is null ? null : new(typeIdentities.GetTypeIdentity(type.Key),
                methodInstances.ResolveMethodInstance(constructor.Key.Assembly, constructor.Key.MetadataToken, constructor.Name, 0),
                [], []);
        }
        var pseudoAttributes = new PseudoAttributeSelector(typeDefinitions, objectIdentity, attributeIdentity,
            Pseudo("System.SerializableAttribute"), Pseudo("System.Runtime.InteropServices.ComImportAttribute"));
        var attributeValues = new CustomAttributeValueDecoderFactory().Create(metadata,
            typeDefinitions, typeIdentities, methodInstances, typeType.Key);
        var attributeDescriptors = new CustomAttributeDescriptorReaderFactory().Create(metadata,
            typeDefinitions, typeIdentities);
        var attributeTypes = new AttributeTypeFilter(relationships, baseTypes, typeDefinitions);
        var attributeUsages = new AttributeUsageReader(attributeDescriptors, attributeValues,
            typeIdentities.GetTypeIdentity(typeFinder.FindType("System.AttributeUsageAttribute", "a query of a type's or member's attributes").Key));
        var attributeMatches = new AttributeMatchSelector(attributeDescriptors, attributeUsages, attributeTypes, baseTypes);
        var setterDelegate = typeFinder.FindType("System.Action`1", "a query of a type's or member's attributes").Methods
            .Select(methodRepository.GetMethod).ContractMember(method => method.Name == ".ctor", "System.Action`1", ".ctor");
        var setterInvoke = typeFinder.FindType("System.Runtime.CompilerServices.RuntimeCustomAttributes",
            "a query of a type's or member's attributes").Methods
            .Select(methodRepository.GetMethod)
            .ContractMember(method => method.Name == "ApplySetter", "System.Runtime.CompilerServices.RuntimeCustomAttributes",
                "ApplySetter");
        var typeIdentity = typeIdentities.GetTypeIdentity(typeType.Key);
        var classifier = new AttributeQueryClassifier(queryOwners, typeIdentities.GetTypeIdentity(memberType.Key),
            typeIdentity, assemblies is null ? null : typeIdentities.GetTypeIdentity(assemblyType!.Key),
            objectIdentity, attributeIdentity,
            assemblies is null || moduleType is null ? null : typeIdentities.GetTypeIdentity(moduleType.Key));
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var stacks = new TypedStackValidatorFactory(new StackTypeCompatibilityValidator())
            .Create(typeRepository, fieldRepository, methodRepository);
        var provenance = new AttributeProvenanceAnalyzer(calls, types,
            new ReadonlyTypeFieldValueResolverFactory().Create(metadata, methodInstances,
                typeDefinitions, typeRepository, typeType.Key),
            unwrapMethods, nullableDefinition, new ExceptionalTransferClassifier(), new AddressTakenLocalFinder(), assemblies, new AttributeTypeValueClassifier(relationships, typeIdentity),
            fieldRepository);
        var resolver = new AttributeQueryResolver(typeDefinitions, relationships, attributeIdentity, objectIdentity);
        var constructionPlanner = new AttributeConstructionPlanner(methodInstances,
            attributeValues, new CustomAttributeMemberResolverFactory(materializations).Create(metadata, typeDefinitions,
                typeIdentities, typeRepository, fieldRepository, methodRepository, methodInstances),
            new AttributeArgumentDecoder(typeIdentity), baseTypes);
        var planner = new AttributeQueryPlanner(attributeMatches, constructionPlanner,
            new AssemblyAttributeDescriptorReaderFactory().Create(metadata, typeDefinitions, typeIdentities), attributeTypes,
            pseudoAttributes, new ModuleAttributeDescriptorReaderFactory().Create(metadata, typeDefinitions, typeIdentities));
        var constructionCil = new AttributeConstructionCilBuilder(
            new AttributeSetterBindingResolver(methodInstances, setterDelegate.Key, setterInvoke.Key),
            new AddedFields.AddedFieldAccessorResolver(typeFinder, methodRepository, methodInstances, symbols));
        var fragments = new AttributeQueryCilBuilder(constructionCil, new AskedAnnotationReader(typeDefinitions, objectIdentity, attributeIdentity));
        var bodies = new AttributeQueryBodyRewriter();
        var nullReference = Constructor("System.NullReferenceException", 0);
        var argumentNull = Constructor("System.ArgumentNullException", 1);
        var ambiguityConstructor = methodInstances.ResolveMethodInstance(ambiguity.Key.Assembly, ambiguity.Key.MetadataToken,
            ambiguity.Name, 0);
        var runtimeTypeQueries = new RuntimeTypeAttributeQueryAcceptor(
            new RuntimeTypeAttributeQueryResolver(resolver, objectIdentity, typeDefinitions, objectIdentity, attributeIdentity),
            new RuntimeTypeAttributeCandidateSelector(planner));
        var answers = new AttributeQueryCompileTimeAnswerer(resolver, planner, fragments, ambiguityConstructor);
        var lowerer = new AttributeQueryLowerer(calls, classifier, graphs, stacks, provenance, answers, bodies, symbols);
        // The reducer and the report share one acceptor, so they never disagree on a query on a run-time assembly.
        var (assemblyQueries, assemblyFacts) = RuntimeAssemblyQueries();
        return new(
            new AttributeQueryMethodSpecializer(specializer, lowerer),
            lowerer,
            new RuntimeTypeAttributeQueryReducer(calls, classifier, graphs, stacks, provenance, runtimeTypeQueries, answers,
                new RuntimeTypeAttributeDispatchBuilder(fragments, new BranchTargetFinder()), bodies, ambiguityConstructor, nullReference, argumentNull,
                Constants.ConstantBranchFoldingFactory.Create(graphs), assemblyQueries, assemblyFacts),
            new UnplannedAttributeQueryFinder(calls, classifier, provenance,
                new AttributeQueryFallbackClassifier(resolver, planner, runtimeTypeQueries, typeDefinitions, relationships,
                    attributeIdentity, objectIdentity,
                    assemblyType is null ? null : typeIdentities.GetTypeIdentity(assemblyType.Key),
                    moduleType is null ? null : typeIdentities.GetTypeIdentity(moduleType.Key),
                    metadata.Types.SingleOrDefault(type => type.Key.Assembly == attributeType.Key.Assembly &&
                        type.FullName == "System.Reflection.ParameterInfo") is { } parameterInfo
                        ? typeIdentities.GetTypeIdentity(parameterInfo.Key)
                        : null, assemblyQueries),
                new UnplannedAttributeQueryDescriber(symbols, new AttributeQueryPhraser(symbols), new AttributeQueryFallbackExplainer()),
                assemblyFacts),
            ValidatedPropertyTables());

        // Queries on an assembly known only at run time compare it with the Assembly objects the program reaches, as it
        // reaches them: Type.Assembly, Assembly.GetEntryAssembly() and RuntimeAssembly.Find. A core library without
        // assembly sources has no assembly queries; one with them ships with the compiler, so the three members the
        // dispatch calls are contract members.
        (IRuntimeAssemblyAttributeQueryAcceptor?, IRuntimeAssemblyFactsReader?) RuntimeAssemblyQueries()
        {
            if (assemblies is null)
            {
                return (null, null);
            }
            var find = CoreLibStatic("System.Reflection.RuntimeAssembly", "Find");
            var entry = CoreLibStatic("System.Reflection.Assembly", "GetEntryAssembly");
            var entryReader = CoreLibStatic("System.RuntimeTypeTable", "EntryAssembly");
            var assemblyIdentity = typeIdentities.GetTypeIdentity(assemblyType!.Key);
            return (new RuntimeAssemblyAttributeQueryAcceptor(resolver, planner, assemblyIdentity, Instance(typeAssembly!),
                    Instance(entry), Instance(find)),
                new RuntimeAssemblyFactsReader(new Layout.RuntimeTypeAssemblyResolver(typeDefinitions), relationships,
                    assemblyIdentity, typeIdentities.GetTypeIdentity(find.DeclaringType), entryReader.Key));
        }

        // A static method of a CoreLib type, by name: a CoreLib without the type or the method, or with two such methods,
        // does not match the compiler, and the build fails naming them.
        MethodDefinitionModel CoreLibStatic(string typeName, string methodName) => metadata.Types
            .Where(type => type.Key.Assembly == attributeType.Key.Assembly && type.FullName == typeName)
            .SelectMany(type => type.Methods).Select(methodRepository.GetMethod)
            .ContractMember(method => method.Name == methodName && method.IsStatic, typeName, methodName, "static method");

        // The non-generic method's instance, which the dispatch's comparands call.
        MethodInstanceModel Instance(MethodDefinitionModel method) =>
            methodInstances.ResolveMethodInstance(method.Key.Assembly, method.Key.MetadataToken, method.Name, 0);

        // DataAnnotations' validation table (ValidatedPropertyTable), answered where the compile has its assembly. The
        // table, its entry types, ValidationAttribute and DisplayAttribute are found by name in that assembly.
        Constants.IReachableProgramReducer ValidatedPropertyTables()
        {
            const string Namespace = "System.ComponentModel.DataAnnotations.";
            var table = _namesakes.Resolve(
                [.. metadata.Types.Where(type => type.FullName == Namespace + "ValidatedPropertyTable")],
                "System.ComponentModel.Annotations");
            TypeDefinitionModel? Sibling(string name) => table is null ? null : metadata.Types.SingleOrDefault(type =>
                type.Key.Assembly == table.Key.Assembly && type.FullName == Namespace + name);
            if (Sibling("ValidationAttribute") is not { } validation || Sibling("DisplayAttribute") is not { } display ||
                Sibling("ValidatedType") is not { } entry || Sibling("ValidatedProperty") is not { } property)
            {
                return EmptyProgramReducer.Instance;
            }
            var methods = table!.Methods.Select(methodRepository.GetMethod).ToArray();
            var declared = metadata.Assemblies.SelectMany(assembly => assembly.Properties.Values)
                .GroupBy(declaration => declaration.DeclaringType)
                .ToDictionary(group => group.Key,
                    group => group.OrderBy(declaration => declaration.Key.MetadataToken).ToImmutableArray());
            var (validationAttribute, displayAttribute) = (typeIdentities.GetTypeIdentity(validation.Key), typeIdentities.GetTypeIdentity(display.Key));
            var validatedTypes = new ValidatedTypePlanner(declared,
                new PropertyAttributeDescriptorReaderFactory().Create(metadata, typeDefinitions, typeIdentities),
                attributeMatches, constructionPlanner, attributeUsages, attributeTypes, baseTypes, typeDefinitions,
                methodRepository, methodInstances, validationAttribute, displayAttribute);
            var members = new ValidatedPropertyTableMembers(Only(entry), Only(property),
                Constructor("System.PlatformNotSupportedException", 1), attributeIdentity,
                typeIdentities.GetTypeIdentity(property.Key));
            return new ValidatedPropertyTableReducer(calls,
                methods.Single(method => method.Name == "Of").Key,
                methods.Single(method => method.Name == "GetValue").Key,
                methods.Single(method => method.Name == "UnattributedOf").Key,
                [validationAttribute, displayAttribute], validatedTypes, new ValidatedPropertyTableCilBuilder(constructionCil, members), bodies);
        }

        // A type's one instance constructor.
        MethodInstanceModel Only(TypeDefinitionModel type)
        {
            var constructor = type.Methods.Select(methodRepository.GetMethod)
                .Single(method => method.Name == ".ctor" && !method.IsStatic);
            return methodInstances.ResolveMethodInstance(constructor.Key.Assembly, constructor.Key.MetadataToken,
                constructor.Name, 0);
        }

        // The exception constructor a run-time Type query throws through on a null target: NullReferenceException() and
        // ArgumentNullException(string paramName) are each their type's only constructor of that arity.
        MethodInstanceModel Constructor(string type, int parameters)
        {
            var constructor = typeFinder.FindType(type, "a query of a type's or member's attributes").Methods.Select(methodRepository.GetMethod)
                .ContractMember(method => method.Name == ".ctor" && !method.IsStatic &&
                    method.Signature.ParameterTypes.Length == parameters, type, ".ctor", $"of {parameters} parameter(s)");
            return methodInstances.ResolveMethodInstance(constructor.Key.Assembly, constructor.Key.MetadataToken,
                constructor.Name, 0);
        }
    }
}
