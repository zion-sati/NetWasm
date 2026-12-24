// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Every path from the exit reaches the join, or ends the region before it (a return, a throw, or a leave out of the
// allowed blocks), without re-entering the loop. A path that ends in anything else, such as an endfinally, neither
// arrives nor ends the region.
internal sealed class ExitJoinPathVerifier : IExitJoinPathVerifier
{
    public bool Verify(ControlFlowGraph graph, int exit, int join, ImmutableHashSet<int> loop,
        ImmutableHashSet<int> allowed)
    {
        if (exit == join) return true;
        var seen = new HashSet<int> { exit };
        var pending = new Stack<int>([exit]);
        while (pending.TryPop(out var block))
        {
            if (loop.Contains(block)) return false;
            var successors = graph.Successors[block];
            if (successors.IsEmpty &&
                graph.GetBlock(block).Terminator.Operation is not (CilOperation.Return or CilOperation.Throw or
                    CilOperation.Rethrow))
            {
                return false;
            }
            foreach (var successor in successors)
            {
                if (successor == join) continue;
                if (!allowed.Contains(successor))
                {
                    if (graph.GetBlock(block).Terminator.Operation != CilOperation.Leave) return false;
                    continue;
                }
                if (seen.Add(successor)) pending.Push(successor);
            }
        }
        return true;
    }
}
