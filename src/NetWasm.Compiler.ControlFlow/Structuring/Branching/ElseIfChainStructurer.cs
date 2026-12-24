// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Structuring.Branching;

// Each arm and what follows the last link are built with the path the chain started with: the recursion added each
// condition to it, but an arm, a closed region, reaches no condition, and what follows the last link reaches one only
// through the chain's first condition, which the path holds; a path per link would cost the chain's length squared.
internal sealed class ElseIfChainStructurer(IElseIfChainAssembler assembler) : IElseIfChainStructurer
{
    private readonly IElseIfChainAssembler _assembler = assembler ??
        throw new ArgumentNullException(nameof(assembler));

    public IEnumerable<HeapCall<object?>> Structure(
        IStructuredControlFlowBuilder structuredControlFlowBuilder,
        ControlFlowStructuringState state,
        int join,
        IReadOnlyList<ElseIfLink> links,
        ImmutableHashSet<int> allowed,
        HashSet<int> path)
    {
        var bodies = new StructuredSequenceDraft[links.Count];
        for (var index = 0; index < links.Count; index++)
        {
            yield return HeapCall.Call(structuredControlFlowBuilder.Structure(state, links[index].BodyStart, join, allowed, [.. path]));
            bodies[index] = state.Returned<StructuredSequenceDraft>();
        }
        yield return HeapCall.Call(structuredControlFlowBuilder.Structure(state, links[^1].Continuation, join, allowed, [.. path]));
        var remainder = state.Returned<StructuredSequenceDraft>();
        yield return HeapCall.Return<object?>(_assembler.Assemble(state, join, links, bodies, remainder));
    }
}
