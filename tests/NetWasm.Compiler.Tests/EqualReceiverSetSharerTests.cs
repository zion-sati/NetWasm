// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

public sealed class EqualReceiverSetSharerTests
{
    private static readonly CliTypeIdentity One = Named("One");
    private static readonly CliTypeIdentity Two = Named("Two");
    private static readonly CliTypeIdentity Three = Named("Three");

    [Fact]
    public void EqualSetsAreTheFirstOfThem()
    {
        var sharer = new EqualReceiverSetSharer();
        ImmutableHashSet<CliTypeIdentity> first = [One, Two];

        Assert.Same(first, sharer.Share(first));
        Assert.Same(first, sharer.Share(first));
        Assert.Same(first, sharer.Share(ImmutableHashSet.Create(Two, One)));
        Assert.Same(first, sharer.Share(new HashSet<CliTypeIdentity> { Two, One }));
    }

    [Fact]
    public void ASetThatGrowsAfterItWasSharedLeavesTheSharedOneAlone()
    {
        var sharer = new EqualReceiverSetSharer();
        var growing = new HashSet<CliTypeIdentity> { One };

        var before = sharer.Share(growing);
        growing.Add(Two);
        var after = sharer.Share(growing);

        Assert.Equal([One], before);
        Assert.True(after.SetEquals([One, Two]));
    }

    [Fact]
    public void DifferentSetsStayApart()
    {
        var sharer = new EqualReceiverSetSharer();

        var one = sharer.Share(ImmutableHashSet.Create(One));
        var two = sharer.Share(ImmutableHashSet.Create(Two));
        var pair = sharer.Share(ImmutableHashSet.Create(One, Three));

        Assert.Equal([One], one);
        Assert.Equal([Two], two);
        Assert.True(pair.SetEquals([One, Three]));
        Assert.Empty(sharer.Share(new HashSet<CliTypeIdentity>()));
    }

    // Sets of the same size whose receivers' hash codes have the same sum are told apart by what they hold.
    [Fact]
    public void SetsWithEqualHashesStayApart()
    {
        var byHash = new Dictionary<int, CliTypeIdentity>();
        (CliTypeIdentity First, CliTypeIdentity Second)? colliding = null;
        for (var index = 0; colliding is null; index++)
        {
            var type = Named($"T{index}");
            if (!byHash.TryAdd(type.GetHashCode(), type)) colliding = (byHash[type.GetHashCode()], type);
        }
        var sharer = new EqualReceiverSetSharer();

        var first = sharer.Share(ImmutableHashSet.Create(colliding.Value.First));
        var second = sharer.Share(ImmutableHashSet.Create(colliding.Value.Second));

        Assert.Equal([colliding.Value.First], first);
        Assert.Equal([colliding.Value.Second], second);
        Assert.Same(second, sharer.Share(ImmutableHashSet.Create(colliding.Value.Second)));
    }

    [Fact]
    public void RejectsMissingReceivers() =>
        Assert.Throws<ArgumentNullException>(() => new EqualReceiverSetSharer().Share(null!));

    private static CliTypeIdentity Named(string name) => CliTypeIdentity.Named(new("Test"), "Test", name, false);
}
