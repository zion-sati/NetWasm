// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// The blocks a set of blocks strictly dominates, over one graph whose dominator tree is A{B{C}, D{E, F}}:
// 0 ldarg.0; 1 brfalse 5 (A); 2 ldarg.0; 3 brfalse 5 (B); 4 nop (C); 5 ldarg.0; 6 brfalse 8 (D); 7 nop (E); 8 ret (F).
public sealed class StrictlyDominatedBlocksTests
{
    private static readonly AssemblyIdentity Assembly = new("StrictlyDominatedBlocksTests");

    [Theory]
    [InlineData("", "")]
    [InlineData("A", "BCDEF")]
    [InlineData("B", "C")]
    [InlineData("D", "EF")]
    [InlineData("C", "")]
    [InlineData("DB", "CEF")]
    [InlineData("AD", "BCDEF")]
    [InlineData("CB", "C")]
    public void TheBlocksBelowAnyOfTheSetAreTheOnesContained(string set, string contained)
    {
        var (graph, blocks) = Graph();
        var walk = DominatorTreeWalk.Of(graph,
            new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()).Analyze(graph, graph.Entry.Index, graph.ReachableBlocks));

        var below = StrictlyDominatedBlocks.Of(walk, set.Select(name => blocks[name]));

        Assert.Equal(contained, string.Concat("ABCDEF".Where(name => below.Contains(blocks[name]))));
    }

    private static (ControlFlowGraph Graph, Dictionary<char, int> Blocks) Graph()
    {
        var signature = MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.I4);
        var type = CliTypeIdentity.Named(Assembly, "Test", "Owner", isValueType: false);
        var owner = new MethodInstanceModel(new MethodDefinitionModel(new EntityKey(Assembly, 0x06000001),
            new EntityKey(Assembly, 0x02000001), "Run", true, signature, 1), type, [], signature);
        (CilOperation, CilOperand)[] code =
        [
            (CilOperation.LoadArgument, new CilOperand.Index(0)), (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(5)),
            (CilOperation.LoadArgument, new CilOperand.Index(0)), (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(5)),
            (CilOperation.Nop, new CilOperand.None()),
            (CilOperation.LoadArgument, new CilOperand.Index(0)), (CilOperation.BranchIfFalse, new CilOperand.BranchTarget(8)),
            (CilOperation.Nop, new CilOperand.None()),
            (CilOperation.Return, new CilOperand.None()),
        ];
        var body = new CilMethodBody(owner.Definition, 1, [],
            [.. code.Select((instruction, offset) => new CilInstruction(offset, offset + 1, instruction.Item1, instruction.Item2))])
        {
            MethodInstance = owner,
            ExceptionRegions = [],
        };
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var blocks = new Dictionary<char, int>
        {
            ['A'] = graph.GetBlockAtOffset(0).Index,
            ['B'] = graph.GetBlockAtOffset(2).Index,
            ['C'] = graph.GetBlockAtOffset(4).Index,
            ['D'] = graph.GetBlockAtOffset(5).Index,
            ['E'] = graph.GetBlockAtOffset(7).Index,
            ['F'] = graph.GetBlockAtOffset(8).Index,
        };
        return (graph, blocks);
    }
}
