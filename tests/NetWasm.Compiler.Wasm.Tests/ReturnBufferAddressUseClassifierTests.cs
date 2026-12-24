// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

// What an instruction does with an address of a returned local's bytes: initobj writes them, dup pushes the address
// again, a field store (as its object), load or address writes, reads or addresses that field's bytes within them, and
// nothing else may take it.
public sealed class ReturnBufferAddressUseClassifierTests
{
    // The address names the returned local's bytes 8-23.
    private static readonly ByteRange Range = new(8, 16);
    private static readonly CilOperand Field = new CilOperand.Entity(Key(0x04000001));

    [Fact]
    public void RejectsAMissingConsumer() =>
        Assert.Throws<ArgumentNullException>(() => Classifier((4, 4)).Classify(null!, 0, Range));

    [Fact]
    public void InitobjWritesTheBytesItAddresses() =>
        Assert.Equal(new AddressUse(AddressUseKind.Write, Range), Classifier(null).Classify(I(0, CilOperation.InitializeObject), 0, Range));

    // Both copies address the same bytes; each is judged where it is consumed.
    [Fact]
    public void DupPushesTheAddressAgain() =>
        Assert.Equal(new AddressUse(AddressUseKind.Push, Range), Classifier(null).Classify(I(0, CilOperation.Duplicate), 0, Range));

    // A field store's object lies below its value: the address as the stored value is an alias the rule cannot follow,
    // whatever field it names.
    [Fact]
    public void AnAddressAFieldStoreStoresIsNotTaken() =>
        Assert.Null(Classifier((4, 4)).Classify(I(0, CilOperation.StoreField, Field), 0, Range));

    // Field 4-7 of bytes 8-23 is bytes 12-15.
    [Fact]
    public void AFieldStoreThroughTheAddressWritesThatField()
    {
        var use = Classifier((4, 4)).Classify(I(0, CilOperation.StoreField, Field), 1, Range);

        Assert.Equal(AddressUseKind.Write, use?.Kind);
        Assert.Equal(new ByteRange(12, 4), use?.Range);
    }

    [Fact]
    public void AFieldLoadThroughTheAddressReadsThatField() =>
        Assert.Equal(new AddressUse(AddressUseKind.Read, new(12, 4)), Classifier((4, 4)).Classify(I(0, CilOperation.LoadField, Field), 0, Range));

    // A nested struct's field: its address names the field's bytes.
    [Fact]
    public void AFieldAddressThroughTheAddressPushesThatFieldsBytes() =>
        Assert.Equal(new AddressUse(AddressUseKind.Push, new(12, 4)),
            Classifier((4, 4)).Classify(I(0, CilOperation.LoadFieldAddress, Field), 0, Range));

    [Fact]
    public void AFieldMayEndWhereTheBytesEnd() =>
        Assert.Equal(new AddressUse(AddressUseKind.Read, new(20, 4)), Classifier((12, 4)).Classify(I(0, CilOperation.LoadField, Field), 0, Range));

    // Before the bytes, of no bytes, or past their end.
    [Theory]
    [InlineData(-1, 4)]
    [InlineData(4, 0)]
    [InlineData(4, -2)]
    [InlineData(13, 4)]
    public void AFieldOutsideTheBytesIsNotTaken(int offset, int size) =>
        Assert.Null(Classifier((offset, size)).Classify(I(0, CilOperation.LoadField, Field), 0, Range));

    [Fact]
    public void AStaticFieldIsNotTaken() =>
        Assert.Null(Classifier(null).Classify(I(0, CilOperation.LoadField, Field), 0, Range));

    [Theory]
    [InlineData(CilOperation.LoadObject)]
    [InlineData(CilOperation.StoreObject)]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.Pop)]
    public void AnyOtherConsumerDoesNotTakeIt(CilOperation operation) =>
        Assert.Null(Classifier((4, 4)).Classify(I(0, operation), 0, Range));

    [Fact]
    public void ANullReaderThrows() =>
        Assert.Throws<ArgumentNullException>(() => new ReturnBufferAddressUseClassifier(null!));

    private static ReturnBufferAddressUseClassifier Classifier((int Offset, int Size)? field) => new(new Fields(field));

    // The bytes every field access names, or null for a static field.
    private sealed class Fields((int Offset, int Size)? field) : IInstanceFieldPlaceReader
    {
        public InstanceFieldPlace? Read(CilInstruction instruction) =>
            field is var (offset, size) ? new(offset, size, CliTypeIdentity.Primitive("i4", CliValueKind.I4)) : null;
    }
}
