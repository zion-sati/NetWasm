// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.MethodLookups;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.MethodLookups;

public sealed class PropertyLookupResolverTests
{
    private readonly LookupWorld _world = new();
    private readonly CliTypeIdentity _root;
    private readonly CliTypeIdentity _leaf;
    private readonly Declared _declared = new();

    public PropertyLookupResolverTests()
    {
        _root = _world.Type("Root");
        _leaf = _world.Type("Leaf", _root);
    }

    [Fact]
    public void TheMostDerivedPropertyOfOneSignatureWins()
    {
        _declared.Add(_root, LookupWorld.Int);
        var hides = _declared.Add(_leaf, LookupWorld.Int);

        Assert.Same(hides, Resolve(_leaf, LookupFlags.Default).Member);
        Assert.NotNull(Resolve(_root, LookupFlags.Default).Member);
    }

    [Fact]
    public void PropertiesOfDifferentSignaturesDecline()
    {
        _declared.Add(_root, LookupWorld.Int);
        _declared.Add(_leaf, LookupWorld.Text);
        Assert.Equal(LookupAnswer.Declined, Resolve(_leaf, LookupFlags.Default));
        Assert.False(Resolve(_leaf, LookupFlags.Default | LookupFlags.DeclaredOnly).IsDeclined);

        var indexed = _world.Type("Indexed");
        _declared.Add(indexed, LookupWorld.Int, index: LookupWorld.Int);
        _declared.Add(indexed, LookupWorld.Int, index: LookupWorld.Text);
        Assert.Equal(LookupAnswer.Declined, Resolve(indexed, LookupFlags.Default));
    }

    [Fact]
    public void APropertyOfItsOwnTypeOnlyIsNotInherited()
    {
        _declared.Add(_root, LookupWorld.Int, ownTypeOnly: true);

        Assert.NotNull(Resolve(_root, LookupFlags.Default).Member);
        Assert.Equal(default, Resolve(_leaf, LookupFlags.Default));
    }

    [Fact]
    public void AReturnTypeMustBeThePropertys()
    {
        var property = _declared.Add(_root, LookupWorld.Int);

        Assert.Same(property, Resolve(_root, LookupFlags.Default, LookupWorld.Int).Member);
        Assert.Equal(default, Resolve(_root, LookupFlags.Default, LookupWorld.Text));
    }

    [Fact]
    public void TheIndexParametersChooseAnIndexer()
    {
        _declared.Add(_root, LookupWorld.Int, index: LookupWorld.Long);
        var exact = _declared.Add(_root, LookupWorld.Int, index: LookupWorld.Int);

        Assert.Same(exact, Resolve(_root, LookupFlags.Default, null, LookupWorld.Int).Member);
        Assert.Same(exact, Resolve(_root, LookupFlags.Default, LookupWorld.Int, LookupWorld.Int).Member);
    }

    [Fact]
    public void AnIndexerThatOnlyAcceptsTheTypesDeclines()
    {
        _declared.Add(_root, LookupWorld.Long, index: LookupWorld.Long);

        Assert.Equal(LookupAnswer.Declined, Resolve(_root, LookupFlags.Default, null, LookupWorld.Int));
        Assert.Equal(LookupAnswer.Declined, Resolve(_root, LookupFlags.Default, LookupWorld.Int, LookupWorld.Int));
        Assert.Equal(default, Resolve(_root, LookupFlags.Default, LookupWorld.Text, LookupWorld.Int));
        Assert.Equal(default, Resolve(_root, LookupFlags.Default, LookupWorld.Text, LookupWorld.Long));
        Assert.Equal(default, Resolve(_root, LookupFlags.Default, null, LookupWorld.Text));
        Assert.Equal(default, Resolve(_root, LookupFlags.Default, null, LookupWorld.Int, LookupWorld.Int));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => Resolver().Resolve(null!, Lookups.Of(MemberLookupKind.Property, "Value", 0)));
        Assert.Throws<ArgumentNullException>(() => Resolver().Resolve(_root, null!));
    }

    private LookupAnswer Resolve(CliTypeIdentity type, int flags, CliTypeIdentity? returnType = null, params CliTypeIdentity[] index) =>
        Resolver().Resolve(type, Lookups.Of(MemberLookupKind.Property, "Value", flags, index) with { ReturnType = returnType });

    private PropertyLookupResolver Resolver() =>
        new(new WorldChains(_world), _declared, new AcceptedPairs((LookupWorld.Long, LookupWorld.Int)));

    private sealed class Declared : IDeclaredPropertyReader
    {
        private readonly Dictionary<CliTypeIdentity, List<LookupMember>> _members = [];

        public LookupMember Add(CliTypeIdentity owner, CliTypeIdentity propertyType, bool ownTypeOnly = false, params CliTypeIdentity[] index)
        {
            var member = new LookupMember(owner, null, null, ownTypeOnly, propertyType, [.. index]) { IsProperty = true };
            if (!_members.TryGetValue(owner, out var members)) _members.Add(owner, members = []);
            members.Add(member);
            return member;
        }

        public ImmutableArray<LookupMember> Read(CliTypeIdentity type, MemberLookup lookup) =>
            _members.TryGetValue(type, out var members) ? [.. members] : [];
    }
}
