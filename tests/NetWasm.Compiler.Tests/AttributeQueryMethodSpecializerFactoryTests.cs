// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Attributes;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Tests;

public sealed class AttributeQueryMethodSpecializerFactoryTests
{
    [Fact]
    public void FeatureRegistrationProvidesTheSpecializerFactory()
    {
        using var services = new ServiceCollection()
            .AddSingleton<IMetadataCompilationMaterializationFactory, MetadataCompilationMaterializationFactory>()
            .AddAttributeAnalysis().BuildServiceProvider();
        Assert.IsType<AttributeQueryMethodSpecializerFactory>(
            services.GetRequiredService<IAttributeQueryMethodSpecializerFactory>());
    }

    [Fact]
    public void ConstructorRejectsAMissingNamesakeResolver() =>
        Assert.Equal("namesakes", Assert.Throws<ArgumentNullException>(() =>
            new AttributeQueryMethodSpecializerFactory(new MetadataCompilationMaterializationFactory(), null!)).ParamName);

    [Fact]
    public void AnAssemblyWithoutAttributeContractsKeepsItsOriginalSpecializer()
    {
        using var fixture = new Fixture();
        var services = fixture.Services(includeContracts: false);
        Assert.Same(fixture, services.Specializer);
        // With no queries to lower, the lowering another specializer's bodies take leaves them as they are.
        Assert.Same(fixture.Input, services.Queries.Lower(fixture.Input));
        Assert.Equal(0, fixture.ConstructorResolutions);
    }

    // A System library whose Attribute has no queries cannot use the feature, so none of the feature's types is looked up.
    [Fact]
    public void ALibraryWithoutQueriesKeepsItsOriginalSpecializer()
    {
        using var fixture = new Fixture(withQueries: false);

        Assert.Same(fixture, fixture.Services().Specializer);
        Assert.Empty(fixture.Found);
    }

    // The first type missing from a library that declares queries is named with the feature.
    [Fact]
    public void ALibraryWithQueriesLooksUpTheirTypesForThem()
    {
        using var fixture = new Fixture();

        fixture.Create();

        Assert.Contains("System.SerializableAttribute", fixture.Found);
        Assert.All(fixture.Features, feature => Assert.Equal("a query of a type's or member's attributes", feature));
    }

    [Fact]
    public void BoundFeaturePreservesBodiesWithoutQueriesAfterSpecialization()
    {
        using var fixture = new Fixture();
        var factoryResult = fixture.Create();
        Assert.IsType<AttributeQueryMethodSpecializer>(factoryResult);
        Assert.Same(fixture.Specialized, factoryResult.Rewrite(fixture.Input));
        Assert.Equal(3, fixture.ConstructorResolutions);
        Assert.Equal(1, fixture.Specializations);
    }

    // The services' lowering is the one their specializer applies, for another specializer's bodies.
    [Fact]
    public void TheServicesLoweringLeavesABodyWithoutQueries()
    {
        using var fixture = new Fixture();
        var services = fixture.Services();
        Assert.IsType<AttributeQueryLowerer>(services.Queries);
        Assert.Same(fixture.Specialized, services.Queries.Lower(fixture.Specialized));
        Assert.Equal(0, fixture.Specializations);
    }

    [Theory]
    [InlineData("System.Attribute", true)]
    [InlineData("System.Reflection.CustomAttributeExtensions", true)]
    [InlineData("System.Type", false)]
    [InlineData("System.Reflection.MemberInfo", false)]
    [InlineData("System.Reflection.ICustomAttributeProvider", false)]
    public void EveryBoundQueryOwnerKeepsUnfilteredEnumerationManaged(string owner, bool isStatic)
    {
        using var fixture = new Fixture();
        var definition = new MethodDefinitionModel(new(fixture.Assembly, 0x060000ff),
            fixture.FindType(owner, "a test").Key, "GetCustomAttributes", isStatic,
            MethodSignatureModel.Create(CliValueKind.ManagedReference), 0);
        fixture.Query = new(definition, CliTypeIdentity.FromDefinition(fixture.FindType(owner, "a test")), [], definition.Signature);
        // Unfiltered overloads keep their managed bodies and catchable platform fallbacks.
        Assert.Same(fixture.Specialized, fixture.Create().Rewrite(fixture.Input));
        Assert.Equal(1, fixture.Specializations);
    }

