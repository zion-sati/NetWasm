// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations;

using static UnusedAllocationFixtures;

// A push that the next instruction pops disappears, over a fake of which instructions can be dropped.
public sealed class UnusedPushRewriterTests
{
    private readonly Dropped _dropped = new();

    [Fact]
    public void ConstructorRejectsMissingFinder() => Assert.Throws<ArgumentNullException>(() => new UnusedPushRewriter(null!));

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite([], null!));
    }

    // A push of nothing but a value is dropped with its pop.
    [Fact]
    public void ADroppedPushAndItsPopBothGo()
    {
        _dropped.Answers[CilOperation.LoadInt32] = 0;
        var instructions = Numbered(CilOperation.LoadInt32, CilOperation.Pop, CilOperation.Return);

        Assert.True(Rewriter().Rewrite(instructions, new HashSet<int>()));
        Assert.Equal([CilOperation.Nop, CilOperation.Nop, CilOperation.Return], instructions.Select(static instruction => instruction.Operation));
    }

    // A push that consumed one value leaves a pop of it, and its own pop goes.
    [Fact]
    public void APushThatConsumedOneValueBecomesAPop()
    {
        _dropped.Answers[CilOperation.NewObject] = 1;
        var instructions = Numbered(CilOperation.NewObject, CilOperation.Pop, CilOperation.Return);

        Assert.True(Rewriter().Rewrite(instructions, new HashSet<int>()));
        Assert.Equal([CilOperation.Pop, CilOperation.Nop, CilOperation.Return], instructions.Select(static instruction => instruction.Operation));
        Assert.IsType<CilOperand.None>(instructions[0].Operand);
    }

    // With two values consumed one pop is not enough: the push becomes a pop and the pop stays for the second.
    [Fact]
    public void APushThatConsumedTwoValuesKeepsItsPop()
    {
        _dropped.Answers[CilOperation.NewObject] = 2;
        var instructions = Numbered(CilOperation.NewObject, CilOperation.Pop, CilOperation.Return);

        Assert.True(Rewriter().Rewrite(instructions, new HashSet<int>()));
        Assert.Equal([CilOperation.Pop, CilOperation.Pop, CilOperation.Return], instructions.Select(static instruction => instruction.Operation));
    }

    [Fact]
    public void NopsBetweenThePushAndThePopAreSkipped()
    {
        _dropped.Answers[CilOperation.LoadInt32] = 0;
        var instructions = Numbered(CilOperation.LoadInt32, CilOperation.Nop, CilOperation.Pop, CilOperation.Return);

        Assert.True(Rewriter().Rewrite(instructions, new HashSet<int>()));
        Assert.Equal([CilOperation.Nop, CilOperation.Nop, CilOperation.Nop, CilOperation.Return], instructions.Select(static instruction => instruction.Operation));
    }

    // Control entering at the pop, or at a nop before it, means the push may not be what it pops.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void ControlEnteringBetweenThePushAndThePopKeepsBoth(int entry)
    {
        _dropped.Answers[CilOperation.LoadInt32] = 0;
        var instructions = Numbered(CilOperation.LoadInt32, CilOperation.Nop, CilOperation.Pop, CilOperation.Return);

        Assert.False(Rewriter().Rewrite(instructions, new HashSet<int> { entry }));
        Assert.Equal([CilOperation.LoadInt32, CilOperation.Nop, CilOperation.Pop, CilOperation.Return], instructions.Select(static instruction => instruction.Operation));
    }

    [Fact]
    public void AnInstructionWithAnEffectOfItsOwnStays()
    {
        var instructions = Numbered(CilOperation.Call, CilOperation.Pop, CilOperation.Return);

        Assert.False(Rewriter().Rewrite(instructions, new HashSet<int>()));
    }

    [Fact]
    public void ADroppablePushNotFollowedByAPopStays()
    {
        _dropped.Answers[CilOperation.LoadInt32] = 0;
        var instructions = Numbered(CilOperation.LoadInt32, CilOperation.Return);

        Assert.False(Rewriter().Rewrite(instructions, new HashSet<int>()));
    }

    [Fact]
    public void ALastInstructionHasNoPopAfterIt()
    {
        _dropped.Answers[CilOperation.LoadInt32] = 0;

        Assert.False(Rewriter().Rewrite(Numbered(CilOperation.LoadInt32), new HashSet<int>()));
        Assert.False(Rewriter().Rewrite(Numbered(CilOperation.LoadInt32, CilOperation.Nop), new HashSet<int>()));
    }

    [Fact]
    public void ANopIsNeverTheValueDropped()
    {
        _dropped.Answers[CilOperation.Nop] = 0;

        Assert.False(Rewriter().Rewrite(Numbered(CilOperation.Nop, CilOperation.Pop), new HashSet<int>()));
        Assert.Empty(_dropped.Asked);
    }

    // Two instructions cannot pop three values.
    [Fact]
    public void APushThatConsumedMoreValuesStays()
    {
        _dropped.Answers[CilOperation.NewObject] = 3;

        Assert.False(Rewriter().Rewrite(Numbered(CilOperation.NewObject, CilOperation.Pop, CilOperation.Return), new HashSet<int>()));
    }

    private UnusedPushRewriter Rewriter() => new(new DroppedPushFinder(_dropped));

    // Instructions at offsets 0, 1, 2.
    private static CilInstruction[] Numbered(params CilOperation[] operations) =>
        [.. operations.Select(static (operation, index) => new CilInstruction(index, index + 1, operation, new CilOperand.None()))];

    private sealed class Dropped : IDroppedValueClassifier
    {
        public Dictionary<CilOperation, int> Answers { get; } = [];

        public List<CilOperation> Asked { get; } = [];

        public int? Classify(CilInstruction instruction)
        {
            Asked.Add(instruction.Operation);
            return Answers.TryGetValue(instruction.Operation, out var drops) ? drops : null;
        }
    }
}
