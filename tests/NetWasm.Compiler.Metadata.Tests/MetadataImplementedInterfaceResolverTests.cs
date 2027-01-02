// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Tests;

public sealed class MetadataImplementedInterfaceResolverTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConcurrentColdQueriesPreserveClosedInterfaceResults(bool sameType)
    {
        var definition = new TypeDefinitionModel(new(new("Test"), 0x02000001),
            "Test", "Container`1", false, [], [])
        { GenericArity = 1 };
        var firstArgument = CliTypeIdentity.Named(new("Test"), "Test", "IFirst", false);
        var secondArgument = sameType ? firstArgument :
            CliTypeIdentity.Named(new("Test"), "Test", "ISecond", false);
        var firstType = CliTypeIdentity.GenericInstantiation(Identity(definition), [firstArgument]);
        var secondType = CliTypeIdentity.GenericInstantiation(Identity(definition), [secondArgument]);
        using var overlap = new Barrier(2);
        var signatures = new OverlappingSignatureTypeResolver(overlap);
        var resolver = Create(definition,
            Snapshot(definition, [MetadataTokens.EntityHandle(0x01000001)]), signatures);

        var first = Task.Factory.StartNew(
            () => ((IImplementedInterfaceResolver)resolver).GetInterfaces(firstType),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        var second = Task.Factory.StartNew(
            () => ((IImplementedInterfaceResolver)resolver).GetInterfaces(secondType),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        var results = await Task.WhenAll(first, second);

        Assert.Equal(firstArgument, Assert.Single(results[0]));
        Assert.Equal(secondArgument, Assert.Single(results[1]));
        Assert.Equal(results[0], ((IImplementedInterfaceResolver)resolver).GetInterfaces(firstType));
        Assert.Equal(results[1], ((IImplementedInterfaceResolver)resolver).GetInterfaces(secondType));
        Assert.Equal(2, signatures.Calls);
    }

    private sealed class OverlappingSignatureTypeResolver(Barrier overlap) : IMetadataSignatureTypeResolver
    {
        private int _calls;
        internal int Calls => _calls;

        public CliTypeIdentity Resolve(MetadataAssemblySnapshot source, EntityHandle handle,
            CliGenericContext? genericContext = null)
        {
            if (Interlocked.Increment(ref _calls) <= 2 &&
                !overlap.SignalAndWait(TimeSpan.FromMinutes(10)))
            {
                throw new TimeoutException("Concurrent requests did not overlap.");
            }
            return genericContext!.Value.TypeArguments[0];
        }
    }

    [Fact]
    public void GetInterfacesResolvesEveryHandleWithClosedTypeArguments()
    {
        var definition = new TypeDefinitionModel(
            new(new("Test"), 0x02000001),
            "Test",
            "Container`1",
            false,
            [],
            [])
        {
            GenericArity = 1,
        };
        var firstHandle = MetadataTokens.EntityHandle(0x01000001);
        var secondHandle = MetadataTokens.EntityHandle(0x01000002);
        var first = CliTypeIdentity.Named(new("Test"), "Test", "IFirst", false);
        var second = CliTypeIdentity.Named(new("Test"), "Test", "ISecond", false);
        var snapshot = Snapshot(definition, [firstHandle, secondHandle]);
        var signatures = new RecordingSignatureTypeResolver(
            new Dictionary<EntityHandle, CliTypeIdentity>
            {
                [firstHandle] = first,
                [secondHandle] = second,
            });
        var resolver = Create(definition, snapshot, signatures);
        var closed = CliTypeIdentity.GenericInstantiation(
            Identity(definition),
            [CliTypeIdentity.Primitive("i4", CliValueKind.I4)]);

        var result = ((IImplementedInterfaceResolver)resolver).GetInterfaces(closed);
        var cachedInterfaces = ((IImplementedInterfaceResolver)resolver).GetInterfaces(closed);

        Assert.True(result == cachedInterfaces);

        Assert.Collection(
            result,
            item => Assert.Same(first, item),
            item => Assert.Same(second, item));
        Assert.All(signatures.Contexts, context =>
            Assert.Equal(closed.TypeArguments, context.TypeArguments));
    }

    [Fact]
    public void GetInterfacesReturnsEmptyForTypeWithoutDeclarations()
    {
        var definition = new TypeDefinitionModel(
            new(new("Test"), 0x02000001),
            "Test",
            "Plain",
            false,
            [],
            []);
        var resolver = Create(
            definition,
            Snapshot(definition, []),
            new RecordingSignatureTypeResolver(
                new Dictionary<EntityHandle, CliTypeIdentity>()));

        Assert.Empty(
            ((IImplementedInterfaceResolver)resolver).GetInterfaces(
                Identity(definition)));
    }

    private static MetadataImplementedInterfaceResolver Create(
        TypeDefinitionModel definition,
        MetadataAssemblySnapshot snapshot,
        IMetadataSignatureTypeResolver signatures)
    {
        var sources = new MetadataDefinitionSourceResolver(new MetadataAssemblyResolver(
            ImmutableDictionary<string, MetadataAssemblySnapshot>.Empty.Add(
                snapshot.Identity.Name,
                snapshot),
            ImmutableDictionary<string, string>.Empty,
            MetadataActorTestData.CreateAvailabilityValidator()), ImmutableDictionary<EntityKey, MetadataAssemblySnapshot>.Empty);
        return new(
            new StubTypeDefinitionResolver(definition),
            sources,
            signatures);
    }

    private static MetadataAssemblySnapshot Snapshot(
        TypeDefinitionModel definition,
        ImmutableArray<EntityHandle> interfaces) => new(
            definition.Key.Assembly,
            null!,
            new Dictionary<int, TypeDefinitionModel>(),
            new Dictionary<int, FieldDefinitionModel>(),
            new Dictionary<int, MethodDefinitionModel>(),
            new Dictionary<int, EntityHandle>(),
            new Dictionary<int, ImmutableArray<EntityHandle>>
            {
                [definition.Key.MetadataToken] = interfaces,
            });

    private static CliTypeIdentity Identity(TypeDefinitionModel definition) =>
        CliTypeIdentity.Named(
            definition.Key.Assembly,
            definition.Namespace,
            definition.Name,
            definition.IsValueType);

    private sealed class StubTypeDefinitionResolver(TypeDefinitionModel result) :
        ITypeDefinitionResolver
    {
        public TypeDefinitionModel ResolveTypeIdentity(CliTypeIdentity identity) => result;
    }

    private sealed class RecordingSignatureTypeResolver(
        IReadOnlyDictionary<EntityHandle, CliTypeIdentity> results) :
        IMetadataSignatureTypeResolver
    {
        internal List<CliGenericContext> Contexts { get; } = [];

        public CliTypeIdentity Resolve(
            MetadataAssemblySnapshot source,
            EntityHandle handle,
            CliGenericContext? genericContext = null)
        {
            Contexts.Add(genericContext!.Value);
            return results[handle];
        }
    }
}
