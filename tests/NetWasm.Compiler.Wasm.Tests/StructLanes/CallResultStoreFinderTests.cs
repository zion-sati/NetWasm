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
    [Theory]
    [InlineData(CilOperation.Call)]
    [InlineData(CilOperation.CallVirtual)]
    public void AResultStoredWholeRightAfterItsCallIsFound(CilOperation call)
    {
        var stores = new Stores(Pair);

        Assert.Equal([KeyValuePair.Create(1, (0, PairShape))], Find(Calling(Call(0, new(Pair, []), operation: call), Store(1)), stores));
        Assert.Equal([(1, 5, 6)], stores.Asked);
    }

    // No storage or one of another type, no instruction after the call, and a call that names no instance, returns no value type, or one by no
    // convention or of no shape.
    [Fact]
    public void AnyOtherResultIsLeftAlone()
    {
        Assert.Empty(Find(Calling(MakePair(0), Store(1)), new(null)));
        Assert.Empty(Find(Calling(MakePair(0), Store(1)), new(Other)));
        Assert.Empty(Find(Calling(MakePair(0)), new(Pair)));
        Assert.Empty(Find(Calling(At(0, CilOperation.Call), Store(1)), new(Pair)));
        Assert.Empty(Find(Calling(Call(0, new(IntType, [])), Store(1)), new(IntType)));
        Assert.Empty(Find(Calling(MakePair(0), Store(1)), new(Pair), byConvention: false));
        Assert.Empty(Find(Calling(Call(0, new(Other, [])), Store(1)), new(Other)));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new CallResultStoreFinder(new PairShapes(), new ResultsByConvention(), new Stores(Pair));
        var method = Calling();
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, Locals(), Locals()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(method, null!, Locals()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(method, Locals(), null!));
    }

    private static StructuredMethod Calling(params CilInstruction[] instructions) =>
        Method([Pair, IntType, Other], Block(0, Return(9), instructions));

    private static ImmutableDictionary<int, (int, NetWasm.Compiler.Wasm.Emission.StructResults.StructResultShape)> Find(
        StructuredMethod method, Stores stores, bool byConvention = true) =>
        new CallResultStoreFinder(new PairShapes(), new ResultsByConvention(byConvention), stores).Find(method, Locals(5), Locals(6));

    private sealed class Stores(CliTypeIdentity? type) : IWholeStoreTypeReader
    {
        public List<(int Store, int Owned, int Unframed)> Asked { get; } = [];

        public CliTypeIdentity? Read(StructuredMethod method, CilInstruction store, IReadOnlySet<int> ownedStores, IReadOnlySet<int> unframedLocals)
        {
            Asked.Add((store.Offset, Assert.Single(ownedStores), Assert.Single(unframedLocals)));
            return type;
        }
    }
}
