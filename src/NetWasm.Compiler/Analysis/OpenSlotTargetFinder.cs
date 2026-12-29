// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

/// <summary>
/// The targets in a program that a patch may add types to. No site's bound counts there, so what the types answer a slot use with is the
/// same for every method that has it. An edit's methods are planned one by one, and again once it is known which types the edit adds:
/// the answers are found once for all of it, and a type that the edit adds brings only its own. Every class answers the methods of
/// object, so an edit that adds one asks those of each type of the program.
/// </summary>
internal sealed class OpenSlotTargetFinder(IDispatchCandidateIndexFactory candidates, IDispatchTargetResolver targets) : ISlotTargetFinder
{
    private readonly IDispatchCandidateIndexFactory _candidates = candidates ?? throw new ArgumentNullException(nameof(candidates));
    private readonly IDispatchTargetResolver _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly HashSet<CliTypeIdentity> _receivers = [];
    private readonly HashSet<DispatchSlot> _slots = [];
    private readonly Dictionary<DispatchSlot, ImmutableArray<DispatchTargetModel>> _found = [];
    private IDispatchCandidateIndex? _index;
    private IReadOnlyCollection<CliTypeIdentity>? _allocatedTypes;

    public IReadOnlyDictionary<DispatchSlot, ImmutableArray<DispatchTargetModel>> Find(IReadOnlyCollection<ReachabilityDispatch> sites,
        IReadOnlyCollection<CliTypeIdentity> allocatedTypes)
    {
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(allocatedTypes);
        // The program's types are many, and a method that dispatches no call needs none of them here.
        if (sites.Count == 0) return ImmutableDictionary<DispatchSlot, ImmutableArray<DispatchTargetModel>>.Empty;
        if (!ReferenceEquals(allocatedTypes, _allocatedTypes)) Take(allocatedTypes);
        foreach (var declaration in sites.Select(static site => site.Declaration))
        {
            var slot = new DispatchSlot(declaration.Operation, declaration.Declaration.CanonicalName);
            if (_slots.Add(slot)) File(_index!.Index(new DispatchDeclarationCandidate($"{slot.Operation} {slot.Declaration}", declaration with { ReceiverBound = null })));
        }
        return _found;
    }

    private void Take(IReadOnlyCollection<CliTypeIdentity> allocatedTypes)
    {
        // One that is gone would still answer.
        if (_index is null || !_receivers.IsSubsetOf(allocatedTypes))
        {
            _index = _candidates.Create();
            _receivers.Clear();
            _slots.Clear();
            _found.Clear();
        }
        File([.. allocatedTypes.Where(_receivers.Add).SelectMany(type => _index.Index(new DispatchReceiverCandidate(type)))]);
        _allocatedTypes = allocatedTypes;
    }

    private void File(ImmutableArray<DispatchCandidate> added)
    {
        // Most of an answer's time is reading the receiver's type for the first time.
        var answers = OrderedParallel.Map(added.Length, at => _targets.Resolve(added[at].Declaration.Declaration, added[at].Receiver));
        foreach (var slot in added.Zip(answers).Where(static pair => pair.Second is not null).GroupBy(static pair => pair.First.Slot, static pair => pair.Second!))
        {
            _found[slot.Key] = [.. _found.GetValueOrDefault(slot.Key, []).Concat(slot).OrderBy(static target => target.ReceiverType.CanonicalName, StringComparer.Ordinal)];
        }
    }
}
