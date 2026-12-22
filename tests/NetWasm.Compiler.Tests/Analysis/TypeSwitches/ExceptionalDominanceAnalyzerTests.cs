// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantRewriteTestSupport;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchGraphs;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

public sealed class ExceptionalDominanceAnalyzerTests
{
    [Fact]
    public void ABlockIsDominatedByTheBlockThatAlwaysPrecedesIt()
    {
        var graph = GraphOf(Nested());
        var (test, inner, nop, end) = (BlockOf(graph)[0], BlockOf(graph)[2], BlockOf(graph)[4], BlockOf(graph)[5]);

        var tree = Analyzer().Analyze(graph);

        Assert.Null(tree.ImmediateDominator(test));
        Assert.Equal(test, tree.ImmediateDominator(inner));
        Assert.Equal(inner, tree.ImmediateDominator(nop));
        Assert.Equal(test, tree.ImmediateDominator(end));
    }

    // try { Work(); } catch { }: the handler runs only when the try throws, so what dominates the try dominates it, and
    // the code after it too.
    [Fact]
    public void AHandlerIsDominatedByWhatDominatesItsTry()
    {
        var body = Body(
            Instruction(0, CilOperation.Call, new CilOperand.MethodInstance(Method())),
            Instruction(1, CilOperation.Leave, new CilOperand.BranchTarget(4)),
            Instruction(2, CilOperation.Pop),
            Instruction(3, CilOperation.Leave, new CilOperand.BranchTarget(4)),
            Instruction(4, CilOperation.Return)) with
        {
            ExceptionRegions = [new(CilExceptionRegionKind.Catch, 0, 2, 2, 2, new EntityKey(Assembly, 0x02000009), null)],
        };
        var graph = GraphOf(body);
        var blocks = BlockOf(graph);

        var tree = Analyzer().Analyze(graph);

        Assert.Equal(blocks[0], tree.ImmediateDominator(blocks[2]));
        Assert.Equal(blocks[0], tree.ImmediateDominator(blocks[4]));
    }

    [Fact]
    public void ABlockNothingReachesIsLeftOut()
    {
        var graph = GraphOf(Body(
            Instruction(0, CilOperation.LoadInt32, new CilOperand.ConstantI4(0)),
            Instruction(1, CilOperation.Return),
            Instruction(2, CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
            Instruction(3, CilOperation.Return)));

        var tree = Analyzer().Analyze(graph);

        Assert.Equal(graph.ReachableBlocks, tree.Blocks);
        Assert.DoesNotContain(BlockOf(graph)[2], tree.Blocks);
    }

    [Fact]
    public void RejectsMissingDependenciesAndGraph()
    {
        Assert.Throws<ArgumentNullException>(() => new ExceptionalDominanceAnalyzer(null!));
        Assert.Throws<ArgumentNullException>(() => Analyzer().Analyze(null!));
    }

    private static ExceptionalDominanceAnalyzer Analyzer() => new(new DominatorTreeBuilder());
}
