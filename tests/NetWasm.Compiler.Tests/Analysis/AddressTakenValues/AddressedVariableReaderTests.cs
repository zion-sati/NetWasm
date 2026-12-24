// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Arrays.ElementRangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.AddressTakenValues;

// The reader over a slot reader that declares every slot but local 2: which variable an address names.
public sealed class AddressedVariableReaderTests
{
    private static readonly CilMethodBody Owner = Body([]);

    [Fact]
    public void ALocalsAddressNamesTheLocal()
    {
        var slots = new Slots();
        Assert.Equal((5, LongType, CilOperation.LoadLocal, CilOperation.StoreLocal),
            new AddressedVariableReader(slots).Read(Owner, Address(CilOperation.LoadLocalAddress, 5)));
        Assert.Equal((false, 5), slots.Asked);
    }

    [Fact]
    public void AnArgumentsAddressNamesTheArgument()
    {
        var slots = new Slots();
        Assert.Equal((1, LongType, CilOperation.LoadArgument, CilOperation.StoreArgument),
            new AddressedVariableReader(slots).Read(Owner, Address(CilOperation.LoadArgumentAddress, 1)));
        Assert.Equal((true, 1), slots.Asked);
    }

    [Theory]
    [InlineData(CilOperation.LoadLocalAddress)]
    [InlineData(CilOperation.LoadArgumentAddress)]
    public void AVariableOfNoDeclaredTypeIsNone(CilOperation operation) =>
        Assert.Null(new AddressedVariableReader(new Slots()).Read(Owner, Address(operation, 2)));

    [Fact]
    public void AnotherInstructionNamesNone()
    {
        var slots = new Slots();
        Assert.Null(new AddressedVariableReader(slots).Read(Owner, Address(CilOperation.LoadLocal, 1)));
        Assert.Null(slots.Asked);
    }

    [Fact]
    public void RejectsMissingInput()
    {
        Assert.Throws<ArgumentNullException>(() => new AddressedVariableReader(null!));
        Assert.Throws<ArgumentNullException>(() => new AddressedVariableReader(new Slots()).Read(null!, Address(CilOperation.LoadLocalAddress, 1)));
        Assert.Throws<ArgumentNullException>(() => new AddressedVariableReader(new Slots()).Read(Owner, null!));
    }

    private static CilInstruction Address(CilOperation operation, int index) => new(0, 1, operation, new CilOperand.Index(index));

    private sealed class Slots : ISlotDeclaredTypeReader
    {
        public (bool IsArgument, int Index)? Asked { get; private set; }

        public CliTypeIdentity? Read(CilMethodBody body, (bool IsArgument, int Index) slot)
        {
            Asked = slot;
            return slot.Index == 2 ? null : LongType;
        }
    }
}
