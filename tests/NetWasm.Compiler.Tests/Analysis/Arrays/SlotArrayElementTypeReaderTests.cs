// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Arrays.ElementRangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// The reader over a fixed declared type: which element type the declared array type holds.
public sealed class SlotArrayElementTypeReaderTests
{
    private static readonly CilInstruction Load = new(0, 1, CilOperation.LoadLocal, new CilOperand.Index(1));

    [Fact]
    public void ReadsAnArraysElementType() => Assert.Equal(IntType, Read(Ints));

    [Fact]
    public void LooksThroughModifiers() =>
        Assert.Equal(IntType, Read(CliTypeIdentity.Modified(CliTypeIdentity.Modified(Ints, ElementRangeFixture.Object, isRequired: false),
            ElementRangeFixture.Object, isRequired: true)));

    public static TheoryData<string, CliTypeIdentity?> NoElement() => new()
    {
        { "no declared type", null },
        { "not an array", IntType },
        { "an array of an open type", CliTypeIdentity.SzArray(CliTypeIdentity.GenericParameter(method: false, 0)) },
        { "an array of pointers", CliTypeIdentity.SzArray(CliTypeIdentity.UnmanagedPointer(IntType)) },
        { "an array of function pointers", CliTypeIdentity.SzArray(CliTypeIdentity.FunctionPointer(
            new CliFunctionPointerSignature(0, 0, 0, new(IntType, [])))) },
    };

    [Theory]
    [MemberData(nameof(NoElement))]
    public void OtherDeclaredTypesHaveNoElement(string shape, CliTypeIdentity? declared) => Assert.True(Read(declared) is null, shape);

    // The slot reader is asked for the local or argument the load reads, in the body given.
    [Theory]
    [InlineData(CilOperation.LoadLocal, false)]
    [InlineData(CilOperation.LoadArgument, true)]
    public void AsksTheSlotReaderForTheLoadedSlot(CilOperation operation, bool argument)
    {
        var slots = new Slots(Ints);
        var body = Body([]);
        new SlotArrayElementTypeReader(slots).Read(body, new CilInstruction(0, 1, operation, new CilOperand.Index(3)));
        Assert.Same(body, slots.Body);
        Assert.Equal((argument, 3), slots.Slot);
    }

    // Another instruction names no slot, so it has no element type and the slot reader is not asked.
    [Fact]
    public void AnotherInstructionHasNoElement()
    {
        var slots = new Slots(Ints);
        Assert.Null(new SlotArrayElementTypeReader(slots).Read(Body([]), new CilInstruction(0, 1, CilOperation.StoreLocal, new CilOperand.Index(1))));
        Assert.Null(slots.Body);
    }

    [Fact]
    public void RejectsMissingInput()
    {
        Assert.Throws<ArgumentNullException>(() => new SlotArrayElementTypeReader(null!));
        Assert.Throws<ArgumentNullException>(() => new SlotArrayElementTypeReader(new Slots(Ints)).Read(Body([]), null!));
    }

    private static CliTypeIdentity? Read(CliTypeIdentity? declared) => new SlotArrayElementTypeReader(new Slots(declared)).Read(Body([]), Load);

    private sealed class Slots(CliTypeIdentity? declared) : ISlotDeclaredTypeReader
    {
        public CilMethodBody? Body { get; private set; }

        public (bool IsArgument, int Index)? Slot { get; private set; }

        public CliTypeIdentity? Read(CilMethodBody body, (bool IsArgument, int Index) slot)
        {
            Body = body;
            Slot = slot;
            return declared;
        }
    }
}
