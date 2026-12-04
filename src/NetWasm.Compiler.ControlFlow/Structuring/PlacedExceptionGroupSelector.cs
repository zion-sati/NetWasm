// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// The method's top-level groups in the forms its body lays them out (ExceptionRegionSequenceStepExecutor): on their own,
// with their dispatcher built if they need one, or without one where an enclosing dispatcher holds their continuations,
// or both. A group the body lays out in neither form stays listed as built, so validation reports it as unreachable.
internal sealed class PlacedExceptionGroupSelector(IExceptionGroupCollector groups) : IPlacedExceptionGroupSelector
{
    private readonly IExceptionGroupCollector _groups = groups ?? throw new ArgumentNullException(nameof(groups));

    public ImmutableArray<StructuredExceptionGroupDraft> Select(
        ControlFlowStructuringState state,
        ValidatedControlFlowGraph validated,
        ImmutableArray<StructuredExceptionGroupDraft> topLevel,
        StructuredSequenceDraft body)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(validated);
        ArgumentNullException.ThrowIfNull(body);
        if (state.EnclosedExceptionGroups.Count == 0)
        {
            return state.DispatchedExceptionGroups.Count == 0 ? topLevel : [.. topLevel.Select(OnItsOwn)];
        }
        var reached = _groups.Collect(new StructuredMethodDraft(validated, body, [], []))
            .ToHashSet(ReferenceEqualityComparer.Instance);
        var placed = ImmutableArray.CreateBuilder<StructuredExceptionGroupDraft>(topLevel.Length);
        foreach (var built in topLevel)
        {
            var group = OnItsOwn(built);
            if (!state.EnclosedExceptionGroups.TryGetValue(built, out var enclosed))
            {
                placed.Add(group);
                continue;
            }
            var enclosedReached = reached.Contains(enclosed);
            if (reached.Contains(group) || !enclosedReached) placed.Add(group);
            if (enclosedReached) placed.Add(enclosed);
        }
        return placed.ToImmutable();

        StructuredExceptionGroupDraft OnItsOwn(StructuredExceptionGroupDraft built) =>
            state.DispatchedExceptionGroups.TryGetValue(built, out var dispatched) ? dispatched : built;
    }
}
