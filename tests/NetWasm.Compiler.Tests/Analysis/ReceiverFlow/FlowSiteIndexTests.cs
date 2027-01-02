// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

public sealed class FlowSiteIndexTests
{
    private static readonly CliTypeIdentity Dog = Named("Dog");
    private static readonly CliTypeIdentity Cat = Named("Cat");
    private static readonly CliTypeIdentity Stone = Named("Stone");
    private static readonly CliTypeIdentity Animal = Named("Animal");
    private static readonly CliTypeIdentity Pet = Named("Pet");

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new FlowSiteIndex(null!));
        var index = new FlowSiteIndex(static (_, _) => true);
        Assert.Throws<ArgumentNullException>(() => index.AddReceiver(null!));
        Assert.Throws<ArgumentNullException>(() => index.Arrived(0, null!));
        Assert.Throws<ArgumentNullException>(() => index.Bounded(0, null!, new()));
        Assert.Throws<ArgumentNullException>(() => index.Bounded(0, new FlowBound([Animal], "parameter"), null!));
        Assert.Throws<ArgumentNullException>(() => index.Sites(null!));
    }

    // A new target's type serves the calls it arrived at and those with a bound it is within, each once, in the order
    // the calls joined; a bound of the same types under another cause is the same group.
    [Fact]
    public void ATypeServesTheCallsItArrivedAtOrIsBoundedByInCallOrder()
    {
        var index = new FlowSiteIndex(Within);
        index.Arrived(4, Dog);
        index.Arrived(1, Dog);
        index.Arrived(2, Stone);
        _ = index.Bounded(3, new FlowBound([Animal], "parameter"), new());
        _ = index.Bounded(1, new FlowBound([Animal], "field"), new());
        _ = index.Bounded(0, new FlowBound([Animal, Pet], "casts"), new());
        _ = index.Bounded(5, new FlowBound([Pet], "return"), new());

        Assert.Equal([0, 1, 3, 4, 5], index.Sites(Dog));
        Assert.Equal([1, 3], index.Sites(Cat));
        Assert.Equal([2], index.Sites(Stone));
        Assert.Equal([5], index.Sites(Pet));
    }

    // A bound's receivers are those within it in the order the list gained them; each receiver is tested once for each
    // list of bound types, however many calls gain such a bound and however the list grows between them.
    [Fact]
    public void ABoundTestsEachReceiverOnceForItsTypes()
    {
        var asked = new List<(CliTypeIdentity, CliTypeIdentity)>();
        var index = new FlowSiteIndex((type, bound) =>
        {
            asked.Add((type, bound.Types[0]));
            return Within(type, bound);
        });
        index.AddReceiver(Stone);
        index.AddReceiver(Cat);

        // Numbered as they were added: Stone 0, Cat 1, Dog 2.
        Assert.Equal([1], index.Bounded(0, new FlowBound([Animal], "parameter"), new()));
        index.AddReceiver(Dog);
        Assert.Equal([1, 2], index.Bounded(1, new FlowBound([Animal], "field"), new()));
        Assert.Equal([2], index.Bounded(1, new FlowBound([Pet], "field"), new()));
        Assert.Equal(
            [(Stone, Animal), (Cat, Animal), (Dog, Animal), (Stone, Pet), (Cat, Pet), (Dog, Pet)], asked);
    }

    // A call that gains a second bound is given only the receivers it has not dispatched for.
    [Fact]
    public void ABoundLeavesOutTheReceiversTheCallDispatchedFor()
    {
        var index = new FlowSiteIndex(Within);
        index.AddReceiver(Cat);
        index.AddReceiver(Stone);
        index.AddReceiver(Dog);
        var dispatched = new ReceiverNumberSet();
        dispatched.Add(0);

        Assert.Equal([2], index.Bounded(0, new FlowBound([Animal], "parameter"), dispatched));
    }

    // The calls a receiver's new target serves are read from what each bound's group tested of the list's receivers,
    // so a receiver is tested once for each list of bound types, by the query or by a bound, whichever comes first; a
    // type the list has not gained is tested for the query alone. The answers are those of testing every bound.
    [Fact]
    public void AReceiversCallsReuseEachBoundsTestsOfTheListsReceivers()
    {
        var asked = new List<(CliTypeIdentity, CliTypeIdentity)>();
        var index = new FlowSiteIndex((type, bound) =>
        {
            asked.Add((type, bound.Types[0]));
            return Within(type, bound);
        });
        index.AddReceiver(Stone);
        Assert.Empty(index.Bounded(0, new FlowBound([Animal], "parameter"), new()));
        Assert.Empty(index.Bounded(1, new FlowBound([Pet], "field"), new()));
        index.AddReceiver(Cat);
        index.AddReceiver(Dog);

        Assert.Equal([0, 1], index.Sites(Dog));
        Assert.Equal([0], index.Sites(Cat));
        Assert.Equal([0, 1], index.Sites(Dog));
        Assert.Equal([1, 2], index.Bounded(2, new FlowBound([Animal], "return"), new()));
        var ferret = Named("Ferret");
        Assert.Empty(index.Sites(ferret));
        Assert.Equal(
            [(Stone, Animal), (Stone, Pet), (Cat, Animal), (Dog, Animal), (Cat, Pet), (Dog, Pet),
                (ferret, Animal), (ferret, Pet)],
            asked);
    }

    // Dogs are pets and animals, cats animals, stones neither.
    private static bool Within(CliTypeIdentity type, FlowBound bound) =>
        bound.Types.All(target => target.Equals(type) ||
            (target.Equals(Animal) && (type.Equals(Dog) || type.Equals(Cat))) ||
            (target.Equals(Pet) && type.Equals(Dog)));

    private static CliTypeIdentity Named(string name) =>
        CliTypeIdentity.Named(new AssemblyIdentity("FlowSites"), "Fixture", name, false);
}
