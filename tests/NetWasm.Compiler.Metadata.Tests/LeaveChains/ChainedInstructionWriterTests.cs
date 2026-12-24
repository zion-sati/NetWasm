// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.LeaveChains;
using static NetWasm.Compiler.Metadata.Tests.LeaveChains.LeaveChainFixtures;

namespace NetWasm.Compiler.Metadata.Tests.LeaveChains;

public sealed class ChainedInstructionWriterTests
{
    private readonly ChainedInstructionWriter _writer = new();

    [Fact]
    public void WritesTheAddedLeaveAmongTheInstructionsAndPointsTheLeavesAtIt()
    {
        var written = _writer.Write(Nested, NestedPlan(), NestedPlacement());

        Assert.Equal(
            [CilOperation.Nop, CilOperation.Leave, CilOperation.Pop, CilOperation.Leave, CilOperation.Leave,
                CilOperation.EndFinally, CilOperation.Return],
            written.Select(instruction => instruction.Operation));
        Assert.Equal([0, 1, 2, 3, 4, 5, 6], written.Select(instruction => instruction.Offset));
        Assert.Equal([1, 2, 3, 4, 5, 6, 7], written.Select(instruction => instruction.NextOffset));
        Assert.Equal(4, Target(written[1]));
        Assert.Equal(4, Target(written[3]));
        Assert.Equal(6, Target(written[4]));
        // An original instruction reports where it came from; the added leave, the first leave that passes through it.
        Assert.Equal([0, 1, 2, 3, 1, 4, 5], written.Select(instruction => instruction.SourceOffset));
    }

    [Fact]
    public void ALeaveAddedAtAnInnerScopeHopsToTheNextOneOutAndBranchesFollowTheNewOffsets()
    {
        // 0 nop, 1 branch to 8, 2 leave to 9 from the scopes (2,6) (1,7) (0,8), 3..8 nop, 9 ret
        ImmutableArray<CilInstruction> instructions =
        [
            At(0, CilOperation.Nop),
            At(1, CilOperation.Branch, 8),
            At(2, CilOperation.Leave, 9),
            .. Enumerable.Range(3, 6).Select(offset => At(offset, CilOperation.Nop)),
            At(9, CilOperation.Return),
        ];
        var plan = new ChainPlan(
            new ExceptionScopes([new(0, 8), new(1, 7), new(2, 6)], [-1, 0, 1], [0, 1, 2]),
            new ChainHops(
                [new ChainStep(1, 9), new ChainStep(0, 9)],
                new Dictionary<ChainStep, int> { [new ChainStep(1, 9)] = 2, [new ChainStep(0, 9)] = 2 },
                new Dictionary<int, ChainStep> { [2] = new ChainStep(1, 9) }));
        var placement = new LeavePlacement(
            new Dictionary<int, ChainStep[]> { [7] = [new ChainStep(1, 9)], [8] = [new ChainStep(0, 9)] },
            new Dictionary<int, int>
            {
                [0] = 0,
                [1] = 1,
                [2] = 2,
                [3] = 3,
                [4] = 4,
                [5] = 5,
                [6] = 6,
                [7] = 8,
                [8] = 10,
                [9] = 11,
                [10] = 12,
            },
            new Dictionary<ChainStep, int> { [new ChainStep(1, 9)] = 7, [new ChainStep(0, 9)] = 9 },
            new Dictionary<int, int> { [7] = 7, [8] = 9 },
            12);

        var written = _writer.Write(instructions, plan, placement);

        Assert.Equal(12, written.Length);
        Assert.Equal(10, Target(written[1]));
        Assert.Equal(7, Target(written[2]));
        Assert.Equal(CilOperation.Leave, written[7].Operation);
        Assert.Equal(9, Target(written[7]));
        Assert.Equal(CilOperation.Leave, written[9].Operation);
        Assert.Equal(11, Target(written[9]));
        Assert.Equal(CilOperation.Return, written[11].Operation);
        Assert.Equal([2, 2], [written[7].SourceOffset, written[9].SourceOffset]);
    }

