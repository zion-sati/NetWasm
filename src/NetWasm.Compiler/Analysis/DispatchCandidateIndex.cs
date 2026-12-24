// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

// The (slot use, receiver) pairs the closure resolves. A slot use (DispatchSlot) is resolved for a receiver once,
// when a site of it first admits the receiver: an unbounded site admits every receiver its method's declaring type
// admits, a bounded one those assignable to its bound, variance included. So a receiver costs one pair per slot use
// that admits it, however many sites call the slot use, and a further site of a slot use costs a pair only for each
// receiver its bound admits and no earlier site's did.
// Receivers are filed under every key they reach and contract groups under their own and their first type argument's
// (AssignableTargetIndex), so a new receiver or contract is classified only against those its keys can match.
internal sealed class DispatchCandidateIndex(
    ITypeRelationshipClassifier relationships,
    ITypeRelationshipKeyResolver relationshipKeys,
    IRememberedTypeRelationships? remembered = null)
    : IDispatchCandidateIndex
{
    private readonly ITypeRelationshipClassifier _relationships =
        relationships ?? throw new ArgumentNullException(nameof(relationships));
    private readonly ITypeRelationshipKeyResolver _relationshipKeys =
        relationshipKeys ?? throw new ArgumentNullException(nameof(relationshipKeys));
    // The pairs this compile's classifier remembers, recalled before any is classified; null when it remembers none.
    private readonly IRememberedTypeRelationships? _remembered = remembered;
    private readonly Dictionary<string, List<(int Order, CliTypeIdentity Receiver)>> _receiversByKey =
        new(StringComparer.Ordinal);
    private readonly List<(int Order, CliTypeIdentity Receiver)> _unboundedReceivers = [];
    private readonly List<CliTypeIdentity> _receiverOrder = [];
    private readonly AssignableTargetIndex<ContractGroup> _groupTargets = new(relationshipKeys);
    private readonly Dictionary<string, DispatchDeclaration> _sites = new(StringComparer.Ordinal);
    private readonly Dictionary<DispatchSlot, SlotUse> _slots = [];
    private readonly Dictionary<CliTypeIdentity, ContractGroup> _groups = [];
    private readonly HashSet<CliTypeIdentity> _receiverSet = [];
    private int _nextSlotOrdinal;

    public ImmutableArray<DispatchCandidate> Index(DispatchDeclarationCandidate candidate)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(candidate.DispatchKey);
        ArgumentNullException.ThrowIfNull(candidate.Declaration);

        if (_sites.TryGetValue(candidate.DispatchKey, out var existing))
        {
            if (existing == candidate.Declaration)
            {
                return [];
            }

            throw new InvalidOperationException(
                $"Dispatch key '{candidate.DispatchKey}' identifies conflicting declarations.");
        }

        var declaration = candidate.Declaration;
        var contract = declaration.Declaration.DeclaringType;
        if (!_groups.TryGetValue(contract, out var group))
        {
            group = CreateGroup(contract);
            _groups.Add(contract, group);
            FileGroup(group);
        }
        _sites.Add(candidate.DispatchKey, declaration);

        var key = new DispatchSlot(declaration.Operation, declaration.Declaration.CanonicalName);
        if (!_slots.TryGetValue(key, out var slot))
        {
            slot = new SlotUse(_nextSlotOrdinal++, key, declaration);
            _slots.Add(key, slot);
            group.Slots.Add(slot);
        }
        if (slot.Unbounded)
        {
            return [];
        }
        var bound = declaration.ReceiverBound;
        if (bound is null)
        {
            slot.Unbounded = true;
        }
        else if (!slot.Bounds.Add(bound))
        {
            return [];
        }

        var result = ImmutableArray.CreateBuilder<DispatchCandidate>();
        foreach (var receiver in group.CompatibleReceivers)
        {
            if (!slot.Admitted.Contains(receiver) && (bound is null || Admits(bound, receiver)))
            {
                slot.Admitted.Add(receiver);
                result.Add(new DispatchCandidate(slot.Key, slot.FirstSite, receiver));
            }
        }

        return result.ToImmutable();
    }

    public ImmutableArray<DispatchCandidate> Index(DispatchReceiverCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate.Receiver);
        if (_receiverSet.Contains(candidate.Receiver))
        {
            return [];
        }

        // The receiver is classified against its groups' contracts as a group's receivers are against its contract
        // (CreateGroup): the pairs not remembered side by side.
        var groups = GroupsFor(candidate.Receiver);
        var compatible = Assignable(groups.Count, index => (candidate.Receiver, groups[index].Contract));
        var slots = new List<SlotUse>();
        var compatibleGroups = new List<ContractGroup>();
        for (var index = 0; index < groups.Count; index++)
        {
            if (!compatible[index])
            {
                continue;
            }

            compatibleGroups.Add(groups[index]);
            slots.AddRange(groups[index].Slots);
        }

        slots.Sort(static (left, right) => left.Ordinal.CompareTo(right.Ordinal));
        _receiverSet.Add(candidate.Receiver);
        FileReceiver(candidate.Receiver);
        foreach (var group in compatibleGroups)
        {
            group.CompatibleReceivers.Add(candidate.Receiver);
        }

        var result = ImmutableArray.CreateBuilder<DispatchCandidate>(slots.Count);
        foreach (var slot in slots)
        {
            if (slot.Unbounded || slot.Bounds.Any(bound => Admits(bound, candidate.Receiver)))
            {
                slot.Admitted.Add(candidate.Receiver);
                result.Add(new DispatchCandidate(slot.Key, slot.FirstSite, candidate.Receiver));
            }
        }

        return result.ToImmutable();
    }

    // A call site whose receivers all have a known static type reaches only the receivers assignable to it, variance
    // included.
    private bool Admits(CliTypeIdentity bound, CliTypeIdentity receiver) =>
        _relationships.Classify(receiver, bound).IsAssignmentCompatible;

    // The receivers not remembered against the contract are classified side by side: one at a time they took 5 s of
    // the issue-253 SampleApp's closure on the i7, most of it the first build's, which meets each pair first.
    private ContractGroup CreateGroup(CliTypeIdentity contract)
    {
        var receivers = ReceiversFor(contract);
        var compatible = Assignable(receivers.Count, index => (receivers[index], contract));
        var compatibleReceivers = new List<CliTypeIdentity>();
        for (var index = 0; index < receivers.Count; index++)
        {
            if (compatible[index]) compatibleReceivers.Add(receivers[index]);
        }
        return new ContractGroup(contract, compatibleReceivers);
    }

    // Whether each pair's candidate is assignable to its target, in the pairs' order. A pair classified before (in a
    // closure after a reduction, nearly every one) is recalled here, on the closure's thread, and only the rest are
    // classified side by side: fanning out pairs that cost one memo probe each woke a thread for every few of them.
    private bool[] Assignable(int count, Func<int, (CliTypeIdentity Candidate, CliTypeIdentity Target)> pair)
    {
        if (_remembered is null)
        {
            return OrderedParallel.Map(count, index =>
            {
                var (candidate, target) = pair(index);
                return _relationships.Classify(candidate, target).IsAssignmentCompatible;
            });
        }
        var assignable = new bool[count];
        var unknown = new List<int>();
        for (var index = 0; index < count; index++)
        {
            var (candidate, target) = pair(index);
            if (_remembered.TryRecall(candidate, target, out var relationship))
            {
                assignable[index] = relationship.IsAssignmentCompatible;
            }
            else
            {
                unknown.Add(index);
            }
        }
        var classified = OrderedParallel.Map(unknown.Count, at =>
        {
            var (candidate, target) = pair(unknown[at]);
            return _relationships.Classify(candidate, target).IsAssignmentCompatible;
        });
        for (var at = 0; at < unknown.Count; at++)
        {
            assignable[unknown[at]] = classified[at];
        }
        return assignable;
    }

    private void FileReceiver(CliTypeIdentity receiver)
    {
        var entry = (_receiverOrder.Count, receiver);
        _receiverOrder.Add(receiver);
        var keys = _relationshipKeys.Resolve(receiver);
        if (keys.Unbounded)
        {
            _unboundedReceivers.Add(entry);
            return;
        }
        foreach (var key in keys.Reachable)
        {
            if (!_receiversByKey.TryGetValue(key, out var filed))
            {
                _receiversByKey.Add(key, filed = []);
            }
            filed.Add(entry);
        }
    }

    // The receivers that may be assignable to the contract, in the order they arrived: those filed under its own key
    // and those under every key, each list already in that order, merged.
    private List<CliTypeIdentity> ReceiversFor(CliTypeIdentity contract)
    {
        var keys = _relationshipKeys.Resolve(contract);
        if (keys.Unbounded)
        {
            return _receiverOrder;
        }
        return Merged(_receiversByKey.GetValueOrDefault(keys.Own) ?? [], _unboundedReceivers);
    }

    private static List<CliTypeIdentity> Merged(
        List<(int Order, CliTypeIdentity Receiver)> left,
        List<(int Order, CliTypeIdentity Receiver)> right)
    {
        var merged = new List<CliTypeIdentity>(left.Count + right.Count);
        var (l, r) = (0, 0);
        while (l < left.Count && r < right.Count)
        {
            merged.Add(left[l].Order < right[r].Order ? left[l++].Receiver : right[r++].Receiver);
        }
        for (; l < left.Count; l++) merged.Add(left[l].Receiver);
        for (; r < right.Count; r++) merged.Add(right[r].Receiver);
        return merged;
    }

    private void FileGroup(ContractGroup group) => _groupTargets.Add(group, group.Contract);

    // The contract groups the receiver may be assignable to.
    private List<ContractGroup> GroupsFor(CliTypeIdentity receiver) => _groupTargets.Targets(receiver);

    // A slot use, its sites' bounds (none once an unbounded site calls it) and the receivers some site of it admits.
    private sealed class SlotUse(int ordinal, DispatchSlot key, DispatchDeclaration firstSite)
    {
        public int Ordinal { get; } = ordinal;

        public DispatchSlot Key { get; } = key;

        public DispatchDeclaration FirstSite { get; } = firstSite;

        public bool Unbounded { get; set; }

        public HashSet<CliTypeIdentity> Bounds { get; } = [];

        public HashSet<CliTypeIdentity> Admitted { get; } = [];
    }

    private sealed class ContractGroup(
        CliTypeIdentity contract,
        List<CliTypeIdentity> compatibleReceivers)
    {
        public CliTypeIdentity Contract { get; } = contract;

        public List<SlotUse> Slots { get; } = [];

        public List<CliTypeIdentity> CompatibleReceivers { get; } = compatibleReceivers;
    }
}
