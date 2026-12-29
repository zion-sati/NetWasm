// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.SlotTargetFixtures;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class OpenSlotTargetFinderTests
{
    [Fact]
    public void ASlotUseHasEveryTargetWhateverItsSitesAdmit()
    {
        var found = Finder(new()).Find([Site("a", Run, bound: Bound), Site("b", Elsewhere), Site("c", Run, CilOperation.LoadVirtualFunction)], [Third, Abstract, Second, First]);

        Assert.Equal(2, found.Count);
        Assert.Equal([First, Second, Third], Receivers(found[Slot(Run)]));
        Assert.Equal([First, Second, Third], Receivers(found[Slot(Run, CilOperation.LoadVirtualFunction)]));
    }

    // The next method's sites of the same key are another method's or the same one's after a reduction, so the key says nothing.
    [Fact]
    public void AMethodThatIsPlannedLaterAsksOnlyWhatNoneAskedBefore()
    {
        var (resolver, types) = (new Resolver(), new[] { First, Second });
        var finder = Finder(resolver);
        finder.Find([Site("a", Run)], types);
        resolver.Asked.Clear();

        var found = finder.Find([Site("a", Again), Site("b", Run)], types);

        Assert.Equal([First, Second], Receivers(found[Slot(Run)]));
        Assert.Equal([First, Second], Receivers(found[Slot(Again)]));
        Assert.Equal([("Again", "Tests.A"), ("Again", "Tests.B")], resolver.Asked.Order());
    }

    [Fact]
    public void ATypeThatIsAddedBringsOnlyItsOwnTargets()
    {
        var resolver = new Resolver();
        var finder = Finder(resolver);
        finder.Find([Site("a", Run), Site("b", Again)], [Third, First]);
        resolver.Asked.Clear();

        var found = finder.Find([Site("c", Run)], [Third, First, Second]);

        Assert.Equal([First, Second, Third], Receivers(found[Slot(Run)]));
        Assert.Equal([First, Second, Third], Receivers(found[Slot(Again)]));
        Assert.Equal([("Again", "Tests.B"), ("Run", "Tests.B")], resolver.Asked.Order());
    }

    [Fact]
    public void ATypeThatIsGoneAnswersNoMore()
    {
        var finder = Finder(new());
        finder.Find([Site("a", Run), Site("b", Again)], [First, Second]);

        var found = finder.Find([Site("c", Run)], [Second, Third]);

        Assert.Equal([Second, Third], Receivers(found[Slot(Run)]));
        Assert.False(found.ContainsKey(Slot(Again)));
        Assert.Empty(finder.Find([Site("d", Run)], []));
    }

    // The program's types are many: a method without a virtual call doesn't even index them. The next one with a call has them.
    [Fact]
    public void WithoutASiteNoTypeIsIndexed()
    {
        var made = new CountedIndexes();
        var finder = new OpenSlotTargetFinder(made, new Resolver());

        Assert.Empty(finder.Find([], [First, Second]));
        Assert.Equal(0, made.Count);
        Assert.Equal([First, Second], Receivers(finder.Find([Site("a", Run)], [First, Second])[Slot(Run)]));
        Assert.Empty(finder.Find([], [Second, Third]));
        Assert.Equal([Second, Third], Receivers(finder.Find([Site("b", Run)], [Second, Third])[Slot(Run)]));
        Assert.Equal(2, made.Count);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("candidates", static () => new OpenSlotTargetFinder(null!, new Resolver()));
        Assert.Throws<ArgumentNullException>("targets", static () => new OpenSlotTargetFinder(Candidates, null!));
        Assert.Throws<ArgumentNullException>("sites", static () => Finder(new()).Find(null!, []));
        Assert.Throws<ArgumentNullException>("allocatedTypes", static () => Finder(new()).Find([], null!));
    }

    private static OpenSlotTargetFinder Finder(Resolver resolver) => new(Candidates, resolver);
}
