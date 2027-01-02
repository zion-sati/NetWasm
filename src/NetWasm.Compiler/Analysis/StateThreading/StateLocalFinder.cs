// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// A state is a local held as an int32, such as a bool or an enum, whose every store is a constant, a copy of such a local,
// or a count of its own: the paths to a read then settle what it reads, or that it counts there. A narrow local holds only its type's values, since a store that
// might not fit was converted (NarrowingCoercionFinder), so it reads the constant as it was. A local whose address is
// taken, or that is pinned, changes or is seen without a load or a store. So is one that tells a catch to let exceptions
// pass. Those hold no state, nor do the ones left out as a handler uses them, and neither does a local such a local is
// copied to.
internal sealed class StateLocalFinder(ISlotAccessReader slots, IHandledLocalFinder leftOut, ICountingStoreFinder counting,
    IStoredSourceReader sources) : IStateLocalFinder
{
    private readonly ISlotAccessReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly IHandledLocalFinder _leftOut = leftOut ?? throw new ArgumentNullException(nameof(leftOut));
    private readonly ICountingStoreFinder _counting = counting ?? throw new ArgumentNullException(nameof(counting));
    private readonly IStoredSourceReader _sources = sources ?? throw new ArgumentNullException(nameof(sources));

    public ImmutableArray<ImmutableArray<int>> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var excluded = Excluded(body);
        var counting = _counting.Find(instructions);
        var constants = new HashSet<int>();
        var read = new HashSet<int>();
        var copies = new List<(int From, int To)>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (_slots.Read(instructions[index]) is not { Slot: (false, var local), Kind: var kind }) continue;
            if (kind == SlotAccessKind.Address)
            {
                excluded.Add(local);
            }
            else if (kind == SlotAccessKind.Load)
            {
                read.Add(local);
            }
            // A store takes a value, so an instruction comes before it.
            else if (instructions[index - 1].Operation == CilOperation.LoadInt32)
            {
                constants.Add(local);
            }
            else if (_sources.Read(instructions, index) is { } source)
            {
                copies.Add((source, local));
            }
            else if (!counting.Contains(instructions[index].Offset))
            {
                excluded.Add(local);
            }
        }
        var stored = constants.Concat(copies.Select(static copy => copy.To)).Where(read.Contains).ToHashSet();
        stored.RemoveWhere(local => excluded.Contains(local) || body.Locals[local] != CliValueKind.I4);
        RemoveCopiesOfOthers(stored, copies);
        return Groups(stored, copies, constants);
    }

    private HashSet<int> Excluded(CilMethodBody body)
    {
        var excluded = body.PinnedLocals.ToHashSet();
        foreach (var region in body.ExceptionRegions)
        {
            if (region.PassThroughLocal is { } passThrough) excluded.Add(passThrough);
        }
        excluded.UnionWith(_leftOut.Find(body));
        return excluded;
    }

    // Takes out each local that one outside the set is copied to, and then those it is copied to.
    private static void RemoveCopiesOfOthers(HashSet<int> locals, List<(int From, int To)> copies)
    {
        var copiedTo = copies.ToLookup(static copy => copy.From, static copy => copy.To);
        var pending = new Stack<int>(copies.Select(static copy => copy.From).Where(local => !locals.Contains(local)));
        while (pending.TryPop(out var source))
        {
            foreach (var copy in copiedTo[source])
            {
                if (locals.Remove(copy)) pending.Push(copy);
            }
        }
    }

    // The locals copies join, for each group the method sets a constant in.
    private static ImmutableArray<ImmutableArray<int>> Groups(
        HashSet<int> locals, List<(int From, int To)> copies, HashSet<int> constants)
    {
        var joined = copies.Where(copy => locals.Contains(copy.From) && locals.Contains(copy.To))
            .SelectMany(static copy => new[] { copy, (From: copy.To, To: copy.From) })
            .ToLookup(static copy => copy.From, static copy => copy.To);
        var groups = ImmutableArray.CreateBuilder<ImmutableArray<int>>();
        var grouped = new HashSet<int>();
        foreach (var local in locals.Order())
        {
            if (!grouped.Add(local)) continue;
            var group = new List<int> { local };
            for (var index = 0; index < group.Count; index++)
            {
                group.AddRange(joined[group[index]].Where(grouped.Add));
            }
            if (group.Exists(constants.Contains)) groups.Add([.. group.Order()]);
        }
        return groups.ToImmutable();
    }
}
