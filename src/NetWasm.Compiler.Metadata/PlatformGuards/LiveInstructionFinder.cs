// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.PlatformGuards;

internal sealed class LiveInstructionFinder(IGuardedSuccessorResolver successors) : ILiveInstructionFinder
{
    private readonly IGuardedSuccessorResolver _successors = successors ?? throw new ArgumentNullException(nameof(successors));

    // The instructions the method's entry reaches when each proven branch goes only its proven way, with the handlers
    // and filters of the tries it reaches; null when a target is not an instruction, which the decoder rejects.
    // A live instruction reaches the handlers of the tries around it: with the tries nested, through its innermost try
    // and that try's parents up to the first already reached (whose parents are then reached too), so each try is
    // reached once; tries that overlap without nesting (invalid, rejected later) are checked per instruction.
    public ImmutableHashSet<int>? Find(ImmutableArray<RawCilInstruction> raw, ImmutableArray<ExceptionRegion> regions,
        IReadOnlyDictionary<int, int> branches)
    {
        var byOffset = raw.Select((instruction, index) => (instruction.Offset, Index: index))
            .ToDictionary(item => item.Offset, item => item.Index);
        var tries = TryNesting.Build(raw, regions);
        var live = ImmutableHashSet.CreateBuilder<int>();
        var pending = new Queue<int>();
        var reached = tries is null ? null : new bool[tries.Entries.Length];
        pending.Enqueue(raw[0].Offset);
        while (pending.Count != 0)
        {
            var offset = pending.Dequeue();
            if (!live.Add(offset)) continue;
            if (!byOffset.TryGetValue(offset, out var index)) return null;
            foreach (var successor in _successors.Resolve(raw, index, branches)) pending.Enqueue(successor);
            if (tries is not null)
            {
                for (var group = tries.Innermost[index]; group >= 0 && !reached![group]; group = tries.Parents[group])
                {
                    reached[group] = true;
                    foreach (var entry in tries.Entries[group]) pending.Enqueue(entry);
                }
                continue;
            }
            foreach (var region in regions)
            {
                if (offset < region.TryOffset || offset >= region.TryOffset + region.TryLength) continue;
                pending.Enqueue(region.HandlerOffset);
                if (region.Kind == ExceptionRegionKind.Filter) pending.Enqueue(region.FilterOffset);
            }
        }
        return live.ToImmutable();
    }

    // The method's try ranges (clauses sharing one range grouped) as a ProtectedRangeNesting over its instructions,
    // with the handler and filter entries of each range's clauses. Null when two ranges overlap without nesting.
    private sealed record TryNesting(int[] Innermost, int[] Parents, int[][] Entries)
    {
        public static TryNesting? Build(ImmutableArray<RawCilInstruction> raw, ImmutableArray<ExceptionRegion> regions)
        {
            var groups = regions
                .GroupBy(region => (Start: region.TryOffset, End: region.TryOffset + region.TryLength))
                .Select(group => (group.Key, Entries: group
                    .SelectMany(region => region.Kind == ExceptionRegionKind.Filter
                        ? new[] { region.HandlerOffset, region.FilterOffset }
                        : new[] { region.HandlerOffset })
                    .ToArray()))
                .ToArray();
            var nesting = ProtectedRangeNesting.Build(
                [.. groups.Select(group => group.Key)],
                [.. raw.Select(instruction => instruction.Offset)]);
            return nesting is null
                ? null
                : new(nesting.Innermost, nesting.Parents, [.. groups.Select(group => group.Entries)]);
        }
    }
}