    // Assembly queries need RuntimeAssembly.Of and Type.Assembly beside Assembly: a core library with Assembly but
    // without either has no assembly sources, so Assembly is no query owner and its queries keep their bodies.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AssemblyQueriesNeedRuntimeAssemblyOfAndTypeAssembly(bool withAssemblyOf)
    {
        using var fixture = new Fixture(withAssembly: true, withAssemblyOf);
        var owner = fixture.FindType("System.Reflection.Assembly", "a test");
        var definition = new MethodDefinitionModel(new(fixture.Assembly, 0x060000ff), owner.Key, "GetCustomAttributes", false,
            MethodSignatureModel.Create(CliValueKind.ManagedReference), 0);
        fixture.Query = new(definition, CliTypeIdentity.FromDefinition(owner), [], definition.Signature);

        Assert.Same(fixture.Specialized, fixture.Create().Rewrite(fixture.Input));
        Assert.Equal(1, fixture.Specializations);
    }

    // With all three, Assembly queries have their sources even where the core library has no Type.Module or
    // Assembly.ManifestModule, which only module queries need.
    [Fact]
    public void AssemblySourcesNeedNoModuleMembers()
    {
        using var fixture = new Fixture(withAssembly: true, withAssemblyOf: true, withTypeAssembly: true, assemblyQueryMembers: 3);

        Assert.IsType<AttributeQueryMethodSpecializer>(fixture.Create());
    }

    // With assembly sources, queries on an assembly known only at run time compose their lowering, which resolves the
    // three methods by which the dispatch reaches the Assembly objects it compares with: RuntimeAssembly.Find,
    // Assembly.GetEntryAssembly() and Type.Assembly.
    [Fact]
    public void RunTimeAssemblyQueriesResolveTheMethodsTheDispatchCalls()
    {
        using var fixture = new Fixture(withAssembly: true, withAssemblyOf: true, withTypeAssembly: true, assemblyQueryMembers: 3);

        Assert.IsType<AttributeQueryMethodSpecializer>(fixture.Create());
        Assert.Equal(["Find", "GetEntryAssembly", "get_Assembly"],
            fixture.MethodResolutions.Select(method => method.Name).Order(StringComparer.Ordinal));
    }

    // A core library with assembly sources ships with the compiler, so RuntimeAssembly.Find, Assembly.GetEntryAssembly()
    // and the type table's EntryAssembly reader are contract members: one without any of them does not match the
    // compiler, and the build fails naming the member rather than leaving the queries at their run-time paths. The
    // instance Find beside the static one is not it.
    [Theory]
    [InlineData(0, "System.Reflection.RuntimeAssembly must define exactly one 'Find' static method")]
    [InlineData(1, "System.Reflection.Assembly must define exactly one 'GetEntryAssembly' static method")]
    [InlineData(2, "System.RuntimeTypeTable must define exactly one 'EntryAssembly' static method")]
    public void RunTimeAssemblyQueriesNeedTheirContractMembers(int members, string message)
    {
        using var fixture = new Fixture(withAssembly: true, withAssemblyOf: true, withTypeAssembly: true, assemblyQueryMembers: members);

        var error = Assert.Throws<CompilerException>(() => fixture.Create());

        Assert.Equal(DiagnosticCode.RuntimeContract, error.Diagnostic.Code);
        Assert.Equal(message, error.Diagnostic.Message);
    }

