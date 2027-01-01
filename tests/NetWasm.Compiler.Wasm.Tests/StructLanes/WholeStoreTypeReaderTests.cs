// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Tests.FieldArguments;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;
using static NetWasm.Compiler.Wasm.Tests.StructLanes.StructLaneFixtures;

namespace NetWasm.Compiler.Wasm.Tests.StructLanes;

public sealed class WholeStoreTypeReaderTests
{
    // The operand's type is read for an element and through an address, the field's for a field, the local's for a local.
    [Theory]
    [InlineData(CilOperation.StoreArrayElement)]
    [InlineData(CilOperation.StoreObject)]
    [InlineData(CilOperation.StoreField)]
    public void AStoreIntoMemoryHasTheTypeOfItsPlace(CilOperation operation) => Assert.Equal(Pair, Read(At(1, operation)));

    [Fact]
    public void AStoreIntoALocalHasTheTypeOfTheLocal() => Assert.Equal(Other, Read(Store(1, 2)));

    // Another plan's store, a local without a frame slot or of no value type, a static field, and no store.
    [Fact]
    public void AnyOtherInstructionHasNone()
    {
        Assert.Null(Read(At(1, CilOperation.StoreObject), owned: 1));
        Assert.Null(Read(Store(1), unframed: 0));
        Assert.Null(Read(Store(1, 1)));
        Assert.Null(Read(At(1, CilOperation.StoreStaticField)));
        Assert.Null(Read(At(1, CilOperation.Pop)));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var reader = new WholeStoreTypeReader(new Storage(), new Storage());
        var method = Declaring();
        Assert.Throws<ArgumentNullException>(() => new WholeStoreTypeReader(null!, new Storage()));
        Assert.Throws<ArgumentNullException>(() => new WholeStoreTypeReader(new Storage(), null!));
        Assert.Throws<ArgumentNullException>(() => reader.Read(null!, Store(1), Locals(), Locals()));
        Assert.Throws<ArgumentNullException>(() => reader.Read(method, Store(1), null!, Locals()));
        Assert.Throws<ArgumentNullException>(() => reader.Read(method, Store(1), Locals(), null!));
    }

    private static StructuredMethod Declaring() => Method([Pair, IntType, Other], Block(0, Return(9)));

    private static CliTypeIdentity? Read(CilInstruction store, int owned = -1, int unframed = -1) =>
        new WholeStoreTypeReader(new Storage(), new Storage()).Read(Declaring(), store, Locals(owned), Locals(unframed));

    // Every element, address and field stores a Pair.
    private sealed class Storage : NetWasm.Compiler.Wasm.Emission.Methods.IInstanceFieldPlaceReader, ICilTypeOperandResolver
    {
        public NetWasm.Compiler.Wasm.Emission.Methods.InstanceFieldPlace? Read(CilInstruction instruction) => new(0, 8, Pair);

        public CliTypeIdentity Resolve(CilInstruction instruction, MethodInstanceModel? methodInstance) => Pair;
    }
}
