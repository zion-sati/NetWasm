// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Tests;

public sealed class TypeInitializerAllocationClassifierTests
{
    private static readonly AssemblyIdentity Assembly = new("InitializerAllocation");
    private static readonly EntityKey TypeKey = new(Assembly, 0x02000001);
    private static readonly EntityKey MethodKey = new(Assembly, 0x06000001);
    private static readonly EntityKey InitializerKey = new(Assembly, 0x06000002);
    private static readonly CliTypeIdentity Definition = CliTypeIdentity.Named(Assembly, "Tests", "Owner", false);
    private static readonly CliTypeIdentity Instance =
        CliTypeIdentity.GenericInstantiation(Definition, [CliTypeIdentity.FromStackKind(CliValueKind.I4)]);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnOrdinaryTypesInitializerIsLookedUpByDefinition(bool named)
    {
        var declaringType = named ? Definition : null;

        Assert.True(IsAllocating(declaringType, [InitializerKey], []));
        Assert.False(IsAllocating(declaringType, [MethodKey], [NameOf(Instance)]));
    }

    [Fact]
    public void AnInstantiationsInitializerIsLookedUpByItsName()
    {
        Assert.True(IsAllocating(Instance, [], [NameOf(Instance)]));
        Assert.False(IsAllocating(Instance, [InitializerKey], [NameOf(Definition)]));
    }

    [Fact]
    public void RejectsMissingDependencies()
    {
        Assert.Throws<ArgumentNullException>(() => new TypeInitializerAllocationClassifier(null!, new Program()));
        Assert.Throws<ArgumentNullException>(() => new TypeInitializerAllocationClassifier(new Program(), null!));
    }

    private static string NameOf(CliTypeIdentity type) => $"{type.CanonicalName}::0x{InitializerKey.MetadataToken:x8}";

    private static bool IsAllocating(CliTypeIdentity? declaringType, HashSet<EntityKey> methods, HashSet<string> constructed) =>
        new TypeInitializerAllocationClassifier(new Program(), new Program())
            .IsAllocating(TypeKey, declaringType, Lookups.Of(methods), Lookups.Of(constructed));

    // The type has a method and an initializer.
    private sealed class Program : ITypeRepository, IMethodRepository
    {
        public TypeDefinitionModel GetTypeDefinition(EntityKey key) => new(key, "Tests", "Owner", false, [], [MethodKey, InitializerKey]);

        public MethodDefinitionModel GetMethod(EntityKey key) => new(key, TypeKey, key == InitializerKey ? ".cctor" : "Method", true,
            new(CliTypeIdentity.FromStackKind(CliValueKind.Void), []), 1);
    }
}