    private sealed class Fixture : IDisposable, IMethodSpecializer, ITypeRepository, IFieldRepository,
        IMethodRepository, ITypeFinder, ITypeDefinitionResolver, ITypeIdentityResolver,
        IMethodInstanceResolver, ITypeRelationshipClassifier, IBaseTypeResolver, ICalledMethodResolver,
        ITypeOperandResolver, ISymbolFormatter, IManagedAssemblyImageReader
    {
        private readonly ManagedAssembly _assembly;
        private readonly MetadataCompilationSnapshot _metadata;
        private readonly byte[] _image;
        internal AssemblyIdentity Assembly => _assembly.Identity;
        internal CilMethodBody Input { get; }
        internal CilMethodBody Specialized { get; }
        internal MethodInstanceModel? Query { get; set; }
        internal int ConstructorResolutions { get; private set; }
        internal int Specializations { get; private set; }
        internal List<MethodDefinitionModel> MethodResolutions { get; } = [];

        // assemblyQueryMembers: 1 adds RuntimeAssembly.Find, 2 also Assembly.GetEntryAssembly(), 3 also the type table's
        // EntryAssembly reader; Find beside a same-named instance method, which is not the one.
        internal Fixture(bool withAssembly = false, bool withAssemblyOf = false, bool withTypeAssembly = false,
            int assemblyQueryMembers = 0, bool withQueries = true)
        {
            // A metadata-only in-memory assembly exercises factory composition;
            // behavioral inputs are supplied through the interfaces below.
            var metadata = new MetadataBuilder();
            metadata.AddModule(0, metadata.GetOrAddString("AttributeComposition"), default, default, default);
            metadata.AddAssembly(metadata.GetOrAddString("AttributeComposition"), new(1, 0), default, default, 0, 0);
            var methodRow = 1;
            AddType("System", "Object");
            if (withQueries) AddType("System", "Attribute", ("IsDefined", true, 0));
            else AddType("System", "Attribute");
            if (withTypeAssembly) AddType("System", "Type", ("get_Assembly", false, 0));
            else AddType("System", "Type");
            AddType("System.Reflection", "MemberInfo");
            AddType("System.Reflection", "ICustomAttributeProvider");
            AddType("System.Reflection", "CustomAttributeExtensions");
            AddType("System", "Nullable", ("Other", true, 0), ("GetUnderlyingType", false, 0), ("GetUnderlyingType", true, 1));
            AddType("System", "Nullable`1");
            AddType("System.Reflection", "AmbiguousMatchException", ("Other", false, 0),
                (".ctor", true, 0), (".ctor", false, 1), (".ctor", false, 0));
            AddType("System", "NullReferenceException", ("Other", false, 0), (".ctor", false, 1), (".ctor", false, 0));
            AddType("System", "ArgumentNullException", ("Other", false, 1), (".ctor", false, 0), (".ctor", false, 1));
            AddType("System", "SerializableAttribute", ("Other", false, 0));
            AddType("System.Runtime.InteropServices", "ComImportAttribute");
            AddType("System.Runtime.InteropServices", "StructLayoutAttribute");
            AddType("System", "AttributeUsageAttribute");
            AddType("System", "Action`1", ("Other", false, 0), (".ctor", false, 0));
            AddType("System.Runtime.CompilerServices", "RuntimeCustomAttributes", ("Other", true, 0), ("ApplySetter", true, 0));
            if (withAssembly && assemblyQueryMembers >= 2)
                AddType("System.Reflection", "Assembly", ("GetCustomAttributes", false, 0), ("GetEntryAssembly", true, 0));
            else if (withAssembly) AddType("System.Reflection", "Assembly", ("GetCustomAttributes", false, 0));
            if (withAssemblyOf && assemblyQueryMembers >= 1)
                AddType("System.Reflection", "RuntimeAssembly", ("Of", true, 0), ("Find", false, 0), ("Find", true, 1));
            else if (withAssemblyOf) AddType("System.Reflection", "RuntimeAssembly", ("Of", true, 0));
            if (assemblyQueryMembers >= 3) AddType("System", "RuntimeTypeTable", ("EntryAssembly", true, 0));
            var image = new BlobBuilder();
            new ManagedPEBuilder(new(imageCharacteristics: Characteristics.Dll), new(metadata), new()).Serialize(image);
            _image = image.ToArray();
            _assembly = new ManagedAssemblyLoader(this, new ValueTypeDefinitionStackKindResolver(),
                new NativeImportDeclarationReader(new NativeParameterFactsReader(), new NativeImportAttributeReader()), new NativeCallbackDeclarationReader()).Load("memory.dll");
            var unrelated = new TypeDefinitionModel(new(new("Application"), 0x02000001),
                "System", "Attribute", false, [], []);
            _metadata = new([_assembly], Assembly, [.. _assembly.Types.Values, unrelated],
                [.. _assembly.Methods.Values], []);
            Input = new(new(new(Assembly, 0x060000fe), FindType("System.Object", "a test").Key, "Run", true,
                MethodSignatureModel.Create(CliValueKind.Void), 0), 0, [], []);
            Specialized = Input with { Instructions = [new(0, 1, CilOperation.Nop, new CilOperand.None())], MaxStack = 1 };

            void AddType(string ns, string name, params (string Name, bool Static, int Parameters)[] methods)
            {
                metadata.AddTypeDefinition(TypeAttributes.Public, metadata.GetOrAddString(ns),
                    metadata.GetOrAddString(name), default, MetadataTokens.FieldDefinitionHandle(1),
                    MetadataTokens.MethodDefinitionHandle(methodRow));
                foreach (var method in methods)
                {
                    var signature = new BlobBuilder();
                    new BlobEncoder(signature).MethodSignature(isInstanceMethod: !method.Static)
                        .Parameters(method.Parameters, result => result.Void(), parameters =>
                        {
                            if (method.Parameters != 0) parameters.AddParameter().Type().Int32();
                        });
                    metadata.AddMethodDefinition(MethodAttributes.Public | (method.Static ? MethodAttributes.Static : 0),
                        MethodImplAttributes.IL, metadata.GetOrAddString(method.Name), metadata.GetOrAddBlob(signature),
                        -1, MetadataTokens.ParameterHandle(1));
                    methodRow++;
                }
            }
        }

        internal IMethodSpecializer Create(bool includeContracts = true) => Services(includeContracts).Specializer;

        internal AttributeQueryServices Services(bool includeContracts = true) =>
            ((IAttributeQueryMethodSpecializerFactory)new AttributeQueryMethodSpecializerFactory(new MetadataCompilationMaterializationFactory(), new TypeNamesakeResolver())).Create(this,
                includeContracts ? _metadata : _metadata with { Types = [FindType("System.Object", "a test")] },
                this, this, this, this, this, this, this, this, this, this, this, this);

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Assert.Same(Input, body);
            Specializations++;
            return Specialized;
        }

