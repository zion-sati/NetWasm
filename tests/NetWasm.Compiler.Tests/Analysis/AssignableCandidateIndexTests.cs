// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class AssignableCandidateIndexTests
{
    private static readonly AssemblyIdentity Assembly = new("Fixture");
    private static readonly CliTypeIdentity Target = Named("Target");
    private static readonly CliTypeIdentity Open = Named("Open");
    private static readonly CliTypeIdentity Unrelated = Named("Unrelated");
    private static readonly CliTypeIdentity First = Named("First");
    private static readonly CliTypeIdentity Second = Named("Second");

    // A bounded target's candidates are the items filed under its own key and the unbounded ones, in the order given;
    // an unbounded target's are every item.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CandidatesAreTheItemsFiledUnderTheTargetsKeyAndTheUnboundedOnesInOrder(bool unboundedTarget)
    {
        var index = Index([Second, Open, Unrelated, First, Open], unboundedTarget);

        Assert.Equal(unboundedTarget ? [Second, Open, Unrelated, First, Open] : [Second, Open, First, Open],
            index.Candidates(Target));
    }

    [Fact]
    public void ATargetNoItemIsFiledUnderHasOnlyTheUnboundedOnes()
    {
        Assert.Equal([Open], Index([First, Open], unboundedTarget: false).Candidates(Unrelated));
        Assert.Equal([First], Index([First], unboundedTarget: false).Candidates(Target));
    }

    // An item is filed by its type, as the selector given names it.
    [Fact]
    public void ItemsAreFiledByTheirTypes()
    {
        var index = new AssignableCandidateIndex<(CliTypeIdentity Type, int Position)>(
            [(Unrelated, 0), (First, 1)], item => item.Type, Keys(unboundedTarget: false));

        Assert.Equal([(First, 1)], index.Candidates(Target));
    }

    [Fact]
    public void RequiresItsItemsTypesAndKeys()
    {
        var keys = Keys(unboundedTarget: false);
        Assert.Equal("items", Assert.Throws<ArgumentNullException>(() =>
            new AssignableCandidateIndex<CliTypeIdentity>(null!, type => type, keys)).ParamName);
        Assert.Equal("typeOf", Assert.Throws<ArgumentNullException>(() =>
            new AssignableCandidateIndex<CliTypeIdentity>([], null!, keys)).ParamName);
        Assert.Equal("keys", Assert.Throws<ArgumentNullException>(() =>
            new AssignableCandidateIndex<CliTypeIdentity>([], type => type, null!)).ParamName);
        Assert.Equal("target", Assert.Throws<ArgumentNullException>(() =>
            Index([], unboundedTarget: false).Candidates((TypeRelationshipKeys)null!)).ParamName);
    }

    private static AssignableCandidateIndex<CliTypeIdentity> Index(CliTypeIdentity[] types, bool unboundedTarget) =>
        new(types, type => type, Keys(unboundedTarget));

    private static KeyTable Keys(bool unboundedTarget) => new(new()
    {
        [Target] = new("target", new HashSet<string> { "target" }, unboundedTarget),
        [Open] = new("open", new HashSet<string>(), true),
        [Unrelated] = new("unrelated", new HashSet<string> { "unrelated" }, false),
        [First] = new("first", new HashSet<string> { "first", "target" }, false),
        [Second] = new("second", new HashSet<string> { "second", "target" }, false),
    });

    private static CliTypeIdentity Named(string name) => CliTypeIdentity.Named(Assembly, "Fixture", name, false);

    private sealed class KeyTable(Dictionary<CliTypeIdentity, TypeRelationshipKeys> keys) : ITypeRelationshipKeyResolver
    {
        public TypeRelationshipKeys Resolve(CliTypeIdentity type) => keys[type];
    }
}
