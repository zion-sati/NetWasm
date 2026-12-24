// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

internal sealed class IndexLivenessChecker : IIndexLivenessChecker
{
    public bool Check(ControlFlowGraph graph, ArrayLoopInduction loop)
    {
        var pending = new Stack<int>(loop.LoopBlocks.SelectMany(block => graph.Successors[block])
            .Where(block => !loop.LoopBlocks.Contains(block)));
        var seen = new HashSet<int>();
        while (pending.TryPop(out var block))
        {
            if (!seen.Add(block)) continue;
            var written = false;
            foreach (var instruction in graph.GetBlock(block).Instructions)
            {
                if (instruction is not
                    {
                        Operation: CilOperation.LoadLocal or CilOperation.StoreLocal,
                        Operand: CilOperand.Index { Value: var local },
                    } || local != loop.IndexLocal)
                    continue;
                if (instruction.Operation == CilOperation.LoadLocal) return true;
                written = true;
                break;
            }
            if (written) continue;
            foreach (var successor in graph.Successors[block]) pending.Push(successor);
        }
        return false;
    }
}
