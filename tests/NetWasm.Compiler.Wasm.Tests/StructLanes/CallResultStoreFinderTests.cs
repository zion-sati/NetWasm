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

public sealed class CallResultStoreFinderTests
{
    // The operand's type is read for an element and through an address, the field's for a field, the local's for a local.
    [Theory]
    [InlineData(CilOperation.StoreArrayElement)]
    [InlineData(CilOperation.StoreObject)]
    [InlineData(CilOperation.StoreField)]
    [InlineData(CilOperation.StoreLocal)]
    public void AResultStoredWholeRightAfterItsCallIsFound(CilOperation operation)
    {
        var store = operation == CilOperation.StoreLocal ? Store(1) : At(1, operation);

        Assert.Equal([KeyValuePair.Create(1, (0, PairShape))], Find(Calling(MakePair(0), store)));
        Assert.Equal([KeyValuePair.Create(1, (0, PairShape))],
            Find(Calling(Call(0, new(Pair, []), operation: CilOperation.CallVirtual), store)));
    }

    // Another plan's store, a local without a frame slot or of no value type, a store of another type, no store, and a call
    // that names no instance, returns no value type, or one by no convention or of no shape.
    [Fact]
    public void AnyOtherResultIsLeftAlone()
    {
        Assert.Empty(Find(Calling(MakePair(0), At(1, CilOperation.StoreObject)), owned: 1));
        Assert.Empty(Find(Calling(MakePair(0), Store(1)), unframed: 0));
        Assert.Empty(Find(Calling(MakePair(0), Store(1, 1))));
        Assert.Empty(Find(Calling(MakePair(0), Store(1, 2))));
        Assert.Empty(Find(Calling(MakePair(0), At(1, CilOperation.Pop))));
        Assert.Empty(Find(Calling(At(0, CilOperation.Call), Store(1))));
        Assert.Empty(Find(Calling(Call(0, new(IntType, [])), Store(1))));
        Assert.Empty(Find(Calling(MakePair(0), Store(1)), byConvention: false));
        Assert.Empty(Find(Calling(Call(0, new(Other, [])), Store(1, 2))));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new CallResultStoreFinder(new PairShapes(), new ResultsByConvention(), new Storage(), new Storage());
        var method = Calling();
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, Locals(), Locals()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(method, null!, Locals()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(method, Locals(), null!));
    }

    private static StructuredMethod Calling(params CilInstruction[] instructions) =>
        Method([Pair, IntType, Other], Block(0, Return(9), instructions));

    private static ImmutableDictionary<int, (int, NetWasm.Compiler.Wasm.Emission.StructResults.StructResultShape)> Find(
        StructuredMethod method, bool byConvention = true, int owned = -1, int unframed = -1) =>
        new CallResultStoreFinder(new PairShapes(), new ResultsByConvention(byConvention), new Storage(), new Storage())
            .Find(method, Locals(owned), Locals(unframed));

    // Every element, address and field stores a Pair.
    private sealed class Storage : NetWasm.Compiler.Wasm.Emission.Methods.IInstanceFieldPlaceReader, ICilTypeOperandResolver
    {
        public NetWasm.Compiler.Wasm.Emission.Methods.InstanceFieldPlace? Read(CilInstruction instruction) => new(0, 8, Pair);

        public CliTypeIdentity Resolve(CilInstruction instruction, MethodInstanceModel? methodInstance) => Pair;
    }
}
