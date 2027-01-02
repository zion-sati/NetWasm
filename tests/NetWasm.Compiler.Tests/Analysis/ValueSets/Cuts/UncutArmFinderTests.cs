// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ValueSets;
using NetWasm.Compiler.Analysis.ValueSets.Cuts;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ValueSets.ValueFlowFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ValueSets.Cuts;

public sealed class UncutArmFinderTests
{
    private static readonly WithheldCodeCutter Cutter = new(new UnreachableInstructionRewriter(new ControlFlowGraphBuilderFactory().Create(),
        new UnreachableInstructionEraser()));

    // Tests the argument against 3 and then against 4: the first leads to 8 and the second to 10.
    private static readonly CilMethodBody Tests = Body(Take, [],
        At(CilOperation.LoadArgument, 0), Number(3), To(CilOperation.BranchIfEqual, 8),
        At(CilOperation.LoadArgument, 0), Number(4), To(CilOperation.BranchIfEqual, 10),
        Number(0), Op(CilOperation.Return),
        Number(1), Op(CilOperation.Return),
        Number(2), Op(CilOperation.Return)).Body;

    [Fact]
    public void AnArmWithoutAStopIsKept() => Assert.Equal([8, 10], Targets(Tests));

    // The cut put the stop at 8 and moved what follows it by the two instructions of the stop.
    [Fact]
    public void AnArmThatLeadsToAStopIsNot() => Assert.Equal([12], Targets(Cutter.Cut(Tests, [8], [])));

    [Fact]
    public void TheMethodIsRequired() =>
        Assert.Throws<ArgumentNullException>(() => new UncutArmFinder(new WithheldArmFinder()).Find(null!, new ValueFlowGraph()));

    // The arms of a call that passes 5, so neither test's equal side runs.
    private static IEnumerable<int> Targets(CilMethodBody tested)
    {
        var body = Validated(Take, tested);
        var blocks = body.ControlFlow.Graph.Blocks;
        var targets = tested.Instructions.Select(static instruction => instruction.Operand).OfType<CilOperand.BranchTarget>()
            .Select(static target => target.Offset).ToHashSet();
        var method = new ValueFlowMethod(body, Summarizer().Summarize(body), [.. blocks.Select(block => !targets.Contains(block.StartOffset))]);
        var graph = Flow(body, null, [(ValueNodeKey.Parameter(Take, 0), ValueSet.Of(5))]);
        return new UncutArmFinder(new WithheldArmFinder()).Find(method, graph).Select(static arm => arm.Target);
    }
}
