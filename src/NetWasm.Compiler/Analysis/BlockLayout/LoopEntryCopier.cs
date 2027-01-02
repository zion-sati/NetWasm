// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.BlockLayout;

// A loop that sets up its locals and then runs a loop of its own goes back to the inner loop, with a copy of that code, so
// the two are one loop. An iterator that filters leaves this form: its MoveNext reads its fields first, and then looks for
// the next element.
internal sealed class LoopEntryCopier(IControlFlowGraphBuilder graphs, ILoopEntryFinder entries) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ILoopEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // The proofs name instructions by their offsets.
        if (body.ArrayBoundsProof is not null || body.IntegerCheckProof is not null) return body;
        var graph = _graphs.Build(body);
        var indices = InstructionSpans.Indices(body);
        var copies = _entries.Find(graph)
            .SelectMany(entry => entry.Latches.Select(latch => Copy(graph, entry, graph.Blocks[latch].Terminator, indices)))
            .OrderBy(static copy => copy.First).ToList();
        return copies.Count == 0 ? body : InstructionSpans.Splice(body, copies) with { MaxStack = body.MaxStack };
    }

    private static InstructionSpan Copy(ControlFlowGraph graph, LoopEntry entry, CilInstruction last, Dictionary<int, int> indices)
    {
        var place = indices[last.Offset];
        return new(place, place,
        [
            .. last.Operation == CilOperation.Branch ? [] : (CilInstruction[])[last],
            .. graph.Blocks[entry.Header].Instructions
                .Where(static instruction => instruction.Operation is not (CilOperation.Nop or CilOperation.Branch))
                .Select(instruction => instruction with { Offset = last.Offset, OriginalOffset = instruction.SourceOffset }),
            InstructionSpans.Synthetic(last, CilOperation.Branch, new CilOperand.BranchTarget(graph.Blocks[entry.Inner].StartOffset)),
        ]);
    }
}