    [Fact]
    public void ALeaveWhoseNextScopeHoldsTheTargetGoesStraightThere()
    {
        var instructions = Body(10);
        var plan = new ChainPlan(
            new ExceptionScopes([new(0, 10), new(1, 7)], [-1, 0], [0, 1]),
            new ChainHops(
                [new ChainStep(1, 9)],
                new Dictionary<ChainStep, int> { [new ChainStep(1, 9)] = 2 },
                new Dictionary<int, ChainStep> { [2] = new ChainStep(1, 9) }));
        var placement = new LeavePlacement(
            new Dictionary<int, ChainStep[]> { [7] = [new ChainStep(1, 9)] },
            Starts(7, 1),
            new Dictionary<ChainStep, int> { [new ChainStep(1, 9)] = 7 },
            new Dictionary<int, int> { [7] = 7 },
            11);

        var written = _writer.Write(instructions, plan, placement);

        Assert.Equal(10, Target(written[7]));
    }

    [Fact]
    public void ALeaveWhoseNextScopeHasNoAddedLeaveGoesStraightToTheTarget()
    {
        var instructions = Body(10);
        var plan = new ChainPlan(
            new ExceptionScopes([new(0, 8), new(1, 7)], [-1, 0], [0, 1]),
            new ChainHops(
                [new ChainStep(1, 9)],
                new Dictionary<ChainStep, int> { [new ChainStep(1, 9)] = 2 },
                new Dictionary<int, ChainStep> { [2] = new ChainStep(1, 9) }));
        var placement = new LeavePlacement(
            new Dictionary<int, ChainStep[]> { [7] = [new ChainStep(1, 9)] },
            Starts(7, 1),
            new Dictionary<ChainStep, int> { [new ChainStep(1, 9)] = 7 },
            new Dictionary<int, int> { [7] = 7 },
            11);

        var written = _writer.Write(instructions, plan, placement);

        Assert.Equal(10, Target(written[7]));
    }

    [Fact]
    public void ALeaveAddedAtTheEndOfTheMethodComesLast()
    {
        ImmutableArray<CilInstruction> instructions = [At(0, CilOperation.Nop), At(1, CilOperation.Nop), At(2, CilOperation.Leave, 0)];
        var plan = new ChainPlan(
            new ExceptionScopes([new(0, 3)], [-1], [0]),
            new ChainHops(
                [new ChainStep(0, 0)],
                new Dictionary<ChainStep, int> { [new ChainStep(0, 0)] = 2 },
                new Dictionary<int, ChainStep> { [2] = new ChainStep(0, 0) }));
        var placement = new LeavePlacement(
            new Dictionary<int, ChainStep[]> { [3] = [new ChainStep(0, 0)] },
            new Dictionary<int, int> { [0] = 0, [1] = 1, [2] = 2, [3] = 4 },
            new Dictionary<ChainStep, int> { [new ChainStep(0, 0)] = 3 },
            new Dictionary<int, int> { [3] = 3 },
            4);

        var written = _writer.Write(instructions, plan, placement);

        Assert.Equal(4, written.Length);
        Assert.Equal(3, Target(written[2]));
        Assert.Equal(CilOperation.Leave, written[3].Operation);
        Assert.Equal(0, Target(written[3]));
        Assert.Equal(2, written[3].SourceOffset);
    }

    // Nops from 0, a leave at 2, and a return at the end.
    private static ImmutableArray<CilInstruction> Body(int length) =>
    [
        At(0, CilOperation.Nop),
        At(1, CilOperation.Nop),
        At(2, CilOperation.Leave, length - 1),
        .. Enumerable.Range(3, length - 4).Select(offset => At(offset, CilOperation.Nop)),
        At(length - 1, CilOperation.Return),
    ];

    // Offsets below the added leave stay, the others move down by the leaves added before them.
    private static Dictionary<int, int> Starts(int addedAt, int added)
    {
        var starts = new Dictionary<int, int>();
        for (var offset = 0; offset <= 10; offset++) starts[offset] = offset < addedAt ? offset : offset + added;
        return starts;
    }
}
