// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

// A field read, a field's address or an array's length through an object reference the proof finds non-null at its
// offset has no effect, and so has a field read from a value; a read the proof does not cover, one through a managed
// pointer, one a volatile or unaligned prefix in its block marks, and every other instruction take the inner effect.
public sealed class NonThrowingReadEffectClassifierTests
{
    private static readonly CilOperand Field = new CilOperand.Entity(new EntityKey(new AssemblyIdentity("ReadFixture"), 0x04000001));

    public static TheoryData<CilOperation> Reads() =>
        [CilOperation.LoadField, CilOperation.LoadFieldAddress, CilOperation.LoadArrayLength];

    [Theory]
    [MemberData(nameof(Reads))]
    public void ProvenReadThroughAReferenceHasNoEffect(CilOperation read)
    {
        var inner = new Observable();

        Assert.Equal(InstructionEffect.None, Classify(inner, [read], [CliValueKind.ManagedReference], proven: [0], index: 0));
        Assert.Empty(inner.Asked);
    }

    [Theory]
    [MemberData(nameof(Reads))]
    public void UnprovenReadThroughAReferenceTakesTheInnerEffect(CilOperation read)
    {
        var inner = new Observable();

        Assert.Equal(InstructionEffect.Observable, Classify(inner, [read], [CliValueKind.ManagedReference], proven: [], index: 0));
        Assert.Equal([0], inner.Asked);
    }

    [Theory]
    [MemberData(nameof(Reads))]
    public void ReadThroughAManagedPointerTakesTheInnerEffectEvenWhereProven(CilOperation read)
    {
        var inner = new Observable();

        Assert.Equal(InstructionEffect.Observable, Classify(inner, [read], [CliValueKind.ManagedAddress], proven: [0], index: 0));
        Assert.Equal([0], inner.Asked);
    }

    [Fact]
    public void FieldReadFromAValueHasNoEffect()
    {
        var inner = new Observable();

        Assert.Equal(InstructionEffect.None, Classify(inner, [CilOperation.LoadField], [CliValueKind.ValueType], proven: [], index: 0));
        Assert.Empty(inner.Asked);
    }

    [Theory]
    [InlineData(CilOperation.LoadFieldAddress)]
    [InlineData(CilOperation.LoadArrayLength)]
    public void OtherReadsOfAValueTakeTheInnerEffect(CilOperation read)
    {
        var inner = new Observable();

        Assert.Equal(InstructionEffect.Observable, Classify(inner, [read], [CliValueKind.ValueType], proven: [0], index: 0));
        Assert.Equal([0], inner.Asked);
    }

    [Theory]
    [InlineData(CilOperation.Volatile)]
    [InlineData(CilOperation.Unaligned)]
    public void PrefixedReadInItsBlockTakesTheInnerEffect(CilOperation prefix)
    {
        var inner = new Observable();

        Assert.Equal(InstructionEffect.Observable, Classify(inner, [prefix, CilOperation.LoadField],
            [CliValueKind.ManagedReference, CliValueKind.ManagedReference], proven: [1], index: 1));
        Assert.Equal([1], inner.Asked);
    }

    [Fact]
    public void InstructionBeforeTheBlockIsNotItsPrefix()
    {
        // A prefix and the instruction it marks are never split by a block boundary, so an instruction that starts its
        // block has none: what precedes it belongs to another block.
        var inner = new Observable();

        Assert.Equal(InstructionEffect.None, Classify(inner, [CilOperation.Volatile, CilOperation.LoadField],
            [CliValueKind.ManagedReference, CliValueKind.ManagedReference], proven: [1], index: 1, blockStart: 1));
        Assert.Empty(inner.Asked);
    }

    [Fact]
    public void ReadAfterAnotherInstructionIsNotPrefixed()
    {
        var inner = new Observable();

        Assert.Equal(InstructionEffect.None, Classify(inner, [CilOperation.Nop, CilOperation.LoadField],
            [CliValueKind.ManagedReference, CliValueKind.ManagedReference], proven: [1], index: 1));
        Assert.Empty(inner.Asked);
    }

    [Theory]
    [InlineData(CilOperation.StoreField)]
    [InlineData(CilOperation.LoadArrayElement)]
    [InlineData(CilOperation.Add)]
    public void OtherInstructionsTakeTheInnerEffect(CilOperation operation)
    {
        var inner = new Observable();

        Assert.Equal(InstructionEffect.Observable, Classify(inner, [operation], [CliValueKind.ManagedReference], proven: [0], index: 0));
        Assert.Equal([0], inner.Asked);
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        var inner = new Observable();
        Assert.Throws<ArgumentNullException>(() => new NonThrowingReadEffectClassifier(null!, []));
        Assert.Throws<ArgumentNullException>(() => new NonThrowingReadEffectClassifier(inner, null!));
        Assert.Throws<ArgumentNullException>(() => new NonThrowingReadEffectClassifier(inner, []).Classify(
            Instructions([CilOperation.LoadField]), null!, 0, 0));
    }

    // The instructions at offsets 0, 1, ..., each starting with the stack of one value of the given kind.
    private static InstructionEffect Classify(IInstructionEffectClassifier inner, CilOperation[] operations, CliValueKind[] tops,
        ImmutableHashSet<int> proven, int index, int blockStart = 0)
    {
        var stacks = StackDictionary.From(tops.Select(static (kind, offset) =>
            new KeyValuePair<int, ImmutableArray<CliValueKind>>(offset, [kind])));
        return new NonThrowingReadEffectClassifier(inner, proven).Classify(Instructions(operations), stacks, index, blockStart);
    }

    private static ImmutableArray<CilInstruction> Instructions(CilOperation[] operations) =>
        [.. operations.Select(static (operation, offset) => new CilInstruction(offset, offset + 1, operation,
            operation is CilOperation.LoadField or CilOperation.LoadFieldAddress or CilOperation.StoreField ? Field : new CilOperand.None()))];

    // Every instruction is observable; records the indices it was asked about, in order.
    private sealed class Observable : IInstructionEffectClassifier
    {
        public List<int> Asked { get; } = [];

        public InstructionEffect Classify(ImmutableArray<CilInstruction> instructions, StackDictionary entryStacks, int index, int blockStart)
        {
            Asked.Add(index);
            return InstructionEffect.Observable;
        }
    }
}
