// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// What the replay of the first build's admissions recomputed in every later build, kept across the builds of one
// compile: a bounded call's admission is its slot use's targets within its bounds (the expansion), joined to what
// reached it in the first build. While a slot use's targets keep the same receivers, its expansions and each of its
// sites' joins are the same sets, so a later build reuses them. A build checks each slot use's receivers once; where
// they changed (a reduction drops a type's last allocation, or reaches new code that adds one), each expansion is
// updated by the change: the receivers that left are taken out and only those that arrived are checked against its
// bounds, so a type leaving Object's slot uses costs those slot uses one removal each, not an expansion over all of
// their targets. A site's join follows its expansion's change the same way: it keeps what reached the site that the
// expansion lacks, which the change alters only by what it took out and put in, so a join is not read again over all
// that reached its site (at O3 on the three-app, rejoining that way took 7-11 s of most later builds).
// On the
// issue-253 three-app at O0 the replay rebuilt some 7,900 expansions, 6,000 to 8,800 joins and a key string for each of
// its 31,600 bounded sites in every build: 6.4 GB of the 19 GB a later build allocated. With verifies (the compile's
// VerifyRoundReuse), every reuse is checked against a fresh computation and a difference fails loudly; freshWithin
// gives each build's checks their own within, so a fault in what the builds share (a cached pair) cannot hide on both
// sides.
// A first build keeps its expansions here too (Expanded), so the build after a restart and the first replay update
// what the build before them expanded rather than expand it again: on the issue-253 SampleApp at O0 the build after the
// restart and the first replay each expanded every slot use again (1.7-1.8 s each on an i7). And a replay's join is
// what the expansion lacks of what reached the site: where that is the expansion itself, or the expansion before its
// last update, it is nothing or what the update took out, without reading what reached the site (1.4 s more of the
// first replay).
internal sealed class ReplayedExpansions(bool verifies, Func<Func<CliTypeIdentity, FlowBound, bool>>? freshWithin = null)
{
    private readonly Dictionary<string, (IReadOnlyList<FlowBound> Bounds, string Key)> _boundsKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<DispatchSlot, SlotExpansions> _slots = [];
    private readonly Dictionary<string, Join> _joins = new(StringComparer.Ordinal);
    private readonly HashSet<DispatchSlot> _checked = [];
    private Func<CliTypeIdentity, FlowBound, bool>? _fresh;

    // Starts a build: each slot use's receivers are checked again, once.
    internal void BeginBuild()
    {
        _checked.Clear();
        _fresh = verifies ? freshWithin?.Invoke() : null;
    }

    // A first build's expansion of a slot use by a set of bounds: its targets within any of the bounds, kept across the
    // builds as a replay's expansions are.
    internal ImmutableHashSet<CliTypeIdentity> Expanded(DispatchSlot slot, IReadOnlyList<FlowBound> bounds,
        IReadOnlyDictionary<string, DispatchTargetModel>? targets, Func<CliTypeIdentity, FlowBound, bool> within)
    {
        ArgumentNullException.ThrowIfNull(bounds);
        ArgumentNullException.ThrowIfNull(within);
        return Known(Key(bounds), slot.Declaration, slot, bounds, targets, within).Receivers;
    }

    // The receivers a bounded site admits: its slot use's targets within its bounds, with those that reached it.
    internal ImmutableHashSet<CliTypeIdentity> Admitted(string site, DispatchSlot slot, IReadOnlyList<FlowBound> bounds,
        ImmutableHashSet<CliTypeIdentity> reached, IReadOnlyDictionary<string, DispatchTargetModel>? targets,
        Func<CliTypeIdentity, FlowBound, bool> within)
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(bounds);
        ArgumentNullException.ThrowIfNull(reached);
        ArgumentNullException.ThrowIfNull(within);
        var known = Known(BoundsKey(site, bounds), site, slot, bounds, targets, within);
        var expansion = known.Receivers;

