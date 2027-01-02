// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.ExactArrayStores;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores.ExactArrayFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores;

// What an instruction does to what is known of the stack's slots: a duplicate copies the top one; any other leaves the
// slots below what it pops, or below the next stack's top when its effect is not known, and pushes what the reader reads.
public sealed class ExactSlotTransferTests
{
    private static readonly StackSlot Known = new(StringType);
    private readonly Pushes _pushes = new();
    private readonly ImmutableArray<CliTypeIdentity> _locals = [Of(StringType)];
    private readonly Dictionary<CliTypeIdentity, bool> _cache = [];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADuplicateCopiesTheTopSlot(bool isKnown)
    {
        var top = isKnown ? Known : default;
        List<StackSlot> slots = [Known, top];

        Transfer(CilOperation.Duplicate, slots, 3);

        Assert.Equal([Known, top, top], slots);
        Assert.Equal(0, _pushes.Asked);
    }

    // With nothing on the stack there is nothing to copy, so it is read like any instruction: it pops one and pushes two.
    [Fact]
    public void ADuplicateOfNothingIsReadLikeAnyInstruction()
    {
        List<StackSlot> slots = [];
        _pushes.Answer = Known;

        Transfer(CilOperation.Duplicate, slots, 2);

        Assert.Equal([default, Known], slots);
        Assert.Equal(1, _pushes.Asked);
    }

    [Fact]
    public void AnInstructionLeavesTheSlotsBelowWhatItPops()
    {
        List<StackSlot> slots = [Known, Known, default, Known];

        // A store of an element pops three and pushes none: four values become one.
        Transfer(CilOperation.StoreArrayElementReference, slots, 1);

        Assert.Equal([Known], slots);
    }

    // `o[0] = c ? a : b` leaves each arm's value on the stack over the branch to the store.
    [Theory]
    [InlineData(CilOperation.Branch, 3)]
    [InlineData(CilOperation.BranchIfEqual, 1)]
    public void ABranchLeavesWhatItDoesNotTake(CilOperation operation, int after)
    {
        List<StackSlot> slots = [Known, default, Known];

        Transfer(operation, slots, after);

        Assert.Equal(new[] { Known, default, Known }[..after], slots);
        Assert.Equal(0, _pushes.Asked);
    }

    [Fact]
    public void AnEffectThatDisagreesWithTheNextDepthIsReadAsUnknown()
    {
        List<StackSlot> slots = [Known, Known, default, Known];

        // Four values do not become three by popping three, so the instruction is read like a call.
        Transfer(CilOperation.StoreArrayElementReference, slots, 3);

        Assert.Equal([Known, Known, default], slots);
    }

    [Fact]
    public void AnInstructionWhoseEffectIsNotKnownLeavesTheSlotsBelowTheNextTop()
    {
        List<StackSlot> slots = [Known, default, Known];

        Transfer(CilOperation.Call, slots, 2);

        Assert.Equal([Known, default], slots);
    }

    [Fact]
    public void AnInstructionThatPopsMoreThanTheStackHoldsIsReadAsUnknown()
    {
        List<StackSlot> slots = [Known];

        // A binary operation pops two, but one is recorded: the one is dropped for the value pushed.
        Transfer(CilOperation.LoadArrayElement, slots, 1);

        Assert.Equal([default], slots);
    }

    [Fact]
    public void ThePushedSlotIsWhatTheReaderReads()
    {
        List<StackSlot> slots = [];
        _pushes.Answer = Known;
        var instruction = At(4, CilOperation.LoadLocal, new CilOperand.Index(0));

        new ExactSlotTransfer(_pushes).Transfer(instruction, slots, 1, _locals, Arguments, _cache);

        Assert.Equal([Known], slots);
        Assert.Same(instruction, _pushes.Instruction);
        Assert.Equal(_locals, _pushes.Locals);
        Assert.Same(_cache, _pushes.Cache);
        Assert.Same(Arguments, _pushes.Arguments);
    }

    // An element's type is that of the array under its index, which the load itself pops.
    [Fact]
    public void TheReaderSeesTheSlotsBeforeTheInstruction()
    {
        List<StackSlot> slots = [default, Known, default];
        _pushes.Answer = Known;

        Transfer(CilOperation.LoadArrayElementReference, slots, 2);

        Assert.Equal([default, Known, default], _pushes.Before);
        Assert.Equal([default, Known], slots);
    }

    [Fact]
    public void NothingLeftOnTheStackAsksNoOne()
    {
        List<StackSlot> slots = [Known];
        _pushes.Answer = Known;

        Transfer(CilOperation.Pop, slots, 0);

        Assert.Empty(slots);
        Assert.Equal(0, _pushes.Asked);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var transfer = new ExactSlotTransfer(_pushes);
        var instruction = At(0, CilOperation.Nop);
        List<StackSlot> slots = [];

        Assert.Throws<ArgumentNullException>(() => new ExactSlotTransfer(null!));
        Assert.Throws<ArgumentNullException>(() => transfer.Transfer(null!, slots, 0, _locals, Arguments, _cache));
        Assert.Throws<ArgumentNullException>(() => transfer.Transfer(instruction, null!, 0, _locals, Arguments, _cache));
        Assert.Throws<ArgumentNullException>(() => transfer.Transfer(instruction, slots, 0, _locals, null!, _cache));
        Assert.Throws<ArgumentNullException>(() => transfer.Transfer(instruction, slots, 0, _locals, Arguments, null!));
    }

    private static readonly Func<int, CliTypeIdentity> Arguments = static _ => Of(ObjectType);

    private void Transfer(CilOperation operation, List<StackSlot> slots, int after) =>
        new ExactSlotTransfer(_pushes).Transfer(At(0, operation), slots, after, _locals, Arguments, _cache);

    private sealed class Pushes : IPushedSlotReader
    {
        public StackSlot Answer { get; set; }

        public int Asked { get; private set; }

        public CilInstruction? Instruction { get; private set; }

        public StackSlot[] Before { get; private set; } = [];

        public ImmutableArray<CliTypeIdentity> Locals { get; private set; }

        public Func<int, CliTypeIdentity>? Arguments { get; private set; }

        public Dictionary<CliTypeIdentity, bool>? Cache { get; private set; }

        public StackSlot Read(
            CilInstruction instruction,
            IReadOnlyList<StackSlot> before,
            ImmutableArray<CliTypeIdentity> localSignatureTypes,
            Func<int, CliTypeIdentity> argumentType,
            Dictionary<CliTypeIdentity, bool> soleElements)
        {
            Asked++;
            Instruction = instruction;
            Before = [.. before];
            Locals = localSignatureTypes;
            Arguments = argumentType;
            Cache = soleElements;
            return Answer;
        }
    }
}
