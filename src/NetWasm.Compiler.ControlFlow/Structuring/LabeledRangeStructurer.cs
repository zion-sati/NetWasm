// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// A range whose blocks and protected blocks each stand once, with labels for the branches between them.
internal sealed class LabeledRangeStructurer(IReducibleControlFlowStructurer layouts) : INestedGroupRangeStructurer
{
    private readonly IReducibleControlFlowStructurer _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    public StructuredSequenceDraft Structure(
        ControlFlowStructuringState state,
        int offset,
        int length,
        IReadOnlyList<StructuredExceptionGroupDraft> groups)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(groups);
        var graph = state.Graph;
        var entries = groups.ToImmutableDictionary(group => graph.GetBlockAtOffset(group.TryOffset).Index);
        var nested = groups.SelectMany(group => group.Clauses.SelectMany(Ranges).Prepend((Start: group.TryOffset, Length: group.TryLength)))
            .Distinct()
            .SelectMany(range => BlocksStarting.Between(graph, range.Start, range.Start + range.Length));
        var blocks = BlocksStarting.Between(graph, offset, offset + length)
            .Except(nested)
            .Union(entries.Keys)
            .Intersect(graph.ReachableBlocks);
        return _layouts.Structure(state.Validated, new(graph.GetBlockAtOffset(offset).Index, blocks) { Groups = entries }) ??
            throw new StructuredMethodValidationException(new InvalidOperationException(
                $"The code at IL_{offset:x4} enters a loop at more than one place, or is not all reached from its start."));
    }

    private static IEnumerable<(int Start, int Length)> Ranges(StructuredExceptionClauseDraft clause)
    {
        yield return (clause.Region.HandlerOffset, clause.Region.HandlerLength);
        if (clause.Region.FilterOffset is int filter) yield return (filter, clause.Region.HandlerOffset - filter);
    }
}
