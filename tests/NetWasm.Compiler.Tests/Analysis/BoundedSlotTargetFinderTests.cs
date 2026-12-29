// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.SlotTargetFixtures;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class BoundedSlotTargetFinderTests
{
    // Third is no Bound. What a further site of the slot use admits is added to what the first one did.
    [Fact]
    public void ASlotUseHasTheTargetsThatItsSitesAdmit()
    {
        var resolver = new Resolver();

        var found = Finder(resolver).Find([Site("a", Run, bound: Bound), Site("b", Again), Site("c", Run, bound: Bound), Site("d", Run, CilOperation.LoadVirtualFunction)],
            [Third, Abstract, Second, First]);

        Assert.Equal(3, found.Count);
        Assert.Equal([First, Second], Receivers(found[Slot(Run)]));
        Assert.Equal([First, Second, Third], Receivers(found[Slot(Again)]));
        Assert.Equal([First, Second, Third], Receivers(found[Slot(Run, CilOperation.LoadVirtualFunction)]));
        Assert.Equal(10, resolver.Asked.Count);
    }

    [Fact]
    public void ASlotUseThatNothingAnswersIsNotThere()
    {
        Assert.Empty(Finder(new()).Find([Site("a", Run)], [Abstract]));
        Assert.Empty(Finder(new()).Find([Site("a", Elsewhere)], [First]));
        Assert.Empty(Finder(new()).Find([], [First]));
    }

    // The program's types are many: a method without a virtual call doesn't even index them.
    [Fact]
    public void WithoutASiteNoTypeIsIndexed()
    {
        var made = new CountedIndexes();

        Assert.Empty(new BoundedSlotTargetFinder(made, new Resolver()).Find([], [First, Second]));
        Assert.Equal(0, made.Count);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("candidates", static () => new BoundedSlotTargetFinder(null!, new Resolver()));
        Assert.Throws<ArgumentNullException>("targets", static () => new BoundedSlotTargetFinder(Candidates, null!));
        Assert.Throws<ArgumentNullException>("sites", static () => Finder(new()).Find(null!, []));
        Assert.Throws<ArgumentNullException>("allocatedTypes", static () => Finder(new()).Find([], null!));
    }

    private static BoundedSlotTargetFinder Finder(Resolver resolver) => new(Candidates, resolver);
}
