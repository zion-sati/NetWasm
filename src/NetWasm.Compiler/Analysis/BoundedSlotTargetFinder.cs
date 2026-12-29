// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// As the closure keeps them: one target per receiver that a site of the slot use admits. The bounds of the sites decide, so the answers
// are for these sites only.
internal sealed class BoundedSlotTargetFinder(IDispatchCandidateIndexFactory candidates, IDispatchTargetResolver targets) : ISlotTargetFinder
{
    private readonly IDispatchCandidateIndexFactory _candidates = candidates ?? throw new ArgumentNullException(nameof(candidates));
    private readonly IDispatchTargetResolver _targets = targets ?? throw new ArgumentNullException(nameof(targets));

    public IReadOnlyDictionary<DispatchSlot, ImmutableArray<DispatchTargetModel>> Find(IReadOnlyCollection<ReachabilityDispatch> sites,
        IReadOnlyCollection<CliTypeIdentity> allocatedTypes)
    {
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(allocatedTypes);
        // The program's types are many, and a method that dispatches no call needs none of them here.
        if (sites.Count == 0) return ImmutableDictionary<DispatchSlot, ImmutableArray<DispatchTargetModel>>.Empty;
        var index = _candidates.Create();
        foreach (var type in allocatedTypes) index.Index(new DispatchReceiverCandidate(type));
        return sites.SelectMany(site => index.Index(new DispatchDeclarationCandidate(site.Key, site.Declaration)))
            .Select(candidate => (candidate.Slot, Target: _targets.Resolve(candidate.Declaration.Declaration, candidate.Receiver)))
            .Where(static found => found.Target is not null)
            .GroupBy(static found => found.Slot, static found => found.Target!)
            .ToDictionary(static slot => slot.Key, static slot => slot.OrderBy(static target => target.ReceiverType.CanonicalName, StringComparer.Ordinal).ToImmutableArray());
    }
}
