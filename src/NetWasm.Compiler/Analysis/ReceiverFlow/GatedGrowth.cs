// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// How the gate treats a dispatched call's candidates.
internal enum SiteGating
{
    // The gate admits the call's candidates by what the flow passes on.
    Gated,
    // The gate lets the call's candidates through: the flow need not admit them.
    Ungated,
}

/// <summary>
/// What the gated calls gained since the last release, by slot use (ClosureReceiverFlow's releases); an ungated call's
/// gains are dropped.
/// </summary>
internal sealed class GatedGrowth(GatedGrowth.Classifier classify)
{
    internal delegate SiteGating Classifier(FlowSite site, out DispatchSlot slot);

    private readonly Classifier _classify = classify ?? throw new ArgumentNullException(nameof(classify));

    // The receivers and bounds each slot use's gated calls gained, in the order the growth gave them.
    internal Dictionary<DispatchSlot, (List<CliTypeIdentity> Receivers, List<FlowBound> Bounds)> Take(
        List<(FlowSite Site, IReadOnlyList<CliTypeIdentity> Arrived, IReadOnlyList<FlowBound> Bounds)> growth)
    {
        ArgumentNullException.ThrowIfNull(growth);
        var grown = new Dictionary<DispatchSlot, (List<CliTypeIdentity> Receivers, List<FlowBound> Bounds)>();
        foreach (var (site, arrived, bounds) in growth)
        {
            if (_classify(site, out var slot) == SiteGating.Gated) Grow(grown, slot, arrived, bounds);
        }
        return grown;
    }

    private static void Grow(Dictionary<DispatchSlot, (List<CliTypeIdentity> Receivers, List<FlowBound> Bounds)> grown,
        DispatchSlot slot, IReadOnlyList<CliTypeIdentity> arrived, IReadOnlyList<FlowBound> bounds)
    {
        if (!grown.TryGetValue(slot, out var slotGrowth)) grown.Add(slot, slotGrowth = ([], []));
        slotGrowth.Receivers.AddRange(arrived);
        slotGrowth.Bounds.AddRange(bounds);
    }
}
