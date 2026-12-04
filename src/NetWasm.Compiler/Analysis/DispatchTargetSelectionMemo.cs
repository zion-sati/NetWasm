// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.InteropServices;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The targets a site's receiver bound selects from its slot use's targets, kept across the closure builds of one
// analysis's reduction rounds. The selection is a pure function of the bound and the slot
// use's target list, which the snapshot orders by receiver and method name, so it does not depend on discovery order:
// when a round's list for a slot use equals the one the memo last saw, each bound's selection is the same subsequence
// of it and is rebuilt by index from the round's own list, so no earlier round's objects reach the program. A list
// that differs drops the slot use's selections, and a round that has no list for a slot use drops it, so the memo
// holds one round's lists at most. Working state of the program builder: one per analysis.
internal sealed class DispatchTargetSelectionMemo
{
    private Dictionary<DispatchSlot, SlotSelections> _previous = [];
    private Dictionary<DispatchSlot, SlotSelections> _current = [];

    // Starts a round: what the last round kept is what this one may reuse.
    internal void BeginRound()
    {
        _previous = _current;
        _current = [];
    }

    // Ends a round: slot uses the round did not have are dropped with the last round's entries.
    internal void EndRound() => _previous = [];

    // The selection of the bound from the slot use's targets when the last round selected it from an equal list;
    // false when it must be selected afresh.
    internal bool TryReuse(
        DispatchSlot slot,
        CliTypeIdentity? bound,
        ImmutableArray<DispatchTargetModel> slotTargets,
        out ImmutableArray<DispatchTargetModel> selection)
    {
        selection = default;
        if (!_current.TryGetValue(slot, out var entry))
        {
            if (!_previous.Remove(slot, out entry) || !SameTargets(entry.Targets, slotTargets))
            {
                return false;
            }
            entry = new SlotSelections(slotTargets, entry.Indexes);
            _current.Add(slot, entry);
        }
        else if (!ReferenceEquals(ImmutableCollectionsMarshal.AsArray(entry.Targets),
                     ImmutableCollectionsMarshal.AsArray(slotTargets)) && !SameTargets(entry.Targets, slotTargets))
        {
            return false;
        }
        if (!entry.Indexes.TryGetValue(Key(bound), out var indexes))
        {
            return false;
        }
        selection = indexes is null ? slotTargets : Rebuild(slotTargets, indexes);
        return true;
    }

    // Keeps a fresh selection for later rounds: the indexes of the selected targets in the slot use's list.
    internal void Record(
        DispatchSlot slot,
        CliTypeIdentity? bound,
        ImmutableArray<DispatchTargetModel> slotTargets,
        ImmutableArray<DispatchTargetModel> selection)
    {
        if (!_current.TryGetValue(slot, out var entry) ||
            !ReferenceEquals(ImmutableCollectionsMarshal.AsArray(entry.Targets),
                ImmutableCollectionsMarshal.AsArray(slotTargets)))
        {
            entry = new SlotSelections(slotTargets, new Dictionary<string, int[]?>(StringComparer.Ordinal));
            _current[slot] = entry;
        }
        entry.Indexes[Key(bound)] = Indexes(slotTargets, selection);
    }

    // Verifying: a reused selection is the one selecting afresh gives, target for target.
    internal static void Confirm(DispatchSlot slot, CliTypeIdentity? bound, ImmutableArray<DispatchTargetModel> fresh,
        ImmutableArray<DispatchTargetModel> reused)
    {
        if (!fresh.SequenceEqual(reused))
        {
            throw new InvalidOperationException(
                $"a reused dispatch target selection differs from a fresh one: {slot.Operation} " +
                $"{slot.Declaration}, bound {bound?.CanonicalName ?? "none"}");
        }
    }

    // The selected targets' positions in the slot use's list; null when the selection is the whole list. The
    // selection is a subsequence of the list in its order, as the selector's contract states; anything else fails.
    private static int[]? Indexes(ImmutableArray<DispatchTargetModel> slotTargets,
        ImmutableArray<DispatchTargetModel> selection)
    {
        if (ReferenceEquals(ImmutableCollectionsMarshal.AsArray(slotTargets), ImmutableCollectionsMarshal.AsArray(selection)))
        {
            return null;
        }
        var indexes = new int[selection.Length];
        var next = 0;
        for (var i = 0; i < selection.Length; i++)
        {
            while (next < slotTargets.Length && !ReferenceEquals(slotTargets[next], selection[i]))
            {
                next++;
            }
            if (next == slotTargets.Length)
            {
                throw new InvalidOperationException(
                    "a dispatch site's target selection is not a subsequence of its slot use's targets");
            }
            indexes[i] = next++;
        }
        return indexes;
    }

    private static ImmutableArray<DispatchTargetModel> Rebuild(ImmutableArray<DispatchTargetModel> slotTargets,
        int[] indexes)
    {
        var builder = ImmutableArray.CreateBuilder<DispatchTargetModel>(indexes.Length);
        foreach (var index in indexes)
        {
            builder.Add(slotTargets[index]);
        }
        return builder.MoveToImmutable();
    }

    // Two lists are the same when they hold the same receivers and methods in the same order; canonical names
    // identify both.
    private static bool SameTargets(ImmutableArray<DispatchTargetModel> left, ImmutableArray<DispatchTargetModel> right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }
        for (var i = 0; i < left.Length; i++)
        {
            var a = left[i];
            var b = right[i];
            if (ReferenceEquals(a, b))
            {
                continue;
            }
            if (!string.Equals(a.ReceiverType.CanonicalName, b.ReceiverType.CanonicalName, StringComparison.Ordinal) ||
                !string.Equals(a.Method.CanonicalName, b.Method.CanonicalName, StringComparison.Ordinal))
            {
                return false;
            }
        }
        return true;
    }

    private sealed record SlotSelections(ImmutableArray<DispatchTargetModel> Targets, Dictionary<string, int[]?> Indexes);

    // A bound by canonical name; an unbounded site's is the empty name, which no type has.
    private static string Key(CliTypeIdentity? bound) => bound?.CanonicalName ?? string.Empty;
}
