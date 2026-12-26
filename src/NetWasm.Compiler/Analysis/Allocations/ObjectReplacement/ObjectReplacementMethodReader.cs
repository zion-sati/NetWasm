// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal sealed class ObjectReplacementMethodReader(
    IControlFlowGraphBuilder graphs,
    ITypedStackValidator stacks,
    IHandlerInstructionFinder handlers) : IObjectReplacementMethodReader
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly ITypedStackValidator _stacks = stacks ?? throw new ArgumentNullException(nameof(stacks));
    private readonly IHandlerInstructionFinder _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));

    public ObjectReplacementMethod Read(CilMethodBody body, IReadOnlySet<int> entries)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(entries);
        var graph = _graphs.Build(body);
        var entryStacks = _stacks.Validate(graph).InstructionEntryStacks;
        return new(body, entries, graph, entryStacks, new StackSlotProducers(body, entryStacks), _handlers.Find(body),
            body.Instructions.Select(static (instruction, index) => (instruction.Offset, index))
                .ToDictionary(static pair => pair.Offset, static pair => pair.index),
            new LocalAccesses(body),
            [.. graph.Blocks.SelectMany(static block => Enumerable.Repeat(block.Index, block.Instructions.Length))],
            body.ExceptionRegions.SelectMany(static region => new[] { region.HandlerOffset, region.FilterOffset }.OfType<int>().Distinct(),
                static (region, start) => (region, start)).ToLookup(static pair => pair.start, static pair => pair.region));
    }
}
