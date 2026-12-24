// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.EntryInitialization;

// Paths that reach different types first, or something observable, an exit or an edge back into a loop, have no first
// access. A block's successors come before it in the postorder, except over edges back into loops, which end the paths,
// so one pass over the blocks finds them all.
internal sealed class FirstStaticAccessFinder(
    IStaticFieldAccessClassifier accesses,
    IStaticFieldOwnerReader owners,
    IPendingInitializationDecider pending,
    IUnobservableInstructionClassifier unobservable) : IFirstStaticAccessFinder
{
    private readonly IStaticFieldAccessClassifier _accesses = accesses ?? throw new ArgumentNullException(nameof(accesses));
    private readonly IStaticFieldOwnerReader _owners = owners ?? throw new ArgumentNullException(nameof(owners));
    private readonly IPendingInitializationDecider _pending = pending ?? throw new ArgumentNullException(nameof(pending));
    private readonly IUnobservableInstructionClassifier _unobservable = unobservable ??
        throw new ArgumentNullException(nameof(unobservable));

    public IReadOnlyList<CilInstruction?> Find(ControlFlowGraph graph, DepthFirstWalk walk, EntryInitializationState state)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(walk);
        var first = new CilInstruction?[graph.Blocks.Length];
        foreach (var block in walk.Postorder)
        {
            CilInstruction? found = null;
            var ended = false;
            foreach (var instruction in graph.GetBlock(block).Instructions)
            {
                if (_accesses.Classify(instruction) && _pending.IsPending(_owners.Read(instruction), state))
                {
                    found = instruction;
                    break;
                }
                if (!_unobservable.Classify(instruction))
                {
                    ended = true;
                    break;
                }
            }
            if (found is null && !ended)
            {
                var successors = graph.Successors[block];
                foreach (var successor in successors)
                {
                    if (walk.Retreating.Contains((block, successor)) || first[successor] is not { } next ||
                        found is not null && !_owners.Read(found).Initializes(_owners.Read(next)))
                    {
                        found = null;
                        break;
                    }
                    found ??= next;
                }
            }
            first[block] = found;
        }
        return first;
    }
}
