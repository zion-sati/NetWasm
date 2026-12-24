// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.ExactArrayStores;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores.ExactArrayFixtures;

namespace NetWasm.Compiler.ControlFlow.Tests.ExactArrayStores;

// What an instruction does to which stack slots hold an array of exact elements: a duplicate copies the top one; any
// other leaves the slots below what it pops, or below the next stack's top when its effect is not known, and pushes the
// slot its push proves.
public sealed class ExactSlotTransferTests
{
    private readonly Pushes _pushes = new();
    private readonly ImmutableArray<CliTypeIdentity> _locals = [Of(StringType)];
    private readonly Dictionary<CliTypeIdentity, bool> _cache = [];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADuplicateCopiesTheTopSlot(bool top)
    {
        List<bool> exact = [true, top];

        Transfer(CilOperation.Duplicate, exact, 3);

        Assert.Equal([true, top, top], exact);
        Assert.Equal(0, _pushes.Asked);
    }

    // With nothing on the stack there is nothing to copy, so it is read like any instruction: it pops one and pushes two.
    [Fact]
    public void ADuplicateOfNothingIsReadLikeAnyInstruction()
    {
        List<bool> exact = [];
        _pushes.Answer = true;

        Transfer(CilOperation.Duplicate, exact, 2);

        Assert.Equal([false, true], exact);
        Assert.Equal(1, _pushes.Asked);
    }

    [Fact]
    public void AnInstructionLeavesTheSlotsBelowWhatItPops()
    {
        List<bool> exact = [true, true, false, true];

        // A store of an element pops three and pushes none: four values become one.
        Transfer(CilOperation.StoreArrayElementReference, exact, 1);

        Assert.Equal([true], exact);
    }

    [Fact]
    public void AnEffectThatDisagreesWithTheNextDepthIsReadAsUnknown()
    {
        List<bool> exact = [true, true, false, true];

        // Four values do not become three by popping three, so the instruction is read like a call.
        Transfer(CilOperation.StoreArrayElementReference, exact, 3);

        Assert.Equal([true, true, false], exact);
    }

    [Fact]
    public void AnInstructionWhoseEffectIsNotKnownLeavesTheSlotsBelowTheNextTop()
    {
        List<bool> exact = [true, false, true];

        Transfer(CilOperation.Call, exact, 2);

        Assert.Equal([true, false], exact);
    }

    [Fact]
    public void AnInstructionThatPopsMoreThanTheStackHoldsIsReadAsUnknown()
    {
        List<bool> exact = [true];

        // A binary operation pops two, but one is recorded: the one is dropped for the value pushed.
        Transfer(CilOperation.LoadArrayElement, exact, 1);

        Assert.Equal([false], exact);
    }

    [Fact]
    public void ThePushedSlotIsExactWhenThePushProverProvesIt()
    {
        List<bool> exact = [];
        _pushes.Answer = true;
        var instruction = At(4, CilOperation.LoadLocal, new CilOperand.Index(0));

        new ExactSlotTransfer(_pushes).Transfer(instruction, exact, 1, _locals, Arguments, _cache);

        Assert.Equal([true], exact);
        Assert.Same(instruction, _pushes.Instruction);
        Assert.Equal(_locals, _pushes.Locals);
        Assert.Same(_cache, _pushes.Cache);
        Assert.Same(Arguments, _pushes.Arguments);
    }

    [Fact]
    public void NothingLeftOnTheStackAsksNoOne()
    {
        List<bool> exact = [true];
        _pushes.Answer = true;

        Transfer(CilOperation.Pop, exact, 0);

        Assert.Empty(exact);
        Assert.Equal(0, _pushes.Asked);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var transfer = new ExactSlotTransfer(_pushes);
        var instruction = At(0, CilOperation.Nop);
        List<bool> exact = [];

        Assert.Throws<ArgumentNullException>(() => new ExactSlotTransfer(null!));
        Assert.Throws<ArgumentNullException>(() => transfer.Transfer(null!, exact, 0, _locals, Arguments, _cache));
        Assert.Throws<ArgumentNullException>(() => transfer.Transfer(instruction, null!, 0, _locals, Arguments, _cache));
        Assert.Throws<ArgumentNullException>(() => transfer.Transfer(instruction, exact, 0, _locals, null!, _cache));
        Assert.Throws<ArgumentNullException>(() => transfer.Transfer(instruction, exact, 0, _locals, Arguments, null!));
    }

    private static readonly Func<int, CliTypeIdentity> Arguments = static _ => Of(ObjectType);

    private void Transfer(CilOperation operation, List<bool> exact, int after) =>
        new ExactSlotTransfer(_pushes).Transfer(At(0, operation), exact, after, _locals, Arguments, _cache);

    private sealed class Pushes : IExactArrayPushProver
    {
        public bool Answer { get; set; }

        public int Asked { get; private set; }

        public CilInstruction? Instruction { get; private set; }

        public ImmutableArray<CliTypeIdentity> Locals { get; private set; }

        public Func<int, CliTypeIdentity>? Arguments { get; private set; }

        public Dictionary<CliTypeIdentity, bool>? Cache { get; private set; }

        public bool Prove(
            CilInstruction instruction,
            ImmutableArray<CliTypeIdentity> localSignatureTypes,
            Func<int, CliTypeIdentity> argumentType,
            Dictionary<CliTypeIdentity, bool> sealedClasses)
        {
            Asked++;
            Instruction = instruction;
            Locals = localSignatureTypes;
            Arguments = argumentType;
            Cache = sealedClasses;
            return Answer;
        }
    }
}
