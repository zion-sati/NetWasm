// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// A release passes on what each gated call gained since the last, by slot use; an ungated call's gains are dropped.
public sealed class GatedGrowthTests
{
    private static readonly CliTypeIdentity Sequence = Named("Seq");
    private static readonly CliTypeIdentity ArraySeq = Named("ArraySeq");
    private static readonly CliTypeIdentity ListSeq = Named("ListSeq");
    private static readonly MethodInstanceModel Map = new(
        new(new(new("Test"), 0x06000001), new EntityKey(new("Test"), 0x02000001), "Map", false, null!, 1)
        {
            IsVirtual = true,
        },
        Sequence, [], null!);
    private static readonly DispatchSlot MapSlot = new(CilOperation.CallVirtual, Map.CanonicalName);
    private static readonly DispatchSlot OtherSlot = new(CilOperation.Call, Map.CanonicalName);

    [Fact]
    public void GatedCallsOfOneSlotUseGrowItTogetherAndUngatedCallsAreDropped()
    {
        var first = Site("Caller@20");
        var second = Site("Caller@31");
        var other = Site("Other@20");
        var ungated = Site("Plain@20");
        var gating = new Dictionary<FlowSite, (SiteGating, DispatchSlot)>
        {
            [first] = (SiteGating.Gated, MapSlot),
            [second] = (SiteGating.Gated, MapSlot),
            [other] = (SiteGating.Gated, OtherSlot),
            [ungated] = (SiteGating.Ungated, default),
        };
        var growth = new GatedGrowth(Classify(gating));
        var bound = FlowBound.Of(Sequence, "unfollowed");

        var grown = growth.Take(
        [
            (first, [ArraySeq], []),
            (ungated, [ListSeq], [bound]),
            (second, [ListSeq], [bound]),
            (other, [], [bound]),
        ]);

        Assert.Equal([MapSlot, OtherSlot], grown.Keys);
        Assert.Equal([ArraySeq, ListSeq], grown[MapSlot].Receivers);
        Assert.Equal([bound], grown[MapSlot].Bounds);
        Assert.Empty(grown[OtherSlot].Receivers);
        Assert.Equal([bound], grown[OtherSlot].Bounds);
        Assert.Empty(growth.Take([]));
    }

    [Fact]
    public void RejectsAMissingClassifierOrGrowth()
    {
        Assert.Throws<ArgumentNullException>(() => new GatedGrowth(null!));
        Assert.Throws<ArgumentNullException>(() => new GatedGrowth(Classify([])).Take(null!));
    }

    private static GatedGrowth.Classifier Classify(Dictionary<FlowSite, (SiteGating Gating, DispatchSlot Slot)> gating) =>
        (FlowSite site, out DispatchSlot slot) =>
        {
            var (kind, known) = gating[site];
            slot = known;
            return kind;
        };

    private static FlowSite Site(string key) => new(FlowSiteKind.Dispatch, key, Map, 1, null);

    private static CliTypeIdentity Named(string name) => CliTypeIdentity.Named(new("Test"), "Test", name, false);
}
