// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The targets each receiver-flow admission keeps of its slot use's: those whose receiver it admitted, in the slot
// use's order. Filtering every target of a use for each of its admissions asked an immutable set about each of them
// (on the issue-253 three-app at O0, 6% of the later closure rounds' samples, for admissions of a few receivers
// against uses of thousands of targets). A use an admission smaller than its target list narrows has its targets'
// positions filed by receiver once, so such an admission costs its own receivers.
internal sealed class AdmittedDispatchTargetSelector : IAdmittedDispatchTargetSelector
{
    public ImmutableArray<DispatchTargetModel>[] Select(
        IReadOnlyList<ImmutableArray<DispatchTargetModel>> targets,
        IReadOnlyList<(int Use, ImmutableHashSet<CliTypeIdentity> Receivers)> admissions)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(admissions);
        var indexed = new List<int>();
        var filed = new bool[targets.Count];
        foreach (var (use, receivers) in admissions)
        {
            if (!filed[use] && Narrows(receivers, targets[use]))
            {
                filed[use] = true;
                indexed.Add(use);
            }
        }
        var positions = new Dictionary<CliTypeIdentity, List<int>>?[targets.Count];
        var filings = OrderedParallel.Map(indexed.Count, index => Positions(targets[indexed[index]]));
        for (var index = 0; index < indexed.Count; index++)
        {
            positions[indexed[index]] = filings[index];
        }
        return OrderedParallel.Map(admissions.Count, index =>
        {
            var (use, receivers) = admissions[index];
            return positions[use] is { } byReceiver && Narrows(receivers, targets[use])
                ? Indexed(targets[use], receivers, byReceiver)
                : [.. Filtered(targets[use], receivers)];
        });
    }

    // Whether looking the admission's receivers up costs less than filtering the use's targets. The positions are
    // filed by the default comparer, so a set comparing otherwise filters.
    private static bool Narrows(ImmutableHashSet<CliTypeIdentity> receivers, ImmutableArray<DispatchTargetModel> targets) =>
        receivers.Count < targets.Length && ReferenceEquals(receivers.KeyComparer, EqualityComparer<CliTypeIdentity>.Default);

    private static Dictionary<CliTypeIdentity, List<int>> Positions(ImmutableArray<DispatchTargetModel> targets)
    {
        var positions = new Dictionary<CliTypeIdentity, List<int>>();
        for (var position = 0; position < targets.Length; position++)
        {
            if (!positions.TryGetValue(targets[position].ReceiverType, out var filed))
            {
                positions.Add(targets[position].ReceiverType, filed = []);
            }
            filed.Add(position);
        }
        return positions;
    }

    private static ImmutableArray<DispatchTargetModel> Indexed(ImmutableArray<DispatchTargetModel> targets,
        ImmutableHashSet<CliTypeIdentity> receivers, Dictionary<CliTypeIdentity, List<int>> positions)
    {
        var kept = new List<int>();
        foreach (var receiver in receivers)
        {
            if (positions.TryGetValue(receiver, out var filed)) kept.AddRange(filed);
        }
        kept.Sort();
        var admitted = ImmutableArray.CreateBuilder<DispatchTargetModel>(kept.Count);
        foreach (var position in kept) admitted.Add(targets[position]);
        return admitted.MoveToImmutable();
    }

    private static IEnumerable<DispatchTargetModel> Filtered(ImmutableArray<DispatchTargetModel> targets,
        ImmutableHashSet<CliTypeIdentity> receivers)
    {
        foreach (var target in targets)
        {
            if (receivers.Contains(target.ReceiverType)) yield return target;
        }
    }
}