        public MethodInstanceModel ResolveMethodInstance(AssemblyIdentity source, int metadataToken,
            string methodDisplayName, int ilOffset, CliGenericContext? genericContext = null)
        {
            var method = GetMethod(new(source, metadataToken));
            if (methodDisplayName is "get_Assembly" or "GetEntryAssembly" or "Find")
            {
                // The methods a query on an assembly known only at run time calls to reach the Assembly it compares with.
                Assert.Equal(methodDisplayName, method.Name);
                MethodResolutions.Add(method);
                return new(method, GetTypeIdentity(method.DeclaringType), [], method.Signature);
            }
            // The exceptions the lowered queries throw: an ambiguous singular query, and a run-time Type query's null
            // target (ArgumentNullException(paramName) for Attribute's statics and the extensions).
            var declaring = _assembly.Types.Values.Single(type => type.Key == method.DeclaringType).FullName;
            Assert.True(declaring is "System.Reflection.AmbiguousMatchException" or "System.NullReferenceException" or
                "System.ArgumentNullException", declaring);
            Assert.Equal(".ctor", methodDisplayName);
            Assert.False(method.IsStatic);
            Assert.Equal(declaring == "System.ArgumentNullException" ? 1 : 0, method.Signature.ParameterTypes.Length);
            Assert.Equal(0, ilOffset);
            Assert.Null(genericContext);
            ConstructorResolutions++;
            return new(method, GetTypeIdentity(method.DeclaringType), [], method.Signature);
        }

        internal List<string> Found { get; } = [];
        internal List<string> Features { get; } = [];
        public TypeDefinitionModel FindType(string fullName, string feature)
        {
            if (feature != "a test")
            {
                Found.Add(fullName);
                Features.Add(feature);
            }
            return _assembly.Types.Values.Single(type => type.FullName == fullName);
        }
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => _assembly.Types[key.MetadataToken];
        public MethodDefinitionModel GetMethod(EntityKey key) => _assembly.Methods[key.MetadataToken];
        public CliTypeIdentity GetTypeIdentity(EntityKey type) => CliTypeIdentity.FromDefinition(GetTypeDefinition(type));
        public MethodInstanceModel? Resolve(CilInstruction instruction) => Query;
        public string Format(MethodDefinitionModel method) => method.Name;
        public FieldDefinitionModel GetField(EntityKey key) => throw new NotSupportedException();
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => throw new NotSupportedException();
        public TypeRelationship Classify(CliTypeIdentity candidate, CliTypeIdentity target) => throw new NotSupportedException();
        public CliTypeIdentity? Resolve(CliTypeIdentity type) => throw new NotSupportedException();
        public CliTypeIdentity Resolve(CilInstruction instruction, MethodInstanceModel? methodInstance) => throw new NotSupportedException();
        public string Format(EntityKey key) => throw new NotSupportedException();
        public byte[] Read(string path)
        {
            Assert.Equal("memory.dll", path);
            return _image;
        }
        public void Dispose() => _assembly.Dispose();
    }
}
