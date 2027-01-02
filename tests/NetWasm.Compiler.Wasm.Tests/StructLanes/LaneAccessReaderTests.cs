// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Tests.FieldArguments;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;
using static NetWasm.Compiler.Wasm.Tests.StructLanes.StructLaneFixtures;

namespace NetWasm.Compiler.Wasm.Tests.StructLanes;

public sealed class LaneAccessReaderTests
{
    private readonly LaneAccessReader _reader = new(new FieldPlaces());

    [Fact]
    public void EachAccessTakesItsLane()
    {
        var read = Read([0, 2, 5], Address(0), Clear(1), Address(2), Value(3), StoreField(4, "B"), Address(5), LoadField(6, "A"));

        Assert.NotNull(read);
        Assert.Equal([0, 2, 5], read.Addresses);
        Assert.Equal([1], read.Clears);
        Assert.Equal(ImmutableDictionary<int, int>.Empty.Add(4, 1), read.Stores);
        Assert.Equal(ImmutableDictionary<int, int>.Empty.Add(6, 0), read.Loads);
    }

    [Fact]
    public void AStructFieldsFieldIsTheLaneAtBothOffsets()
    {
        // B is four bytes into the local, and A at the start of what is there.
        var read = Read([0], Address(0), FieldAddress(1, "B"), LoadField(2, "A"));

        Assert.NotNull(read);
        Assert.Equal([0, 1], read.Addresses);
        Assert.Equal(ImmutableDictionary<int, int>.Empty.Add(2, 1), read.Loads);
        Assert.Null(Read([0], Address(0), FieldAddress(1, "B"), LoadField(2, "B")));
        Assert.Null(Read([0], Address(0), FieldAddress(1, "Missing"), LoadField(2, "A")));
    }

    [Fact]
    public void BothCopiesOfAnAddressAreFollowed()
    {
        var read = Read([0], Address(0), At(1, CilOperation.Duplicate), LoadField(2, "A"), Value(3), At(4, CilOperation.Add), StoreField(5, "A"));

        Assert.NotNull(read);
        Assert.Equal([0, 1], read.Addresses);
        Assert.Equal(ImmutableDictionary<int, int>.Empty.Add(2, 0), read.Loads);
        Assert.Equal(ImmutableDictionary<int, int>.Empty.Add(5, 0), read.Stores);
        Assert.Null(Read([0], Address(0), At(1, CilOperation.Duplicate), LoadField(2, "A"), At(3, CilOperation.Pop), At(4, CilOperation.Pop)));
        Assert.Null(Read([0], Address(0), At(1, CilOperation.Duplicate), At(2, CilOperation.Pop), LoadField(3, "A")));
    }

    // A clear of a field, an address that nothing takes, one an indirect load takes, a field with no place, and one that is
    // no lane.
    [Fact]
    public void AnyOtherUseHasNoLanes()
    {
        Assert.Null(Read([0], Address(0), FieldAddress(1, "A"), Clear(2)));
        Assert.Null(Read([0], Address(0)));
        Assert.Null(Read([0], Address(0), At(1, CilOperation.LoadObject)));
        Assert.Null(Read([0], Address(0), LoadField(1, "Missing")));
        Assert.Null(Read([0], Address(0), LoadField(1, "C")));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new LaneAccessReader(null!));
        Assert.Throws<ArgumentNullException>(() => _reader.Read([], [], null!));
    }

    private LaneAccesses? Read(ImmutableArray<int> pushes, params CilInstruction[] instructions) =>
        _reader.Read([.. instructions], pushes, PairShape);

    private static CilInstruction FieldAddress(int offset, string name) =>
        At(offset, CilOperation.LoadFieldAddress, new CilOperand.FieldInstance(Field(name)));
}
