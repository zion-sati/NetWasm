// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Arrays;

namespace NetWasm.Compiler.Wasm.Tests;

using static ArrayLoopFixtures;

// Block n of each method is the repeated code n, and block 9 is outside all of it.
public sealed class RepeatedArrayStoreFinderTests
{
    [Fact]
    public void AStoreForALoopInsideIsNotFound()
    {
        Assert.Empty(Find([-1, 0], [Store(0)], [Access(First)]));
        // The access is two loops further in.
        Assert.Empty(Find([-1, 0, 1], [Store(0)], [], [Access(First)]));
    }

    [Fact]
    public void AStoreForItsOwnLoopAloneIsFound()
    {
        Assert.Equal([First], Find([-1], [Store(0), Access(First)]));
        Assert.Equal([First], Find([-1, 0], [Access(First)], [Store(0)]));
        // The second loop inside reads the array and is not inside the first.
        Assert.Equal([First], Find([-1, 0, 0], [], [Store(0)], [Access(First)]));
        // One of the two stores serves a loop inside it.
        Assert.Equal([First], Find([-1, 0], [Store(0)], [Access(First), Store(0)]));
    }

    [Fact]
    public void AStoreForALoopThatReadsSomethingElseEveryTurnIsFound()
    {
        var method = Method([], [([], [Store(0)]), ([], [Access(First)])]);
        var grids = new HashSet<ArrayReferenceSlot>();
        var reads = new Reads(new HashSet<ArrayReferenceSlot>());

        Assert.Equal([First], new RepeatedArrayStoreFinder(new Reader([-1, 0]), reads).Find(method, Arrays(method).Accesses, grids));
        Assert.Same(grids, reads.Grids);
    }

    [Fact]
    public void AnArgumentIsNotTheLocalOfItsNumber()
    {
        Assert.Equal([Argument], Find([-1, 0], [StoreArgument(0), Access(Argument)], [Access(First)]));
        Assert.Equal([First], Find([-1, 0], [Store(0), Access(First)], [Access(Argument)]));
    }

    [Fact]
    public void OnlyAccessedSlotsAreFound()
    {
        Assert.Empty(Find([-1], [Store(1), Access(First)]));
        var reader = new Reader([]);
        Assert.Empty(new RepeatedArrayStoreFinder(reader, new Reads(null)).Find(Method([], ([], [Store(0)])), new Dictionary<int, ArrayReferenceSlot>(), new HashSet<ArrayReferenceSlot>()));
        Assert.False(reader.Asked);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var finder = new RepeatedArrayStoreFinder(new Reader([]), new Reads(null));

        Assert.Throws<ArgumentNullException>(() => new RepeatedArrayStoreFinder(null!, new Reads(null)));
        Assert.Throws<ArgumentNullException>(() => new RepeatedArrayStoreFinder(new Reader([]), null!));
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, new Dictionary<int, ArrayReferenceSlot>(), new HashSet<ArrayReferenceSlot>()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(Method([], ([], [])), null!, new HashSet<ArrayReferenceSlot>()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(Method([], ([], [])), new Dictionary<int, ArrayReferenceSlot>(), null!));
    }

    // The n-th position says what encloses the n-th block's code.
    private static IEnumerable<ArrayReferenceSlot> Find(int[] enclosing, params CilInstruction[][] blocks)
    {
        var method = Method([], [.. blocks.Select(static block => (Array.Empty<int>(), block))]);
        return new RepeatedArrayStoreFinder(new Reader(enclosing), new Reads(null)).Find(method, Arrays(method).Accesses, new HashSet<ArrayReferenceSlot>());
    }

    // Every accessed array, or the given ones.
    private sealed class Reads(IReadOnlySet<ArrayReferenceSlot>? found) : ILoopArrayReadFinder
    {
        public IReadOnlySet<ArrayReferenceSlot>? Grids { get; private set; }

        public IReadOnlySet<ArrayReferenceSlot> Find(
            IReadOnlyList<CilInstruction> loop, IReadOnlyDictionary<int, ArrayReferenceSlot> accesses, IReadOnlySet<ArrayReferenceSlot> grids)
        {
            Grids = grids;
            return found ?? loop.Where(at => accesses.ContainsKey(at.Offset)).Select(at => accesses[at.Offset]).ToHashSet();
        }
    }

    private sealed class Reader(int[] enclosing) : IRepeatedCodeReader
    {
        public bool Asked { get; private set; }

        public IReadOnlyList<RepeatedCode> Read(StructuredMethod method)
        {
            Asked = true;
            return [.. enclosing.Select(static (around, index) => new RepeatedCode(around, new HashSet<StructuredBlockId> { new(index) }))];
        }
    }
}
