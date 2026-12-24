// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.NullChecks.ByRefs;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs.ByRefFixture;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.ByRefs;

public sealed class AddressOriginReaderTests
{
    private static readonly AddressOrigin FromArray = AddressOrigin.Unknown with { Source = Local(1) };
    private static readonly AddressOrigin FromIndex = AddressOrigin.Unknown with { Source = Local(2) };

    [Fact]
    public void AnAddressOfStorageIsNonNull()
    {
        Assert.Equal(AddressOrigin.NonNull, Read(Op(CilOperation.LoadLocalAddress, 0)));
        Assert.Equal(AddressOrigin.NonNull, Read(Table(0)));
        Assert.Equal(AddressOrigin.Within(16), Read(Table(16)));
        Assert.Equal(AddressOrigin.Unknown, Read(Constant(1)));
        Assert.Equal(AddressOrigin.Unknown, Read(Call("Other", UInt64Type, Address), AddressOrigin.NonNull));
    }

    [Fact]
    public void AnArraysDataReferenceNamesTheSlotItWasReadFrom()
    {
        var data = Call(RuntimeIntrinsic.GetArrayDataReference, UInt64Type, CliValueKind.ManagedReference);

        Assert.Equal(AddressOrigin.NonNull with { Data = new(Local(1), UInt64Type) }, Read(data, FromArray));
        Assert.Equal(AddressOrigin.NonNull, Read(data, AddressOrigin.Unknown));
        Assert.Equal(AddressOrigin.NonNull, Read(data));
        Assert.Equal(AddressOrigin.NonNull, Read(Call(RuntimeIntrinsic.GetArrayDataReference, null, CliValueKind.ManagedReference), FromArray));
        Assert.Equal(AddressOrigin.NonNull, Read(Call(RuntimeIntrinsic.NonZeroAddress, UInt64Type, Address), AddressOrigin.Unknown));
    }

    [Theory]
    [InlineData(RuntimeIntrinsic.UnsafeAs)]
    [InlineData(RuntimeIntrinsic.UnsafeAsRefManaged)]
    public void RetypingKeepsANonNullAddressAndItsRoom(RuntimeIntrinsic retyping)
    {
        var call = Call(retyping, UInt64Type, Address);

        Assert.Equal(AddressOrigin.Within(8),
            Read(call, AddressOrigin.Within(8) with { Source = Local(0), Data = new(Local(1), UInt64Type) }));
        Assert.Equal(AddressOrigin.Unknown, Read(call, Loaded(Local(0))));
        Assert.Equal(AddressOrigin.Unknown, Read(call));
        Assert.Equal(AddressOrigin.Unknown, Read(Call(retyping, UInt64Type), AddressOrigin.NonNull));
    }

    [Fact]
    public void AnElementAtABoundedIndexIsNonNull()
    {
        var add = Call(RuntimeIntrinsic.UnsafeAdd, UInt64Type, Address, Int);
        var data = AddressOrigin.NonNull with { Data = new(Local(1), UInt64Type) };
        var bounded = Facts(bounds: new() { [0] = [new(Local(1), Local(2))] });

        Assert.Equal(AddressOrigin.NonNull, Read(add, bounded, data, FromIndex));
        Assert.Equal(AddressOrigin.Unknown, Read(add, bounded, AddressOrigin.NonNull, FromIndex));
        Assert.Equal(AddressOrigin.Unknown, Read(add, bounded, data, AddressOrigin.Unknown));
        Assert.Equal(AddressOrigin.Unknown, Read(add, bounded, data, FromArray));
        Assert.Equal(AddressOrigin.Unknown, Read(add, Facts(), data, FromIndex));
        // Stepping by another type's size.
        Assert.Equal(AddressOrigin.Unknown, Read(Call(RuntimeIntrinsic.UnsafeAdd, Int32Type, Address, Int), bounded, data, FromIndex));
        Assert.Equal(AddressOrigin.Unknown, Read(Call(RuntimeIntrinsic.UnsafeAdd, null, Address, Int), bounded, data, FromIndex));
    }

    [Theory]
    [InlineData(RuntimeIntrinsic.UnsafeAdd)]
    [InlineData(RuntimeIntrinsic.UnsafeAddByteOffset)]
    public void AnOffsetWithinInitialDataLeavesTheRest(RuntimeIntrinsic offsetting)
    {
        var call = Call(offsetting, UInt64Type, Address, Int);
        var facts = Facts(offsets: new() { [0] = 8 });

        Assert.Equal(AddressOrigin.Within(1), Read(call, facts, AddressOrigin.Within(9), AddressOrigin.Unknown));
        Assert.Equal(AddressOrigin.Unknown, Read(call, facts, AddressOrigin.Within(8), AddressOrigin.Unknown));
        Assert.Equal(AddressOrigin.Unknown, Read(call, facts, Loaded(Local(0)), AddressOrigin.Unknown));
        Assert.Equal(AddressOrigin.Unknown, Read(call, Facts(), AddressOrigin.Within(9), AddressOrigin.Unknown));
        Assert.Equal(AddressOrigin.Unknown, Read(call, facts, AddressOrigin.Within(9)));
    }

    [Fact]
    public void AnInstructionItsOriginsAndTheFactsAreRequired()
    {
        var reader = new AddressOriginReader(new StaticDataRoomReader(), new IntrinsicCalls());

        Assert.Throws<ArgumentNullException>("instruction", () => reader.Read(null!, [], Facts()));
        Assert.Throws<ArgumentNullException>("origins", () => reader.Read(Constant(1), null!, Facts()));
        Assert.Throws<ArgumentNullException>("facts", () => reader.Read(Constant(1), [], null!));
    }

    private static AddressOrigin Read(CilInstruction instruction, params AddressOrigin[] origins) => Read(instruction, Facts(), origins);

    private static AddressOrigin Read(CilInstruction instruction, ByRefMethodFacts facts, params AddressOrigin[] origins) =>
        new AddressOriginReader(new StaticDataRoomReader(), new IntrinsicCalls()).Read(instruction, origins, facts);
}
