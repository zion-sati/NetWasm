// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.PlatformGuards;

internal sealed class LivePredecessorFinder(IGuardedSuccessorResolver successors) : ILivePredecessorFinder
{
    private readonly IGuardedSuccessorResolver _successors = successors ?? throw new ArgumentNullException(nameof(successors));

    // The live ways into each instruction; the method's entry and each handler and filter also have an outside one
    // (-1), so no proof runs into them.
    public Dictionary<int, HashSet<int>> Find(ImmutableArray<RawCilInstruction> raw, ImmutableArray<ExceptionRegion> regions,
        IReadOnlyDictionary<int, int> branches, ImmutableHashSet<int> live)
    {
        var byOffset = raw.Select((instruction, index) => (instruction.Offset, Index: index))
            .ToDictionary(item => item.Offset, item => item.Index);
        var predecessors = new Dictionary<int, HashSet<int>>();
        void Add(int target, int from)
        {
            if (!predecessors.TryGetValue(target, out var set)) predecessors[target] = set = [];
            set.Add(from);
        }
        Add(raw[0].Offset, -1);
        foreach (var region in regions)
        {
            Add(region.HandlerOffset, -1);
            if (region.Kind == ExceptionRegionKind.Filter) Add(region.FilterOffset, -1);
        }
        foreach (var offset in live)
        {
            foreach (var successor in _successors.Resolve(raw, byOffset[offset], branches)) Add(successor, offset);
        }
        return predecessors;
    }
}
