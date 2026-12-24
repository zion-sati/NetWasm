// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

// The graphs and trees the type switch actors' tests share: bodies whose instruction offsets are their indexes.
internal static class TypeSwitchGraphs
{
    public static ControlFlowGraph GraphOf(CilMethodBody body) => new ControlFlowGraphBuilderFactory().Create().Build(body);

    // Each instruction's block, by index.
    public static int[] BlockOf(ControlFlowGraph graph)
    {
        var blocks = new int[graph.MethodBody.Instructions.Length];
        foreach (var block in graph.Blocks)
        {
            foreach (var instruction in block.Instructions) blocks[instruction.Offset] = block.Index;
        }
        return blocks;
    }

    // A tree over the graph's reachable blocks from each one's immediate dominator, null for a root.
    public static DominatorTree Tree(ControlFlowGraph graph, params (int Block, int? Parent)[] immediate) =>
        DominatorTree.FromImmediateDominators(graph.ReachableBlocks, immediate.ToDictionary(pair => pair.Block, pair => pair.Parent));

    // if (a) { if (b) { nop } } return 0, with the tests ending blocks 0 and 1, the nop block 2 and the return block 3.
    public static CilMethodBody Nested() => Body(
        Instruction(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
        Instruction(1, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(5)),
        Instruction(2, CilOperation.LoadArgument, new CilOperand.Index(1)),
        Instruction(3, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(5)),
        Instruction(4, CilOperation.Nop),
        Instruction(5, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
        Instruction(6, CilOperation.Return));
}
