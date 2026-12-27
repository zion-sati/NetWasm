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
// Equal sets are one object (IReceiverSetSharer), so what the program build computes for an admitted set it computes
// once: the sites one set reached share their join, and the expansions and joins that hold the same receivers share
// them. After a type left many slot uses, each of their sites had a set of its own (on an application of 185,000 methods
// 68,800 sets with 18,600 different contents).
// A slot use is expanded by each bound once, and a call's several bounds unite those: 2,945 calls of one slot use had
// different sets of up to 9 bounds, one of which held nearly all its 3,000 receivers, and each expansion of them all
// had made that set again.
// On the
// issue-253 three-app at O0 the replay rebuilt some 7,900 expansions, 6,000 to 8,800 joins and a key string for each of
// its 31,600 bounded sites in every build: 6.4 GB of the 19 GB a later build allocated. With verifies (the compile's
// VerifyRoundReuse), every reuse is checked against a fresh computation and a difference fails loudly; freshWithin
// gives each build's checks their own within, so a fault in what the builds share (a cached pair) cannot hide on both
// sides.
// A first build keeps its expansions here too (Joined), so the build after a restart and the first replay update
// what the build before them expanded rather than expand it again: on the issue-253 SampleApp at O0 the build after the
// restart and the first replay each expanded every slot use again (1.7-1.8 s each on an i7). And a replay's join is
// what the expansion lacks of what reached the site: where that is the expansion itself, or the expansion before its
// last update, it is nothing or what the update took out, without reading what reached the site (1.4 s more of the
// first replay).
internal sealed class ReplayedExpansions(bool verifies, IReceiverSetSharingFactory sharing,
    Func<Func<CliTypeIdentity, FlowBound, bool>>? freshWithin = null)
{
    private readonly IReceiverSetSharingFactory _sharing = sharing ?? throw new ArgumentNullException(nameof(sharing));
    // The present build's: a set is held after it only while an expansion, a join or the program holds it.
    private (IReceiverSetSharer Sets, IReceiverSetUniter Unions)? _build;
    private readonly Dictionary<IReadOnlyList<FlowBound>, string> _boundsKeys = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<DispatchSlot, SlotExpansions> _slots = [];
    private readonly HashSet<DispatchSlot> _checked = [];
    private Func<CliTypeIdentity, FlowBound, bool>? _fresh;

    private IReceiverSetSharer Sets => _build!.Value.Sets;

    private IReceiverSetUniter Unions => _build!.Value.Unions;

    // Starts a first build, whose flow starts anew: what reached the calls of an earlier flow, and their bounds, are not
    // asked for again.
    internal void BeginFirstBuild()
    {
        _boundsKeys.Clear();
        foreach (var expansion in _slots.Values.SelectMany(static slot => slot.ByBounds.Values)) expansion.Joins.Clear();
        BeginBuild();
    }

    // Starts a build: each slot use's receivers are checked again, once, and the sets it makes are shared among them.
    internal void BeginBuild()
    {
        _checked.Clear();
        _build = _sharing.Create();
        _fresh = verifies ? freshWithin?.Invoke() : null;
    }

    // What a call without bounds admits: what reached it.
    internal ImmutableHashSet<CliTypeIdentity> Reached(IReadOnlySet<CliTypeIdentity> reached) => Sets.Share(reached);

    // What a bounded call of a first build admits: its slot use's targets within any of its bounds, kept across the
    // builds as a replay's expansions are, with those that reached it.
    internal ImmutableHashSet<CliTypeIdentity> Joined(DispatchSlot slot, IReadOnlyList<FlowBound> bounds,
        IReadOnlySet<CliTypeIdentity> reached, IReadOnlyDictionary<string, DispatchTargetModel>? targets,
        Func<CliTypeIdentity, FlowBound, bool> within)
    {
        ArgumentNullException.ThrowIfNull(bounds);
        ArgumentNullException.ThrowIfNull(reached);
        ArgumentNullException.ThrowIfNull(within);
        var known = Known(slot.Declaration, slot, bounds, targets, within);
        return Unions.Unite(known.Receivers, Missing(known.Receivers, reached));
    }

    // The receivers a replayed bounded site admits: its slot use's targets within its bounds, with those that reached it
    // in the first build. site names it where verification fails.
    internal ImmutableHashSet<CliTypeIdentity> Admitted(string site, DispatchSlot slot, IReadOnlyList<FlowBound> bounds,
        ImmutableHashSet<CliTypeIdentity> reached, IReadOnlyDictionary<string, DispatchTargetModel>? targets,
        Func<CliTypeIdentity, FlowBound, bool> within)
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(bounds);
        ArgumentNullException.ThrowIfNull(reached);
        ArgumentNullException.ThrowIfNull(within);
        var known = Known(site, slot, bounds, targets, within);
        var expansion = known.Receivers;

        ImmutableHashSet<CliTypeIdentity> missing;
        if (known.Joins.TryGetValue(reached, out var join))
        {
            if (ReferenceEquals(join.Expansion, expansion))
            {
                if (verifies) Verify(site, slot, "join", expansion.Union(reached), join.Admitted);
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
                missing = Sets.Share(missing);
                known.Joins[reached] = join = new(expansion, missing, Unions.Unite(expansion, missing));
                if (verifies) Verify(site, slot, "join", expansion.Union(reached), join.Admitted);
                return join.Admitted;
            }
        }
        // What reached the site was the expansion (a first build's join where nothing reached it from outside its bounds),
        // or the expansion before its last update, which then lacks only what that update took out.
        missing = ReferenceEquals(reached, expansion) ? []
            : ReferenceEquals(reached, known.Previous) ? Sets.Share(ImmutableHashSet.CreateRange(known.Removed))
            : Missing(expansion, reached);
        known.Joins[reached] = join = new(expansion, missing, Unions.Unite(expansion, missing));
        if (verifies) Verify(site, slot, "join", expansion.Union(reached), join.Admitted);
        return join.Admitted;
    }

    // A slot use's expansion by bounds, checked against the build's targets once a build.
    private Expansion Known(string site, DispatchSlot slot, IReadOnlyList<FlowBound> bounds,
        IReadOnlyDictionary<string, DispatchTargetModel>? targets, Func<CliTypeIdentity, FlowBound, bool> within)
    {
        if (_checked.Add(slot)) Check(slot, targets, within);
        var expansions = _slots[slot];
        var key = BoundsKey(bounds);
        if (expansions.ByBounds.TryGetValue(key, out var known))
        {
            if (verifies) Verify(site, slot, "expansion", Expand(targets, bounds, _fresh ?? within), known.Receivers);
        }
        else
        {
            foreach (var bound in bounds)
            {
                if (!expansions.ByBound.ContainsKey(bound))
                    expansions.ByBound.Add(bound, Sets.Share(Expand(targets, [bound], within)));
            }
            expansions.ByBounds.Add(key, known = new(bounds, United(expansions.ByBound, bounds)));
        }
        return known;
    }

    // What any of the bounds holds, from what each holds: the largest set first, which often holds the others.
    private ImmutableHashSet<CliTypeIdentity> United(Dictionary<FlowBound, ImmutableHashSet<CliTypeIdentity>> byBound,
        IReadOnlyList<FlowBound> bounds) =>
        bounds.Select(bound => byBound[bound]).OrderByDescending(static receivers => receivers.Count)
            .Aggregate(Unions.Unite);

    // What reached a site that its expansion lacks, as one set for all the sites that add the same.
    private ImmutableHashSet<CliTypeIdentity> Missing(ImmutableHashSet<CliTypeIdentity> expansion,
        IReadOnlySet<CliTypeIdentity> reached)
    {
        ImmutableHashSet<CliTypeIdentity>.Builder? missing = null;
        foreach (var receiver in reached)
        {
            if (!expansion.Contains(receiver)) (missing ??= ImmutableHashSet.CreateBuilder<CliTypeIdentity>()).Add(receiver);
        }
        return missing is null ? [] : Sets.Share(missing.ToImmutable());
    }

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

    // The bounds as a key, so sites with equal bounds share an expansion; a site's bounds are the first build's, so
    // their key is built once.
    private string BoundsKey(IReadOnlyList<FlowBound> bounds)
    {
        if (!_boundsKeys.TryGetValue(bounds, out var key)) _boundsKeys.Add(bounds, key = Key(bounds));
        return key;
    }

    internal static string Key(IReadOnlyList<FlowBound> bounds) =>
        string.Join(";", bounds.Select(static bound => string.Join(",", bound.Types.Select(static type => type.CanonicalName))));

    // A slot use keeps its expansions while its targets' receivers are those they were computed over; where they
    // changed, what each bound holds loses the receivers that left and gains those that arrived within it, and the
    // expansions of the changed bounds are united again.
    private void Check(DispatchSlot slot, IReadOnlyDictionary<string, DispatchTargetModel>? targets,
        Func<CliTypeIdentity, FlowBound, bool> within)
    {
        if (!_slots.TryGetValue(slot, out var known))
        {
            _slots.Add(slot, new(Receivers(targets), new(FlowBoundTypesComparer.Instance), new(StringComparer.Ordinal)));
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
        var changed = new HashSet<FlowBound>(FlowBoundTypesComparer.Instance);
        foreach (var (bound, held) in known.ByBound.ToList())
        {
            var updated = held;
            foreach (var receiver in left) updated = updated.Remove(receiver);
            foreach (var receiver in arrived)
            {
                if (within(receiver, bound)) updated = updated.Add(receiver);
            }
            if (ReferenceEquals(updated, held)) continue;
            known.ByBound[bound] = Sets.Share(updated);
            changed.Add(bound);
        }
        foreach (var (key, expansion) in known.ByBounds.ToList())
        {
            if (!expansion.Bounds.Any(changed.Contains)) continue;
            var updated = United(known.ByBound, expansion.Bounds);
            known.ByBounds[key] = expansion with
            {
                Receivers = updated,
                Previous = expansion.Receivers,
                Removed = [.. left.Where(expansion.Receivers.Contains)],
                Added = [.. arrived.Where(updated.Contains)],
            };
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

    // ByBound: the receivers each bound holds. ByBounds: the expansions, by the key of their bounds.
    private sealed record SlotExpansions(HashSet<CliTypeIdentity> Receivers,
        Dictionary<FlowBound, ImmutableHashSet<CliTypeIdentity>> ByBound, Dictionary<string, Expansion> ByBounds);

    // Bounds: those of the sites that share the expansion (equal by key). Previous, Removed and Added: its receivers
    // before its last update and what that update took out and put in, which bring a join made over Previous up to date.
    // Joins, by the set that reached the sites, follow it through its updates.
    private sealed record Expansion(IReadOnlyList<FlowBound> Bounds, ImmutableHashSet<CliTypeIdentity> Receivers)
    {
        internal ImmutableHashSet<CliTypeIdentity>? Previous { get; init; }

        internal IReadOnlyList<CliTypeIdentity> Removed { get; init; } = [];

        internal IReadOnlyList<CliTypeIdentity> Added { get; init; } = [];

        internal Dictionary<ImmutableHashSet<CliTypeIdentity>, Join> Joins { get; } = [];
    }

    // Missing: what reached the site that the expansion lacks; Admitted is the expansion with it.
    private sealed record Join(
        ImmutableHashSet<CliTypeIdentity> Expansion,
        ImmutableHashSet<CliTypeIdentity> Missing,
        ImmutableHashSet<CliTypeIdentity> Admitted);
}
