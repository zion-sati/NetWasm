// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.MethodLookups;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.MethodLookups;

public sealed class FieldLookupResolverTests
{
    private readonly LookupWorld _world = new();
    private readonly CliTypeIdentity _root;
    private readonly CliTypeIdentity _leaf;

    public FieldLookupResolverTests()
    {
        _root = _world.Type("Root");
        _leaf = _world.Type("Leaf", _root);
    }

    [Fact]
    public void TheMostDerivedFieldWins()
    {
        _world.Field(_root, "Value", LookupWorld.Int);
        _world.Field(_leaf, "Other", LookupWorld.Int);
        var inherited = Resolve(_leaf, LookupFlags.Default);
        var hides = _world.Field(_leaf, "Value", LookupWorld.Text);

        Assert.Equal(_root, inherited.Member!.Type);
        var member = Resolve(_leaf, LookupFlags.Default).Member!;
        Assert.Equal((_leaf, hides.Key, LookupWorld.Text), (member.Type, member.Field!.Definition.Key, member.MemberType));
    }

    [Fact]
    public void AFieldOfAGenericTypeHasItsArguments()
    {
        var list = _world.Type("List", arity: 1);
        _world.Field(list, "Value", CliTypeIdentity.GenericParameter(method: false, 0));
        var made = CliTypeIdentity.GenericInstantiation(list, [LookupWorld.Text]);

        Assert.Equal(LookupWorld.Text, Resolve(made, LookupFlags.Default).Member!.MemberType);
    }

    [Fact]
    public void APrivateOrStaticFieldCountsOnlyOnTheTypeItself()
    {
        _world.Field(_root, "Value", LookupWorld.Int, isPublic: false, isPrivate: true);
        Assert.True(Resolve(_root, Lookups.Everything).Member!.OwnTypeOnly);
        Assert.Equal(default, Resolve(_leaf, Lookups.Everything));

        _world.Field(_leaf, "Value", LookupWorld.Int, isStatic: true);
        Assert.True(Resolve(_leaf, Lookups.Everything).Member!.OwnTypeOnly);
    }

    [Fact]
    public void TheFlagsChooseWhatIsFound()
    {
        _world.Field(_root, "Value", LookupWorld.Int, isStatic: true, isPublic: false);
        Assert.Equal(default, Resolve(_root, LookupFlags.Instance | LookupFlags.NonPublic));
        Assert.Equal(default, Resolve(_root, LookupFlags.Static | LookupFlags.Public));
        Assert.NotNull(Resolve(_root, LookupFlags.Static | LookupFlags.NonPublic).Member);

        var middle = _world.Type("Middle", _world.Type("Base"));
        _world.Field(_world.Resolve(middle)!, "Value", LookupWorld.Int);
        Assert.NotNull(Resolve(middle, LookupFlags.Default).Member);
        Assert.Equal(default, Resolve(middle, LookupFlags.Default | LookupFlags.DeclaredOnly));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => Resolver().Resolve(null!, Lookups.Of(MemberLookupKind.Field, "Value", 0)));
        Assert.Throws<ArgumentNullException>(() => Resolver().Resolve(_root, null!));
    }

    private LookupAnswer Resolve(CliTypeIdentity type, int flags) => Resolver().Resolve(type, Lookups.Of(MemberLookupKind.Field, "Value", flags));

    private FieldLookupResolver Resolver() => new(new WorldChains(_world), _world, _world);
}
