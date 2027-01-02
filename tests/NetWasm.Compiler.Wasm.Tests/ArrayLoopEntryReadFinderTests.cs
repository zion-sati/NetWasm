// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;

namespace NetWasm.Compiler.Wasm.Tests;

using static ArrayReadMethods;

public sealed class ArrayLoopEntryReadFinderTests
{
    private static readonly ImmutableDictionary<StructuredBlockId, ImmutableArray<ArrayReferenceSlot>> Checks =
        ImmutableDictionary<StructuredBlockId, ImmutableArray<ArrayReferenceSlot>>.Empty.Add(new(1), [Slot, Argument, Other]);

    private static ArrayLoopEntryReads Find(StructuredRegion[] body, params CilInstruction[] first) =>
        new ArrayLoopEntryReadFinder().Find(Method(body, first, [Length(10)], [Length(20)]), Checks, [Slot, Argument],
            ImmutableDictionary<int, ArrayReferenceSlot>.Empty.Add(5, Slot).Add(6, Argument).Add(10, Slot));

    private static StructuredIf If(params StructuredRegion[] whenTrue) =>
        new(new(new(2), StructuredBlockRole.Owner), new([.. whenTrue]), StructuredSequence.Empty);

    [Fact]
    public void ALoopReadsForTheLastStoresOfTheCodeRightBeforeIt()
    {
        var found = Find([Code(0), Loop(1, Code(2))], Store(0, Slot), Store(1, Argument), Store(2, Slot), Store(3, Other));

        Assert.Equal([1, 2], found.Stores.Order());
        var loop = Assert.Single(found.Loops);
        Assert.Equal(new StructuredBlockId(1), loop.Key);
        Assert.Equal([Slot, Argument], loop.Value.OrderBy(slot => slot.IsArgument));
    }

    [Fact]
    public void ALoopInsideAnotherRegionReadsToo() =>
        Assert.Equal([0], Find([If(Code(0), Loop(1))], Store(0, Slot)).Stores);

    [Fact]
    public void AnAccessBeforeTheLoopLeavesNothingToRead()
    {
        var found = Find([Code(0), Loop(1)], Store(0, Slot), Store(1, Argument), Length(5));

        Assert.Equal([1], found.Stores);
        Assert.Equal([Argument], Assert.Single(found.Loops).Value);
    }

    // The loop's entry tests other arrays only, so nothing would read this one's length there.
    [Fact]
    public void AnArrayTheLoopsEntryDoesNotTestReadsAtItsStore()
    {
        var found = new ArrayLoopEntryReadFinder().Find(Method([Code(0), Loop(1)], [Store(0, Slot), Store(1, Argument)], []),
            ImmutableDictionary<StructuredBlockId, ImmutableArray<ArrayReferenceSlot>>.Empty.Add(new(1), [Argument]), [Slot, Argument],
            ImmutableDictionary<int, ArrayReferenceSlot>.Empty);

        Assert.Equal([1], found.Stores);
        Assert.Equal([Argument], Assert.Single(found.Loops).Value);
    }

    public static TheoryData<string> OtherNames() => [.. Others.Keys];

    private static readonly Dictionary<string, StructuredRegion[]> Others = new()
    {
        ["the loop first"] = [Loop(1), Code(0)],
        ["code between"] = [Code(0), Code(2), Loop(1)],
        ["a branch between"] = [Code(0), If(Code(2)), Loop(1)],
        ["code of an arm before the loop"] = [If(Code(0)), Loop(1)],
        ["a loop with no checks"] = [Code(0), Loop(2)],
        ["a loop with no condition"] = [Code(0), Loop(null, Code(1))],
        ["a loop that tests after its body"] =
            [Code(0), new StructuredPostTestLoop(StructuredSequence.Empty, new(new(1), StructuredBlockRole.Owner), true, StructuredSequence.Empty, StructuredSequence.Empty)],
        ["a copy of the code elsewhere"] = [If(Code(0)), Code(0), Loop(1)],
    };

    [Theory]
    [MemberData(nameof(OtherNames))]
    public void AnyOtherCodeReadsForItself(string name)
    {
        var found = Find(Others[name], Store(0, Slot));

        Assert.Empty(found.Stores);
        Assert.Empty(found.Loops);
    }

    [Fact]
    public void NoChecksMeanNoReads() =>
        Assert.Same(ArrayLoopEntryReads.None, new ArrayLoopEntryReadFinder().Find(Method([]), [], [], ImmutableDictionary<int, ArrayReferenceSlot>.Empty));

    [Fact]
    public void RequiresItsArguments()
    {
        var method = Method([]);
        var finder = new ArrayLoopEntryReadFinder();
        var accesses = ImmutableDictionary<int, ArrayReferenceSlot>.Empty;

        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, Checks, [], accesses));
        Assert.Throws<ArgumentNullException>(() => finder.Find(method, null!, [], accesses));
        Assert.Throws<ArgumentNullException>(() => finder.Find(method, Checks, null!, accesses));
        Assert.Throws<ArgumentNullException>(() => finder.Find(method, Checks, [], null!));
    }
}
