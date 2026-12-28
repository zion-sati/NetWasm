// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.MethodLookups;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.MethodLookups;

public sealed class MethodLookupResolverTests
{
    private readonly LookupWorld _world = new();
    private readonly CliTypeIdentity _root;
    private readonly CliTypeIdentity _leaf;

    public MethodLookupResolverTests()
    {
        _root = _world.Type("Root");
        _leaf = _world.Type("Leaf", _root);
    }

    [Fact]
    public void TheMostDerivedExactMethodWins()
    {
        _world.Method(_root, "Run", [LookupWorld.Int]);
        _world.Method(_leaf, "Other", [LookupWorld.Int]);
        _world.Method(_leaf, "Run", []);
        var hides = _world.Method(_leaf, "Run", [LookupWorld.Int]);

        var answer = Resolve(_leaf, LookupFlags.Default, LookupWorld.Int);

        Assert.False(answer.IsDeclined);
        Assert.Equal((_leaf, hides.Key, false), (answer.Member!.Type, answer.Member.Method!.Definition.Key, answer.Member.OwnTypeOnly));
    }

    [Fact]
    public void AnInheritedMethodIsFoundUnlessOnlyTheTypesOwnAreAskedFor()
    {
        var inherited = _world.Method(_root, "Run", []);

        Assert.Equal(inherited.Key, Resolve(_leaf, LookupFlags.Default).Member!.Method!.Definition.Key);
        Assert.Equal(default, Resolve(_leaf, LookupFlags.Default | LookupFlags.DeclaredOnly));
    }

    [Fact]
    public void APrivateOrStaticMethodCountsOnlyOnTheTypeItself()
    {
        _world.Method(_root, "Run", [], isPublic: false, isPrivate: true);
        _world.Method(_root, "Run", [LookupWorld.Int], isStatic: true);

        Assert.True(Resolve(_root, Lookups.Everything).Member!.OwnTypeOnly);
        Assert.True(Resolve(_root, Lookups.Everything, LookupWorld.Int).Member!.OwnTypeOnly);
        Assert.Equal(default, Resolve(_leaf, Lookups.Everything));
        Assert.Equal(default, Resolve(_leaf, Lookups.Everything, LookupWorld.Int));
    }

    [Fact]
    public void TheFlagsChooseStaticAndNonPublicMethods()
    {
        _world.Method(_root, "Run", [], isStatic: true);
        _world.Method(_root, "Run", [LookupWorld.Int], isPublic: false);

        Assert.Null(Resolve(_root, LookupFlags.Instance | LookupFlags.Public).Member);
        Assert.NotNull(Resolve(_root, LookupFlags.Static | LookupFlags.Public).Member);
        Assert.Null(Resolve(_root, LookupFlags.Default, LookupWorld.Int).Member);
        Assert.NotNull(Resolve(_root, LookupFlags.Instance | LookupFlags.NonPublic, LookupWorld.Int).Member);
    }

    // Only where no exact method comes first.
    [Fact]
    public void AnOverloadThatAcceptsTheTypesDeclines()
    {
        _world.Method(_leaf, "Run", [LookupWorld.Long]);
        Assert.Equal(LookupAnswer.Declined, Resolve(_leaf, LookupFlags.Default, LookupWorld.Int));
        Assert.Equal(default, Resolve(_leaf, LookupFlags.Default, LookupWorld.Text));

        _world.Method(_root, "Run", [LookupWorld.Int]);
        Assert.False(Resolve(_leaf, LookupFlags.Default, LookupWorld.Int).IsDeclined);
    }

    [Fact]
    public void AGenericMethodOfTheNameDeclines()
    {
        _world.Method(_leaf, "Run", [], arity: 1);
        _world.Method(_leaf, "Run", []);

        Assert.Equal(LookupAnswer.Declined, Resolve(_leaf, LookupFlags.Default));
    }

    // Its Get, Set and Address are methods no class lists.
    [Theory]
    [InlineData("Get", 2, 0, true)]
    [InlineData("Address", 1, 0, true)]
    [InlineData("Set", 2, 1, true)]
    [InlineData("Set", 1, 2, false)]
    [InlineData("Get", 1, 1, false)]
    [InlineData("Clone", 1, 0, false)]
    public void AnArraysOwnAccessorsDecline(string name, int indices, int others, bool declines)
    {
        CliTypeIdentity[] parameters = [.. System.Linq.Enumerable.Repeat(LookupWorld.Int, indices), .. System.Linq.Enumerable.Repeat(LookupWorld.Text, others)];
        foreach (var array in new[] { CliTypeIdentity.SzArray(LookupWorld.Int), CliTypeIdentity.Array(LookupWorld.Int, 2) })
        {
            var answer = Resolver(new NoChain()).Resolve(array, Lookups.Of(MemberLookupKind.Method, name, LookupFlags.Default, parameters));
            Assert.Equal(declines, answer.IsDeclined);
        }
        Assert.False(Resolve(_root, LookupFlags.Default, name, parameters).IsDeclined);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => Resolver(new NoChain()).Resolve(null!, Lookups.Of(MemberLookupKind.Method, "Run", 0)));
        Assert.Throws<ArgumentNullException>(() => Resolver(new NoChain()).Resolve(_root, null!));
    }

    private LookupAnswer Resolve(CliTypeIdentity type, int flags, params CliTypeIdentity[] parameters) => Resolve(type, flags, "Run", parameters);

    private LookupAnswer Resolve(CliTypeIdentity type, int flags, string name, CliTypeIdentity[] parameters) =>
        Resolver(new WorldChains(_world)).Resolve(type, Lookups.Of(MemberLookupKind.Method, name, flags, parameters));

    private MethodLookupResolver Resolver(ILookupTypeChainReader chains) =>
        new(chains, _world, _world, new DeclaredMethodResolver(_world, _world), new AcceptedPairs((LookupWorld.Long, LookupWorld.Int)));

    private sealed class NoChain : ILookupTypeChainReader
    {
        public System.Collections.Generic.IEnumerable<CliTypeIdentity> Read(CliTypeIdentity runtimeType) => [];
    }
}
