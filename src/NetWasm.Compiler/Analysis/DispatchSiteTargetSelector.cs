// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal interface IDispatchSiteTargetSelector
{
    // The targets of a site's slot use that the site's receiver bound admits, in the slot use's order: all of them for
    // an unbounded site.
    ImmutableArray<DispatchTargetModel> Select(
        CliTypeIdentity? receiverBound,
        ImmutableArray<DispatchTargetModel> slotTargets);
}

// A target's receiver type is the receiver it was resolved for, so a bounded site reaches the slot use's targets whose
// receivers are assignable to its bound, variance included, as the closure admits receivers for it. Only a receiver
// whose relationship keys reach the bound's own key (or either's keys are unbounded) can be, so the others are not
// classified, as the candidate index files them.
// A slot use's targets are filed by their receivers' keys once a second bound selects from them: thousands of bounds
// each scanning one slot's thousands of targets (object's virtual methods) was quadratic, and took a fifth of the
// issue-253 three-app's CPU in the O0 analysis rounds after the first. The filing is kept while the targets are.
internal sealed class DispatchSiteTargetSelector(
    ITypeRelationshipClassifier relationships,
    ITypeRelationshipKeyResolver relationshipKeys) : IDispatchSiteTargetSelector
{
    private readonly ITypeRelationshipClassifier _relationships =
        relationships ?? throw new ArgumentNullException(nameof(relationships));
    private readonly ITypeRelationshipKeyResolver _relationshipKeys =
        relationshipKeys ?? throw new ArgumentNullException(nameof(relationshipKeys));
    private readonly ConditionalWeakTable<DispatchTargetModel[], FiledTargets> _filed = new();

    public ImmutableArray<DispatchTargetModel> Select(
        CliTypeIdentity? receiverBound,
        ImmutableArray<DispatchTargetModel> slotTargets)
    {
        if (receiverBound is null)
        {
            return slotTargets;
        }
        var bound = _relationshipKeys.Resolve(receiverBound);
        if (!bound.Unbounded && !slotTargets.IsDefaultOrEmpty &&
            _filed.GetValue(ImmutableCollectionsMarshal.AsArray(slotTargets)!, static _ => new FiledTargets())
                .Index(slotTargets, _relationshipKeys) is { } index)
        {
            return [.. index.Candidates(bound).Where(target => Admits(target, receiverBound))];
        }
        return [.. slotTargets.Where(target =>
            (bound.Unbounded || MayReach(target.ReceiverType, bound.Own)) && Admits(target, receiverBound))];
    }

    private bool Admits(DispatchTargetModel target, CliTypeIdentity receiverBound) =>
        _relationships.Classify(target.ReceiverType, receiverBound).IsAssignmentCompatible;

    private bool MayReach(CliTypeIdentity receiver, string key) =>
        _relationshipKeys.Resolve(receiver) is var keys && (keys.Unbounded || keys.Reachable.Contains(key));

    // One slot use's targets by their receivers' keys, filed on the second bound that asks: a slot use only one bound
    // selects from scans its targets once, as filing them would cost more.
    private sealed class FiledTargets
    {
        private int _askers;
        private Lazy<AssignableCandidateIndex<DispatchTargetModel>>? _index;

        internal AssignableCandidateIndex<DispatchTargetModel>? Index(
            ImmutableArray<DispatchTargetModel> targets,
            ITypeRelationshipKeyResolver keys)
        {
            if (Interlocked.Increment(ref _askers) == 1)
            {
                return null;
            }
            if (Volatile.Read(ref _index) is null)
            {
                Interlocked.CompareExchange(ref _index,
                    new(() => new(targets, target => target.ReceiverType, keys)), null);
            }
            return _index!.Value;
        }
    }
}
