// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// What each instruction does to the slots that hold a constant or a fresh array, and to the locals that hold one.
public sealed class FreshArrayInstructionTrackerTests
{
    private static readonly FreshArrayFact Array = new(null, 3);
    private static readonly IReadOnlySet<int> None = new HashSet<int>();
    private readonly FreshArrayInstructionTracker _tracker = new();

    private static CilInstruction Instruction(CilOperation operation, CilOperand? operand = null) =>
        new(0, 1, operation, operand ?? new CilOperand.None());

    [Fact]
    public void AConstantIsPushedWithItsValue()
    {
        List<FreshArrayFact> slots = [];

        Assert.True(_tracker.Track(Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(7)), slots, [], None));

        Assert.Equal([new FreshArrayFact(7, null)], slots);
    }

    [Fact]
    public void ALoadInt32WithNoConstantPushesAValueOfNoFacts()
    {
        List<FreshArrayFact> slots = [];

        Assert.True(_tracker.Track(Instruction(CilOperation.LoadInt32), slots, [], None));

        Assert.Equal([FreshArrayFact.Unknown], slots);
    }

    [Fact]
    public void ANewArrayTakesItsLengthFromTheConstantItIsGiven()
    {
        List<FreshArrayFact> slots = [FreshArrayFact.Unknown, new(4, null)];

        Assert.True(_tracker.Track(Instruction(CilOperation.NewArray), slots, [], None));

        Assert.Equal([FreshArrayFact.Unknown, new FreshArrayFact(null, 4)], slots);
    }

    [Fact]
    public void ANewArrayOfALengthThatIsNotAConstantHasNoLength()
    {
        List<FreshArrayFact> slots = [FreshArrayFact.Unknown];

        Assert.True(_tracker.Track(Instruction(CilOperation.NewArray), slots, [], None));

        Assert.Equal([new FreshArrayFact(null, null)], slots);
    }

    [Fact]
    public void ADuplicateCopiesTheTop()
    {
        List<FreshArrayFact> slots = [Array];

        Assert.True(_tracker.Track(Instruction(CilOperation.Duplicate), slots, [], None));

        Assert.Equal([Array, Array], slots);
    }

    [Fact]
    public void ALocalHoldingAFreshArrayLoadsAsThatArray()
    {
        List<FreshArrayFact> slots = [];

        Assert.True(_tracker.Track(Instruction(CilOperation.LoadLocal, new CilOperand.Index(2)), slots, new() { [2] = 5 }, None));

        Assert.Equal([new FreshArrayFact(null, 5)], slots);
    }

    [Fact]
    public void ALocalHoldingNothingKnownLoadsAsUnknown()
    {
        List<FreshArrayFact> slots = [];

        Assert.True(_tracker.Track(Instruction(CilOperation.LoadLocal, new CilOperand.Index(2)), slots, new() { [1] = 5 }, None));

        Assert.Equal([FreshArrayFact.Unknown], slots);
    }

    [Fact]
    public void AFreshArrayStoredToALocalIsHeldThere()
    {
        List<FreshArrayFact> slots = [FreshArrayFact.Unknown, Array];
        Dictionary<int, int> locals = [];

        Assert.True(_tracker.Track(Instruction(CilOperation.StoreLocal, new CilOperand.Index(1)), slots, locals, None));

        Assert.Equal([FreshArrayFact.Unknown], slots);
        Assert.Equal(new Dictionary<int, int> { [1] = 3 }, locals);
    }

    [Fact]
    public void AValueThatIsNotAFreshArrayStoredToALocalMakesItForgotten()
    {
        List<FreshArrayFact> slots = [new(7, null)];
        Dictionary<int, int> locals = new() { [1] = 3 };

        Assert.True(_tracker.Track(Instruction(CilOperation.StoreLocal, new CilOperand.Index(1)), slots, locals, None));

        Assert.Empty(slots);
        Assert.Empty(locals);
    }

    [Fact]
    public void AFreshArrayStoredToALocalWhoseAddressIsTakenIsNotHeld()
    {
        List<FreshArrayFact> slots = [Array];
        Dictionary<int, int> locals = new() { [1] = 9 };

        Assert.True(_tracker.Track(Instruction(CilOperation.StoreLocal, new CilOperand.Index(1)), slots, locals, new HashSet<int> { 1 }));

        Assert.Empty(locals);
    }

    [Fact]
    public void AnInstructionOfKnownEffectPopsAndPushesValuesOfNoFacts()
    {
        List<FreshArrayFact> slots = [Array, new(1, null), new(2, null)];

        Assert.True(_tracker.Track(Instruction(CilOperation.Add), slots, [], None));

        Assert.Equal([Array, FreshArrayFact.Unknown], slots);
    }

    [Fact]
    public void AnInstructionOfUnknownEffectChangesNothingAndSaysSo()
    {
        List<FreshArrayFact> slots = [Array, new(1, null)];

        Assert.False(_tracker.Track(Instruction(CilOperation.Call), slots, [], None));

        Assert.Equal([Array, new FreshArrayFact(1, null)], slots);
    }
}
