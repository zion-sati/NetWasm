// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using System.Collections.Immutable;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;
using static NetWasm.Compiler.Wasm.Tests.StructLanes.StructLaneFixtures;

namespace NetWasm.Compiler.Wasm.Tests.StructLanes;

public sealed class RootExcluderTests
{
    [Fact]
    public void ArgumentsInPlaceAndLocalsInLanesAreNoRoots()
    {
        var point = new SafepointRootMap(4,
        [
            new(RootSourceKind.Local, 1), new(RootSourceKind.ManagedAddressLocal, 1), new(RootSourceKind.Local, 2),
            new(RootSourceKind.Argument, 1), new(RootSourceKind.Argument, 3), new(RootSourceKind.ManagedAddressArgument, 3),
        ], [new(RootSourceKind.Local, 1), new(RootSourceKind.EvaluationStack, 1)]);
        var roots = Roots((4, point));
        var slots = new Slots();
        var excluder = new LaneRootExcluder(new RootSourceRemover(slots));

        Assert.Same(roots, excluder.Exclude(roots, [], []));
        var excluded = excluder.Exclude(roots, [1], [3]);

        Assert.Equal([new(RootSourceKind.Local, 2), new(RootSourceKind.Argument, 1)], excluded.Safepoints[4].Roots);
        Assert.Equal([new(RootSourceKind.EvaluationStack, 1)], excluded.Safepoints[4].ConstructorCallRoots);
        Assert.Same(slots.Allocated, excluded.Slots);
    }

    [Fact]
    public void NeedTheirInputs()
    {
        var remover = new RootSourceRemover(new Slots());
        var roots = Roots();
        Assert.Throws<ArgumentNullException>(() => new RootSourceRemover(null!));
        Assert.Throws<ArgumentNullException>(() => new LaneRootExcluder(null!));
        Assert.Throws<ArgumentNullException>(() => new FrameRootExcluder(null!));
        Assert.Throws<ArgumentNullException>(() => remover.Remove(null!, _ => true));
        Assert.Throws<ArgumentNullException>(() => remover.Remove(roots, null!));
        Assert.Throws<ArgumentNullException>(() => new LaneRootExcluder(remover).Exclude(null!, [], []));
        Assert.Throws<ArgumentNullException>(() => new LaneRootExcluder(remover).Exclude(roots, null!, []));
        Assert.Throws<ArgumentNullException>(() => new LaneRootExcluder(remover).Exclude(roots, [], null!));
        Assert.Throws<ArgumentNullException>(() => new FrameRootExcluder(remover).Exclude(null!, ValueFrameReferenceMap.Empty));
        Assert.Throws<ArgumentNullException>(() => new FrameRootExcluder(remover).Exclude(roots, null!));
    }

    private sealed class Slots : IRootSlotAllocator
    {
        public ImmutableDictionary<RootSource, int> Allocated { get; } = ImmutableDictionary<RootSource, int>.Empty.Add(new(RootSourceKind.Local, 2), 0);

        public ImmutableDictionary<RootSource, int> Allocate(IReadOnlyList<SafepointRootMap> safepoints) => Allocated;
    }
}
