// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// A static access may run its type's initializer exactly where the emitted code checks one: the type declares its
// assembly's module initializer (kept whatever it stores), or it has an initializer with effects and either it is
// generic (each instantiation keeps its check) or the static data does not hold what the initializer stores. Each
// type is classified once.
public sealed class StaticAccessInitializerClassifierTests
{
    private static readonly AssemblyIdentity Assembly = new("static-access-initializers");
    private static readonly EntityKey TypeKey = new(Assembly, 0x02000001);
    private static readonly EntityKey OtherType = new(Assembly, 0x02000002);
    private static readonly MethodDefinitionModel Initializer = Method(0x06000001, TypeKey);

    [Fact]
    public void ATypeWithoutAnInitializerRunsNone()
    {
        var resolvers = new Resolvers(initializer: null, preinitialized: false, module: null);

        Assert.False(resolvers.Classifier(Type(genericArity: 0)).MayRunInitializer(TypeKey));
        Assert.Equal([Assembly], resolvers.Modules.Asked);
        Assert.Equal(0, resolvers.Preinitialized.Count);
    }

    // Preinitialized: the static data holds what the initializer stores, and nothing runs it.
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ATypeRunsItsInitializerUnlessTheStaticDataHoldsIt(bool preinitialized, bool runs)
    {
        var resolvers = new Resolvers(Initializer, preinitialized, module: null);

        Assert.Equal(runs, resolvers.Classifier(Type(genericArity: 0)).MayRunInitializer(TypeKey));
        Assert.Equal([Initializer.Key], resolvers.Preinitialized.Asked);
    }

    // Another type's module initializer is no reason to run this one's.
    [Fact]
    public void AnotherTypesModuleInitializerLeavesThePreinitializerToDecide()
    {
        var resolvers = new Resolvers(Initializer, preinitialized: true, module: Method(0x06000002, OtherType));

        Assert.False(resolvers.Classifier(Type(genericArity: 0)).MayRunInitializer(TypeKey));
        Assert.Equal([Assembly], resolvers.Modules.Asked);
        Assert.Equal(1, resolvers.Preinitialized.Count);
    }

    // Reachability keeps a module initializer whatever it stores, and the program never preinitializes it: its type's
    // accesses keep their check even when the initializer changes nothing.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheTypeOfAModuleInitializerRunsIt(bool effectFree)
    {
        var module = Method(0x06000003, TypeKey);
        var resolvers = new Resolvers(effectFree ? null : module, preinitialized: true, module);

        Assert.True(resolvers.Classifier(Type(genericArity: 0)).MayRunInitializer(TypeKey));
        Assert.Equal(0, resolvers.Initializers.Count);
        Assert.Equal(0, resolvers.Preinitialized.Count);
    }

    // Each instantiation keeps its initializer and check, whatever the definition's initializer stores.
    [Fact]
    public void AGenericTypesInitializerRuns()
    {
        var resolvers = new Resolvers(Initializer, preinitialized: true, module: null);

        Assert.True(resolvers.Classifier(Type(genericArity: 1)).MayRunInitializer(TypeKey));
        Assert.Equal(0, resolvers.Preinitialized.Count);
    }

    [Fact]
    public void EachTypeIsClassifiedOnce()
    {
        var resolvers = new Resolvers(Initializer, preinitialized: false, module: null);
        var types = new Types(Type(genericArity: 0));
        var classifier = new StaticAccessInitializerClassifier(types, resolvers.Initializers, resolvers.Preinitialized,
            resolvers.Modules);

        for (var access = 0; access < 3; access++) Assert.True(classifier.MayRunInitializer(TypeKey));

        Assert.Equal(1, types.Count);
        Assert.Equal(1, resolvers.Modules.Count);
        Assert.Equal(1, resolvers.Initializers.Count);
        Assert.Equal(1, resolvers.Preinitialized.Count);
    }

    private static TypeDefinitionModel Type(int genericArity) =>
        new(TypeKey, "App", "Holder", false, [], []) { GenericArity = genericArity };

    private static MethodDefinitionModel Method(int token, EntityKey declaringType) =>
        new(new EntityKey(Assembly, token), declaringType, ".cctor", true, MethodSignatureModel.Create(CliValueKind.Void), 1);

    private sealed class Resolvers(MethodDefinitionModel? initializer, bool preinitialized, MethodDefinitionModel? module)
    {
        public CountingInitializers Initializers { get; } = new(initializer);
        public CountingPreinitializer Preinitialized { get; } = new(preinitialized);
        public CountingModules Modules { get; } = new(module);

        public StaticAccessInitializerClassifier Classifier(TypeDefinitionModel type) =>
            new(new Types(type), Initializers, Preinitialized, Modules);
    }

    private sealed class Types(TypeDefinitionModel type) : ITypeRepository
    {
        public int Count { get; private set; }

        public TypeDefinitionModel GetTypeDefinition(EntityKey key)
        {
            Count++;
            return key == type.Key ? type : throw new KeyNotFoundException();
        }
    }

    private sealed class CountingInitializers(MethodDefinitionModel? initializer) : ITypeInitializerResolver
    {
        public int Count { get; private set; }

        public MethodDefinitionModel? Resolve(TypeDefinitionModel type)
        {
            Count++;
            return initializer;
        }
    }

    private sealed class CountingPreinitializer(bool preinitialized) : IPreinitializedTypeResolver
    {
        public List<EntityKey> Asked { get; } = [];
        public int Count => Asked.Count;

        public PreinitializedType? Resolve(EntityKey initializer)
        {
            Asked.Add(initializer);
            return preinitialized ? new PreinitializedType(TypeKey, []) : null;
        }
    }

    private sealed class CountingModules(MethodDefinitionModel? module) : IModuleInitializerResolver
    {
        public List<AssemblyIdentity> Asked { get; } = [];
        public int Count => Asked.Count;

        public bool TryResolve(AssemblyIdentity assembly, out MethodDefinitionModel initializer)
        {
            Asked.Add(assembly);
            initializer = module!;
            return module is not null;
        }
    }
}
