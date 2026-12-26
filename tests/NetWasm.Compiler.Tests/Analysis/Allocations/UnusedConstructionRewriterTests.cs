// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations;

using static UnusedAllocationFixtures;

// An object that is only popped leaves the arguments of its constructor to be popped, over a fake of which pushes are.
public sealed class UnusedConstructionRewriterTests
{
    private readonly Drops _drops = new();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ConstructorRejectsMissingDependency(int missing) =>
        Assert.Throws<ArgumentNullException>(() => new UnusedConstructionRewriter(
            missing == 0 ? null! : _drops, missing == 1 ? null! : new NonFallthroughEntryFinder()));

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));

    [Fact]
    public void ABodyThatMakesNoObjectAsksNothing()
    {
        var body = Body(I(CilOperation.LoadNull), I(CilOperation.Pop), I(CilOperation.Return));

        Assert.Same(body, Rewriter().Rewrite(body));
        Assert.Empty(_drops.Asked);
    }

    // Three arguments: two pops in place of the construction, and the pop that was there. A branch around them still
    // reaches its instruction, and the objects in use and those the shorter rewrite drops stay.
    [Fact]
    public void AnObjectOfThreeArgumentsLeavesThreePops()
    {
        _drops.Taken[4] = 3;
        _drops.Taken[6] = 2;
        var body = Body(I(CilOperation.BranchIfTrue, new CilOperand.BranchTarget(9)), I(CilOperation.LoadNull), I(CilOperation.LoadNull),
            I(CilOperation.LoadNull), I(CilOperation.NewObject), I(CilOperation.Pop), I(CilOperation.NewObject), I(CilOperation.Pop),
            I(CilOperation.NewObject), I(CilOperation.Return));

        var result = Rewriter().Rewrite(body);

        Assert.Equal(
            [
                CilOperation.BranchIfTrue, CilOperation.LoadNull, CilOperation.LoadNull, CilOperation.LoadNull, CilOperation.Pop, CilOperation.Pop,
                CilOperation.Pop, CilOperation.NewObject, CilOperation.Pop, CilOperation.NewObject, CilOperation.Return,
            ],
            result.Instructions.Select(static instruction => instruction.Operation));
        Assert.Equal(new CilOperand.BranchTarget(10), result.Instructions[0].Operand);
        Assert.Equal([4, 6, 8], _drops.Asked);
        Assert.Equal([9], _drops.Entries);
    }

    [Fact]
    public void ObjectsInUseLeaveTheBody()
    {
        var body = Body(I(CilOperation.NewObject), I(CilOperation.Return));

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    private UnusedConstructionRewriter Rewriter() => new(_drops, new NonFallthroughEntryFinder());

    private sealed class Drops : IDroppedPushFinder
    {
        public Dictionary<int, int> Taken { get; } = [];

        public List<int> Asked { get; } = [];

        public IReadOnlySet<int> Entries { get; private set; } = new HashSet<int>();

        public DroppedPush? Find(IReadOnlyList<CilInstruction> instructions, IReadOnlySet<int> entries, int index)
        {
            Asked.Add(index);
            Entries = entries;
            return Taken.TryGetValue(index, out var taken) ? new(index + 1, taken) : null;
        }
    }
}
