// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.EditedMethodFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

// A call is there three times: as the method it names, as the definition of it, and as its site.
public sealed class DirectlyCalledMethodReaderTests
{
    private static readonly MethodInstanceModel Caller = Method(0x06000001);
    private static readonly MethodInstanceModel Callee = Method(0x06000002);
    private static readonly ProgramItemHasher Hasher = new();

    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual)]
    [InlineData(CilOperation.NewObject)]
    public void ACallOfAMethodsOwnCodeIsGivenInEachForm(CilOperation operation)
    {
        var method = new ReachabilityMethodReference(operation, Callee);
        var entity = new ReachabilityEntityReference(operation, Callee.Definition.Key);
        var site = Site(ManagedCallOperation.Direct, Callee);

        Assert.Equal(
        [
            new(Hasher.Hash(ProgramItemKinds.CalledMethods, ProgramItemNames.Of(method)), Callee.Definition),
            new(Hasher.Hash(ProgramItemKinds.NamedEntities, ProgramItemNames.Of(entity)), Callee.Definition),
            new(Hasher.Hash(ProgramItemKinds.CallSites, ProgramItemNames.Of(site)), Callee.Definition),
        ], Read([method], [entity], [site]));
    }

    // Its receiver's type says which method runs.
    [Fact]
    public void AVirtualCallIsNotOneMethods()
    {
        var called = Method(0x06000003, isVirtual: true);

        Assert.Empty(Read([new(CilOperation.CallVirtual, called)], [new(CilOperation.CallVirtual, called.Definition.Key)],
            [Site(ManagedCallOperation.Virtual, called)], called));
        Assert.Equal(3, Read([new(CilOperation.Call, called)], [new(CilOperation.Call, called.Definition.Key)],
            [Site(ManagedCallOperation.Direct, called)], called).Count());
    }

    [Fact]
    public void WhatIsNoCallIsNotGiven() => Assert.Empty(Read([new(CilOperation.LoadFunction, Callee)],
        [new(CilOperation.LoadFunction, Callee.Definition.Key)],
        [Site(ManagedCallOperation.LoadFunction, Callee), Site(ManagedCallOperation.Direct, Callee) with { ConstrainedType = Callee.DeclaringType }]));

    // The definition of a generic method has no code.
    [Fact]
    public void AnInstantiationIsGivenAndItsDefinitionIsNot()
    {
        var generic = Instantiation(0x06000002);
        var method = new ReachabilityMethodReference(CilOperation.Call, generic);
        var site = Site(ManagedCallOperation.Direct, generic);

        Assert.Equal(
        [
            new(Hasher.Hash(ProgramItemKinds.CalledMethods, ProgramItemNames.Of(method)), generic.Definition, generic),
            new(Hasher.Hash(ProgramItemKinds.CallSites, ProgramItemNames.Of(site)), generic.Definition, generic),
        ], Read([method], [new(CilOperation.Call, generic.Definition.Key)], [site], generic));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("hasher", () => new DirectlyCalledMethodReader(null!));
        Assert.Throws<ArgumentNullException>("analysis", () => new DirectlyCalledMethodReader(Hasher).Read(null!, NoSites, EditedMethodFixtures.Metadata()));
        Assert.Throws<ArgumentNullException>("metadata", () => new DirectlyCalledMethodReader(Hasher).Read(EditedMethodFixtures.Analysis(Caller), NoSites, null!));
        Assert.Throws<ArgumentNullException>("sites", () => new DirectlyCalledMethodReader(Hasher).Read(EditedMethodFixtures.Analysis(Caller), null!, EditedMethodFixtures.Metadata()));
    }

    private static ManagedCallSite Site(ManagedCallOperation operation, MethodInstanceModel target) =>
        new(new(new(Caller.CanonicalName), 3), operation, new(target.CanonicalName), target, null);

    private static IEnumerable<CalledMethod> Read(ReachabilityMethodReference[] methods, ReachabilityEntityReference[] entities,
        ManagedCallSite[] sites, MethodInstanceModel? callee = null)
    {
        var analysis = EditedMethodFixtures.Analysis(Caller);
        return new DirectlyCalledMethodReader(Hasher).Read(analysis with
        {
            Instructions = analysis.Instructions with { Methods = [.. methods], Entities = [.. entities], CallSites = [.. sites] },
        }, NoSites, EditedMethodFixtures.Metadata(methods: new Definitions(callee ?? Callee)));
    }

    private sealed class Definitions(MethodInstanceModel callee) : IMethodRepository
    {
        public MethodDefinitionModel GetMethod(EntityKey key) => callee.Definition;
    }
}
