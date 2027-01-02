// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;

namespace NetWasm.Compiler.Wasm.Tests;

using static ArrayReadMethods;

public sealed class ArrayFirstAccessFinderTests
{
    private static ArrayFirstAccesses Find(CilInstruction[][] blocks, params (int Offset, ArrayReferenceSlot Slot)[] accesses) =>
        new ArrayFirstAccessFinder().Find(
            Method([.. blocks.Select((_, index) => Code(index))], blocks), [Slot, Argument],
            accesses.ToImmutableDictionary(access => access.Offset, access => access.Slot));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheFirstAccessAfterAStoreReadsForTheStore(bool argument)
    {
        var slot = argument ? Argument : Slot;

        var found = Find([[Store(0, slot), Length(1), Length(2)]], (1, slot), (2, slot));

        Assert.Equal([0], found.Stores);
        Assert.Equal([1], found.Accesses);
    }

    [Fact]
    public void OnlyTheLastStoreBeforeAnAccessLeavesItsReading()
    {
        var found = Find([[Store(0, Slot), Store(1, Slot), Length(2), Store(3, Slot), Length(4)]], (2, Slot), (4, Slot));

        Assert.Equal([1, 3], found.Stores.Order());
        Assert.Equal([2, 4], found.Accesses.Order());
    }

    [Fact]
    public void AStoreReadsForItselfWhereItsBlockHasNoAccessAfterIt()
    {
        var found = Find(
            [[Length(0), Store(1, Slot)], [Length(2)], [Store(3, Slot), Length(4)], [Store(5, Other), Length(6)], [Store(7, Slot), Length(8)]],
            (0, Slot), (2, Slot), (4, Argument), (6, Other));

        Assert.Empty(found.Stores);
        Assert.Empty(found.Accesses);
    }

    [Fact]
    public void RequiresItsArguments()
    {
        var method = Method([]);
        var finder = new ArrayFirstAccessFinder();

        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, [], ImmutableDictionary<int, ArrayReferenceSlot>.Empty));
        Assert.Throws<ArgumentNullException>(() => finder.Find(method, null!, ImmutableDictionary<int, ArrayReferenceSlot>.Empty));
        Assert.Throws<ArgumentNullException>(() => finder.Find(method, [], null!));
    }
}
