// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// What the summarizer reports is kept as it met it, each site and variable a node other addresses can name.
public sealed class AddressUsesTests
{
    private static readonly CliTypeIdentity Frame = CliTypeIdentity.Named(new("Flow"), "Fixtures", "Frame", true);
    private static readonly ImmutableArray<AddressOrigin> Frames = [new AddressOrigin.Memory(new(Frame))];

    [Fact]
    public void SitesAreTheFirstNodesAndVariablesFollowThem()
    {
        var uses = new AddressUses();
        var local = new AddressVariable(AddressVariableKind.Local, 3);
        var loaded = uses.Load(local);
        var view = uses.View(Frame, Frames);
        var offset = uses.Offset(null, view);
        uses.Store(local, offset);
        uses.Store(local, Frames);

        Assert.Equal(3, uses.NodeCount);
        Assert.Equal(0, uses.Node(Assert.Single(view)));
        Assert.Equal(1, uses.Node(Assert.Single(offset)));
        Assert.Equal(2, uses.Node(Assert.Single(loaded)));
        Assert.Equal(loaded, uses.Load(local));
        Assert.Null(uses.Node(Frames[0]));
        Assert.Null(uses.Node(AddressOrigin.Constant.Instance));
        Assert.Equal([Frames], uses.Origins(0));
        Assert.Equal([view], uses.Origins(1));
        Assert.Equal([offset, Frames], uses.Origins(2));
        Assert.Equal((Frame, false), (uses.Sites[0].Viewed, uses.Sites[0].Shifts));
        Assert.Equal((null, true, null), (uses.Sites[1].Viewed, uses.Sites[1].Shifts, uses.Sites[1].Step));
    }

    // A use of an address the body does not name says nothing; a move or a pointer's view of one does.
    [Fact]
    public void AUseOfAnUnnamedAddressIsKeptOnlyWhereItCounts()
    {
        var uses = new AddressUses();
        foreach (var address in (ImmutableArray<AddressOrigin>[])[[], default, Frames])
        {
            uses.Used(address);
            uses.Accessed(address, Frame, write: true);
            uses.Escaped(address, null);
        }
        uses.Moved([], Frames);
        uses.ViewedAs([], Frame);

        Assert.Equal([Frames], uses.UsedAddresses);
        Assert.Equal(new AddressAccess(Frames, Frame, Write: true, ThroughData: false), Assert.Single(uses.Accesses));
        Assert.Equal((Frames, null), Assert.Single(uses.Escapes));
        Assert.Equal(new AddressMove([], Frames), Assert.Single(uses.Moves));
        Assert.Equal(([], Frame), Assert.Single(uses.PointerViews));
    }
}
