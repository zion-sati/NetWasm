// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.MethodLookups;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.MethodLookups;

public sealed class LookupArgumentMatcherTests
{
    private readonly LookupWorld _world = new();

    [Fact]
    public void AcceptsWhatABinderCouldPass()
    {
        var root = _world.Type("Root");
        var middle = _world.Type("Middle", root);
        var leaf = _world.Type("Leaf", middle);
        var contract = _world.Type("IContract", isInterface: true);
        var generic = CliTypeIdentity.GenericInstantiation(_world.Type("IList", arity: 1, isInterface: true), [LookupWorld.Int]);

        Assert.True(Matches(leaf, leaf));
        Assert.True(Matches(LookupWorld.Object, leaf));
        Assert.True(Matches(root, leaf));
        Assert.True(Matches(contract, leaf));
        Assert.True(Matches(generic, leaf));
        Assert.True(Matches(LookupWorld.Long, LookupWorld.Int));
        Assert.False(Matches(leaf, root));
    }

    [Fact]
    public void APrimitiveMatchesOnlyAnotherPrimitiveValue()
    {
        var box = _world.Type("Box");
        Assert.False(Matches(LookupWorld.Text, LookupWorld.Int));
        Assert.False(Matches(LookupWorld.Int, LookupWorld.Text));
        Assert.False(Matches(LookupWorld.Int, box));
        Assert.False(Matches(CliTypeIdentity.SzArray(LookupWorld.Int), LookupWorld.Int));
        Assert.False(Matches(CliTypeIdentity.Named(LookupWorld.Assembly, "Test", "Point", isValueType: true), LookupWorld.Int));
    }

    // A by-reference parameter takes only a by-reference argument, of a type the element accepts.
    [Fact]
    public void AByReferenceParameterMatchesByItsElement()
    {
        static CliTypeIdentity Ref(CliTypeIdentity type) => CliTypeIdentity.ManagedByReference(type);
        Assert.True(Matches(Ref(LookupWorld.Long), Ref(LookupWorld.Int)));
        Assert.False(Matches(Ref(LookupWorld.Text), Ref(LookupWorld.Int)));
        Assert.False(Matches(Ref(LookupWorld.Int), LookupWorld.Int));
        Assert.False(Matches(LookupWorld.Int, Ref(LookupWorld.Int)));
    }

    [Fact]
    public void RejectsMissingTypes()
    {
        Assert.Throws<ArgumentNullException>(() => Matches(null!, LookupWorld.Int));
        Assert.Throws<ArgumentNullException>(() => Matches(LookupWorld.Int, null!));
    }

    private bool Matches(CliTypeIdentity parameter, CliTypeIdentity argument) =>
        new LookupArgumentMatcher(_world, _world).Matches(parameter, argument);
}
