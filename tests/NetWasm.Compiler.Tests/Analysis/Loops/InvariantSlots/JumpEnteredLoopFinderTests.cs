// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;
using Xunit;
using static NetWasm.Compiler.Tests.LoopInvariantSlotPlannerTests;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantSlots;

// The loop shape over in-memory instructions, offset = index.
public sealed class JumpEnteredLoopFinderTests
{
    private const CilOperation Jump = CilOperation.Branch;
    private const CilOperation If = CilOperation.BranchIfTrue;
    private const CilOperation Nop = CilOperation.Nop;

    private static string[] Find(int budget, params (CilOperation Operation, int Target)[] code) =>
        Find(budget, [.. code.Select(static (step, offset) => new CilInstruction(offset, offset + 1, step.Operation,
            step.Target < 0 ? new CilOperand.None() : new CilOperand.BranchTarget(step.Target)))]);

    private static string[] Find(int budget, ImmutableArray<CilInstruction> instructions)
    {
        var finder = new JumpEnteredLoopFinder();
        var loops = finder.Find(instructions, instructions.ToDictionary(i => i.Offset, i => i.Offset), budget);
        return [.. loops.Select(static loop =>
            $"{loop.Head} {loop.Condition} {loop.Back} [{string.Join(",", loop.Entries)}]{(loop.Nested ? " nested" : "")}")];
    }

    [Fact]
    public void FindsTheLoopACounterLoopCompilesTo() =>
        Assert.Equal([$"{Code.Head} {Code.Condition} {Code.Back} []"], Find(256, Flow(Code.Sum()).Graph.MethodBody.Instructions));

    [Fact]
    public void CodeWithoutAJumpHasNoLoop() => Assert.Empty(Find(256, (Nop, -1), (If, 0)));

    [Fact]
    public void ALoopBeyondTheBudgetIsLeft() => Assert.Empty(Find(0, (Jump, 2), (Nop, -1), (Nop, -1), (If, 1)));

    [Fact]
    public void ABranchBackNeedsTheJumpBeforeItsHead()
    {
        Assert.Empty(Find(256, (Jump, 1), (Nop, -1), (Nop, -1), (If, 2)));
        Assert.Empty(Find(256, (Jump, 1), (If, 0)));
    }

    [Fact]
    public void AForwardBranchIsNoBackEdge() => Assert.Empty(Find(256, (Jump, 1), (Nop, -1), (If, 4), (Nop, -1), (Nop, -1)));

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void TheJumpMustEnterTheLoopPastItsHead(int condition) =>
        Assert.Empty(Find(256, (Jump, condition), (Nop, -1), (Nop, -1), (If, 1), (Nop, -1)));

    [Fact]
    public void AnEntryPastTheConditionLeavesTheLoop() => Assert.Empty(Find(256, (If, 2), (Jump, 3), (Nop, -1), (Nop, -1), (If, 2)));

    [Fact]
    public void AnotherEntryIntoTheConditionIsRecorded() =>
        Assert.Equal(["2 3 4 [0]"], Find(256, (If, 3), (Jump, 3), (Nop, -1), (Nop, -1), (If, 2)));

    [Fact]
    public void ALoopHoldingALoopIsNested() =>
        Assert.Equal(["2 3 4 []", "1 6 7 [] nested"],
            Find(256, (Jump, 6), (Jump, 3), (Nop, -1), (Nop, -1), (If, 2), (Nop, -1), (Nop, -1), (If, 1)));
}
