// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A null test at a join that only null and string literals reach has its answer where each of them is loaded, so the answer
// is loaded instead and no literal is placed for a test alone:
//   ldnull; br J      ldstr "a"; J: ldnull; cgt.un      becomes      ldc.i4.0; br J      ldc.i4.1; J:
// Nothing else reads the references: a value left at the end of a block is its successor's, and the test takes it first.
internal sealed class LiteralNullTestFolder(IControlFlowGraphBuilder graphs) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // The proofs are keyed by instruction offset, which the rewrite renumbers.
        if (body.ArrayBoundsProof is not null || body.IntegerCheckProof is not null ||
            !body.Instructions.Any(static instruction => instruction.Operation == CilOperation.LoadString))
        {
            return body;
        }
        var graph = _graphs.Build(body);
        var replacements = new Dictionary<int, List<CilInstruction>>();
        foreach (var index in graph.ReachableBlocks)
        {
            if (Test(graph.GetBlock(index)) is not { } test || Loads(graph, index) is not { } loads) continue;
            foreach (var load in loads)
            {
                var answer = load.Operation == CilOperation.LoadString == test.NotNullIsOne ? 1 : 0;
                replacements[load.Offset] =
                    [load with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(answer) }];
            }
            foreach (var instruction in test.Removed) replacements[instruction.Offset] = [];
        }
        return replacements.Count == 0
            ? body
            : RenumberedInstructions.Splice(body, [.. body.Instructions.Select(instruction =>
                replacements.GetValueOrDefault(instruction.Offset) ?? [instruction])]);
    }

    // The null test a block starts with. A branch on the reference itself stays, and tests the answer.
    private static NullTest? Test(BasicBlock block) => block.Instructions switch
    {
        [{ Operation: CilOperation.BranchIfTrue or CilOperation.BranchIfFalse }] => new([], true),
        [{ Operation: CilOperation.LoadNull } none, { Operation: CilOperation.CompareGreaterThanUnsigned } compare, ..] =>
            new([none, compare], true),
        [{ Operation: CilOperation.LoadNull } none, { Operation: CilOperation.CompareEqual } compare, ..] =>
            new([none, compare], false),
        _ => null,
    };

    // The loads whose values reach the block, when each path into it ends in one and at least one is a literal. A block that
    // is only a `br`, as inlining leaves, passes its own paths on.
    private static List<CilInstruction>? Loads(ControlFlowGraph graph, int target)
    {
        var loads = new List<CilInstruction>();
        var seen = new HashSet<int>();
        var pending = new Stack<int>([target]);
        while (pending.TryPop(out var block))
        {
            foreach (var predecessor in graph.Predecessors[block])
            {
                if (!graph.ReachableBlocks.Contains(predecessor) || !seen.Add(predecessor)) continue;
                switch (graph.GetBlock(predecessor).Instructions)
                {
                    case [{ Operation: CilOperation.Branch }] when !graph.Predecessors[predecessor].IsEmpty:
                        pending.Push(predecessor);
                        break;
                    case [.., { Operation: CilOperation.LoadNull or CilOperation.LoadString } load, { Operation: CilOperation.Branch }]:
                        loads.Add(load);
                        break;
                    case [.., { Operation: CilOperation.LoadNull or CilOperation.LoadString } load]:
                        loads.Add(load);
                        break;
                    default:
                        return null;
                }
            }
        }
        return loads.Exists(static load => load.Operation == CilOperation.LoadString) ? loads : null;
    }

    // What of the test goes, and whether it answers 1 for a reference that is not null.
    private sealed record NullTest(IReadOnlyList<CilInstruction> Removed, bool NotNullIsOne);
}
