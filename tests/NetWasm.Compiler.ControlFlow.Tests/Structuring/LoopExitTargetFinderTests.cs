// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

public sealed class LoopExitTargetFinderTests
{
    // try { do { } while (a && b); 2: ... } catch { 3: } 4: with the loop's blocks 0 and 1. Both tests leave it for 2;
    // the catch leaves the try, which holds the whole loop.
    [Fact]
    public void ACatchOfTheProtectedBlockTheLoopStartsIsNoExit()
    {
        var graph = Graph(
            [new(CilExceptionRegionKind.Catch, 0, 3, 3, 1, TypeKey, null)],
            [I(0, CilOperation.BranchIfFalse, new CilOperand.BranchTarget(2)),
             I(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(0)),
             I(2, CilOperation.Leave, new CilOperand.BranchTarget(4)),
             I(3, CilOperation.Leave, new CilOperand.BranchTarget(4)),
             I(4, CilOperation.Return)],
            [0, 1, 2, 3, 4]);

        Assert.Equal([2], new LoopExitTargetFinder(new CatchContinuationFinder()).Find(graph, [0, 1]));
    }

    // do { try { } catch { leave 4 or, for a finally, end } 2: } while (a): the loop enters the try at its start, so the
    // catch's way on is one of its exits, and a finally has none.
    [Theory]
    [InlineData(CilExceptionRegionKind.Catch, 4)]
    [InlineData(CilExceptionRegionKind.Finally, 3)]
    public void ACatchOfAProtectedBlockInTheLoopIsAnExit(CilExceptionRegionKind kind, int first)
    {
        var graph = Graph(
            [new(kind, 0, 1, 1, 1, kind == CilExceptionRegionKind.Catch ? TypeKey : null, null)],
            [I(0, CilOperation.Leave, new CilOperand.BranchTarget(2)),
             kind == CilExceptionRegionKind.Catch
                ? I(1, CilOperation.Leave, new CilOperand.BranchTarget(4))
                : I(1, CilOperation.EndFinally),
             I(2, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(0)),
             I(3, CilOperation.Return),
             I(4, CilOperation.Return)],
            [0, 1, 2, 3, 4]);

        Assert.Equal(first == 4 ? [3, 4] : [3], new LoopExitTargetFinder(new CatchContinuationFinder()).Find(graph, [0, 2]).Order());
    }

    [Fact]
    public void RejectsAMissingFinder() =>
        Assert.Throws<ArgumentNullException>(() => new LoopExitTargetFinder(null!));

    private static ControlFlowGraph Graph(
        ImmutableArray<CilExceptionRegion> regions,
        ImmutableArray<CilInstruction> instructions,
        ImmutableHashSet<int> reachable)
    {
        var blocks = instructions.Select(instruction =>
            new BasicBlock(instruction.Offset, instruction.Offset, [instruction])).ToImmutableArray();
        var successors = blocks.ToImmutableDictionary(
            block => block.Index,
            block => block.Terminator.Operand is CilOperand.BranchTarget target
                ? block.Terminator.Operation is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse
                    ? [target.Offset, block.Index + 1]
                    : ImmutableArray.Create(target.Offset)
                : []);
        var predecessors = blocks.ToImmutableDictionary(
            block => block.Index,
            block => successors.Where(pair => pair.Value.Contains(block.Index))
                .Select(pair => pair.Key).ToImmutableArray());
        return new ControlFlowGraph(
            Body(CliValueKind.Void, 0, [], [.. instructions]) with { ExceptionRegions = regions },
            blocks, successors, predecessors,
            ImmutableDictionary<int, ImmutableArray<int>>.Empty,
            ImmutableDictionary<int, ImmutableArray<int>>.Empty,
            reachable);
    }
}