        ImmutableHashSet<CliTypeIdentity> missing;
        if (_joins.TryGetValue(site, out var join) && ReferenceEquals(join.Reached, reached))
        {
            if (ReferenceEquals(join.Expansion, expansion))
            {
                if (verifies) Verify(site, slot, "join", Joined(expansion, reached), join.Admitted);
                return join.Admitted;
            }
            if (ReferenceEquals(join.Expansion, known.Previous))
            {
                // The expansion changed once since the join: what it took out that reached the site is now missing
                // from it, and what it put in no longer is.
                missing = join.Missing;
                foreach (var receiver in known.Removed)
                {
                    if (reached.Contains(receiver)) missing = missing.Add(receiver);
                }
                foreach (var receiver in known.Added) missing = missing.Remove(receiver);
                _joins[site] = join = new(expansion, reached, missing, With(expansion, missing));
                if (verifies) Verify(site, slot, "join", Joined(expansion, reached), join.Admitted);
                return join.Admitted;
            }
        }
        // What reached the site was the expansion (a first build's join where nothing reached it from outside its bounds),
        // or the expansion before its last update, which then lacks only what that update took out.
        missing = ReferenceEquals(reached, expansion) ? []
            : ReferenceEquals(reached, known.Previous) ? ImmutableHashSet.CreateRange(known.Removed)
            : Missing(expansion, reached);
        _joins[site] = join = new(expansion, reached, missing, With(expansion, missing));
        if (verifies) Verify(site, slot, "join", Joined(expansion, reached), join.Admitted);
        return join.Admitted;
    }

    // A slot use's expansion by bounds, checked against the build's targets once a build.
    private Expansion Known(string key, string site, DispatchSlot slot, IReadOnlyList<FlowBound> bounds,
        IReadOnlyDictionary<string, DispatchTargetModel>? targets, Func<CliTypeIdentity, FlowBound, bool> within)
    {
        if (_checked.Add(slot)) Check(slot, targets, within);
        var expansions = _slots[slot].Expansions;
        if (expansions.TryGetValue(key, out var known))
        {
            if (verifies) Verify(site, slot, "expansion", Expand(targets, bounds, _fresh ?? within), known.Receivers);
        }
        else
        {
            expansions.Add(key, known = new(bounds, Expand(targets, bounds, within)));
        }
        return known;
    }

    // What reached a site joined to its bounds' expansion: the expansion itself, shared, where it already holds them.
    // Only the receivers the expansion lacks are added: adding all of them looked each up a second time, which with
    // the first pass took 62 s of the issue-253 three-app's Oz analysis.
    internal static ImmutableHashSet<CliTypeIdentity> Joined(ImmutableHashSet<CliTypeIdentity> expansion,
        IReadOnlySet<CliTypeIdentity> reached) =>
        With(expansion, Missing(expansion, reached));

    // What reached a site that its expansion lacks.
    private static ImmutableHashSet<CliTypeIdentity> Missing(ImmutableHashSet<CliTypeIdentity> expansion,
        IReadOnlySet<CliTypeIdentity> reached)
    {
        ImmutableHashSet<CliTypeIdentity>.Builder? missing = null;
        foreach (var receiver in reached)
        {
            if (!expansion.Contains(receiver)) (missing ??= ImmutableHashSet.CreateBuilder<CliTypeIdentity>()).Add(receiver);
        }
        return missing?.ToImmutable() ?? [];
    }

    private static ImmutableHashSet<CliTypeIdentity> With(ImmutableHashSet<CliTypeIdentity> expansion,
        ImmutableHashSet<CliTypeIdentity> missing) =>
        missing.IsEmpty ? expansion : expansion.Union(missing);

    // The receivers of a slot use's targets within any of the bounds (within reads only a bound's types).
    internal static ImmutableHashSet<CliTypeIdentity> Expand(IReadOnlyDictionary<string, DispatchTargetModel>? targets,
        IReadOnlyList<FlowBound> bounds, Func<CliTypeIdentity, FlowBound, bool> within)
    {
        var admitted = ImmutableHashSet.CreateBuilder<CliTypeIdentity>();
        if (targets is not null)
        {
            foreach (var target in targets.Values)
            {
                if (bounds.Any(bound => within(target.ReceiverType, bound))) admitted.Add(target.ReceiverType);
            }
        }
        return admitted.ToImmutable();
    }

    // The bounds as a key, so sites with equal bounds share an expansion; a site's bounds are the first build's, so its
    // key is built once.
    internal static string Key(IReadOnlyList<FlowBound> bounds) =>
        string.Join(";", bounds.Select(static bound => string.Join(",", bound.Types.Select(static type => type.CanonicalName))));

    private string BoundsKey(string site, IReadOnlyList<FlowBound> bounds)
    {
        if (_boundsKeys.TryGetValue(site, out var known) && ReferenceEquals(known.Bounds, bounds)) return known.Key;
        var key = Key(bounds);
        _boundsKeys[site] = (bounds, key);
        return key;
    }

    // A slot use keeps its expansions while its targets' receivers are those they were computed over; where they
    // changed, each expansion loses the receivers that left and gains those that arrived within its bounds.
    private void Check(DispatchSlot slot, IReadOnlyDictionary<string, DispatchTargetModel>? targets,
        Func<CliTypeIdentity, FlowBound, bool> within)
    {
        if (!_slots.TryGetValue(slot, out var known))
        {
            _slots.Add(slot, new(Receivers(targets), new Dictionary<string, Expansion>(StringComparer.Ordinal)));
            return;
        }
        if (SameReceivers(known.Receivers, targets)) return;
        var receivers = Receivers(targets);
        var left = new List<CliTypeIdentity>();
        foreach (var receiver in known.Receivers)
        {
            if (!receivers.Contains(receiver)) left.Add(receiver);
        }
        var arrived = new List<CliTypeIdentity>();
        foreach (var receiver in receivers)
        {
            if (!known.Receivers.Contains(receiver)) arrived.Add(receiver);
        }
        foreach (var (key, expansion) in known.Expansions.ToList())
        {
            var updated = expansion.Receivers;
            List<CliTypeIdentity>? removed = null;
            List<CliTypeIdentity>? added = null;
            foreach (var receiver in left)
            {
                var next = updated.Remove(receiver);
                if (ReferenceEquals(next, updated)) continue;
                updated = next;
                (removed ??= []).Add(receiver);
            }
            foreach (var receiver in arrived)
            {
                if (!expansion.Bounds.Any(bound => within(receiver, bound))) continue;
                updated = updated.Add(receiver);
                (added ??= []).Add(receiver);
            }
            if (!ReferenceEquals(updated, expansion.Receivers))
            {
                known.Expansions[key] = expansion with
                {
                    Receivers = updated,
                    Previous = expansion.Receivers,
                    Removed = removed ?? [],
                    Added = added ?? [],
                };
            }
        }
        _slots[slot] = known with { Receivers = receivers };
    }

    private static HashSet<CliTypeIdentity> Receivers(IReadOnlyDictionary<string, DispatchTargetModel>? targets)
    {
        var receivers = new HashSet<CliTypeIdentity>();
        if (targets is not null)
        {
            foreach (var target in targets.Values) receivers.Add(target.ReceiverType);
        }
        return receivers;
    }

    private static bool SameReceivers(HashSet<CliTypeIdentity> known, IReadOnlyDictionary<string, DispatchTargetModel>? targets)
    {
        var count = 0;
        if (targets is not null)
        {
            foreach (var target in targets.Values)
            {
                if (!known.Contains(target.ReceiverType)) return false;
                count++;
            }
        }
        // Targets of one slot use have distinct receivers; a count that differs means one was added or dropped.
        return count == known.Count;
    }

    private static void Verify(string site, DispatchSlot slot, string what, ImmutableHashSet<CliTypeIdentity> fresh,
        ImmutableHashSet<CliTypeIdentity> reused)
    {
        if (!fresh.SetEquals(reused))
        {
            throw new InvalidOperationException(
                $"a reused receiver flow {what} differs from a fresh one at {site}: {slot.Operation} {slot.Declaration}");
        }
    }

    private sealed record SlotExpansions(HashSet<CliTypeIdentity> Receivers, Dictionary<string, Expansion> Expansions);

    // Bounds: those of the sites that share the expansion (equal by key), which an update checks arrived receivers
    // against. Previous, Removed and Added: its receivers before its last update and what that update took out and put
    // in, which bring a join made over Previous up to date.
    private sealed record Expansion(IReadOnlyList<FlowBound> Bounds, ImmutableHashSet<CliTypeIdentity> Receivers)
    {
        internal ImmutableHashSet<CliTypeIdentity>? Previous { get; init; }

        internal IReadOnlyList<CliTypeIdentity> Removed { get; init; } = [];

        internal IReadOnlyList<CliTypeIdentity> Added { get; init; } = [];
    }

    // Missing: what reached the site that the expansion lacks; Admitted is the expansion with it.
    private sealed record Join(
        ImmutableHashSet<CliTypeIdentity> Expansion,
        ImmutableHashSet<CliTypeIdentity> Reached,
        ImmutableHashSet<CliTypeIdentity> Missing,
        ImmutableHashSet<CliTypeIdentity> Admitted);
}
