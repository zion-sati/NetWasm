// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Arrays;

namespace NetWasm.Compiler.Tests;

// The slots are brought to the depth of the entry stack: after an instruction of unknown effect, the entry stack's all but
// its top lay below the instruction's operands and are kept; otherwise a depth that differs forgets them all.
public sealed class FreshArrayStackReconcilerTests
{
    private static readonly FreshArrayFact Array = new(null, 3);
    private static readonly FreshArrayFact Constant = new(7, null);
    private readonly FreshArrayStackReconciler _reconciler = new();

    [Fact]
    public void KeepsSlotsOfTheDepthOfTheEntryStack()
    {
        List<FreshArrayFact> slots = [Array, Constant];

        _reconciler.Reconcile(slots, 2, afterUnknownEffect: false);

        Assert.Equal([Array, Constant], slots);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void ForgetsTheSlotsOfAnotherDepth(int depth)
    {
        List<FreshArrayFact> slots = [Array, Constant];

        _reconciler.Reconcile(slots, depth, afterUnknownEffect: false);

        Assert.Equal(Enumerable.Repeat(FreshArrayFact.Unknown, depth), slots);
    }

    // The instruction pushed one value, which is not known here: the slots below it are kept.
    [Fact]
    public void KeepsWhatLayBelowTheOperandsOfAnInstructionOfUnknownEffect()
    {
        List<FreshArrayFact> slots = [Array, Constant, Array];

        _reconciler.Reconcile(slots, 2, afterUnknownEffect: true);

        Assert.Equal([Array, FreshArrayFact.Unknown], slots);
    }

    [Fact]
    public void KeepsNothingWhereTheInstructionLeftTheStackEmpty()
    {
        List<FreshArrayFact> slots = [Array, Constant];

        _reconciler.Reconcile(slots, 0, afterUnknownEffect: true);

        Assert.Empty(slots);
    }

    [Fact]
    public void ReplacesTheTopWhereTheInstructionPushedInPlaceOfAnOperand()
    {
        List<FreshArrayFact> slots = [Array];

        _reconciler.Reconcile(slots, 1, afterUnknownEffect: true);

        Assert.Equal([FreshArrayFact.Unknown], slots);
    }
}
