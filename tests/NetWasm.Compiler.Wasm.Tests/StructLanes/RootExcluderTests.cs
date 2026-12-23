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
        var excluder = new LaneRootExcluder(new RootSourceRemover(slots), new StackValues());
        var lanes = new StructLanePlan(null, CallResultLanePlan.Empty with { Locals = [1] }, ArgumentLanePlan.Empty);

        Assert.Same(roots, excluder.Exclude(roots, Empty, StructLanePlan.Empty, NoArguments));
        var excluded = excluder.Exclude(roots, Empty, lanes, NoArguments with { Confined = [3] });

        Assert.Equal([new(RootSourceKind.Local, 2), new(RootSourceKind.Argument, 1)], excluded.Safepoints[4].Roots);
        Assert.Equal([new(RootSourceKind.EvaluationStack, 1)], excluded.Safepoints[4].ConstructorCallRoots);
        Assert.Same(slots.Allocated, excluded.Slots);
    }

    // At one instruction and not at another, whichever way the root reads the position.
    [Fact]
    public void AStackValueThatIsNotInItsSlotIsNoRoot()
    {
        RootSource[] sources =
        [
            new(RootSourceKind.EvaluationStack, 0), new(RootSourceKind.EvaluationStack, 0, 4),
            new(RootSourceKind.ManagedAddressEvaluationStack, 0), new(RootSourceKind.EvaluationStack, 1), new(RootSourceKind.Local, 0),
        ];
        var roots = Roots((4, new(4, [.. sources], [])), (5, new(5, [.. sources], [])));

        var excluded = new LaneRootExcluder(new RootSourceRemover(new Slots()), new StackValues((4, 0)))
            .Exclude(roots, Empty, StructLanePlan.Empty, NoArguments);

        Assert.Equal(sources[3..], excluded.Safepoints[4].Roots);
        Assert.Equal(sources, excluded.Safepoints[5].Roots);
    }

    [Fact]
    public void EveryPushThatLeavesItsSlotUnwrittenIsLookedFor()
    {
        var values = new StackValues();
        var lanes = new StructLanePlan(
            new ReturnLanePlan([], [1], [], PairShape, [2], ImmutableDictionary<int, int>.Empty, ImmutableDictionary<int, int>.Empty, []),
            CallResultLanePlan.Empty with { Calls = ImmutableDictionary<int, StructResultShape>.Empty.Add(3, PairShape), Addresses = [4] },
            ArgumentLanePlan.Empty with { WholeLoads = ImmutableDictionary<int, int>.Empty.Add(5, 0), Addresses = [6] });

        new LaneRootExcluder(new RootSourceRemover(new Slots()), values)
            .Exclude(Roots(), Empty, lanes, NoArguments with { ForwardedLoads = [7], FieldAddresses = [8] });

        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], values.Pushes.Order());
    }

    [Fact]
    public void NeedTheirInputs()
    {
        var remover = new RootSourceRemover(new Slots());
        var roots = Roots();
        Assert.Throws<ArgumentNullException>(() => new RootSourceRemover(null!));
        Assert.Throws<ArgumentNullException>(() => new LaneRootExcluder(null!, new StackValues()));
        Assert.Throws<ArgumentNullException>(() => new LaneRootExcluder(remover, null!));
        Assert.Throws<ArgumentNullException>(() => new FrameRootExcluder(null!));
        Assert.Throws<ArgumentNullException>(() => remover.Remove(null!, (_, _) => true));
        Assert.Throws<ArgumentNullException>(() => remover.Remove(roots, null!));
        var lanes = new LaneRootExcluder(remover, new StackValues());
        Assert.Throws<ArgumentNullException>(() => lanes.Exclude(null!, Empty, StructLanePlan.Empty, NoArguments));
        Assert.Throws<ArgumentNullException>(() => lanes.Exclude(roots, null!, StructLanePlan.Empty, NoArguments));
        Assert.Throws<ArgumentNullException>(() => lanes.Exclude(roots, Empty, null!, NoArguments));
        Assert.Throws<ArgumentNullException>(() => lanes.Exclude(roots, Empty, StructLanePlan.Empty, null!));
        Assert.Throws<ArgumentNullException>(() => new FrameRootExcluder(remover).Exclude(null!, ValueFrameReferenceMap.Empty));
        Assert.Throws<ArgumentNullException>(() => new FrameRootExcluder(remover).Exclude(roots, null!));
    }

    private static readonly StructuredMethod Empty = Method([], Block(0, Return(0)));

    private static readonly FieldArgumentPlan NoArguments = new([], ImmutableDictionary<int, FieldArgument>.Empty,
        ImmutableDictionary<int, FieldArgument>.Empty, [], ImmutableDictionary<int, (int, CliValueKind)>.Empty,
        ImmutableDictionary<(int, int), int>.Empty, [], ImmutableDictionary<int, int>.Empty, []);

    private sealed class StackValues(params (int, int)[] unwritten) : IUnwrittenStackValueFinder
    {
        public ImmutableHashSet<int> Pushes { get; private set; } = [];

        public ImmutableHashSet<(int Offset, int Position)> Find(StructuredMethod method, ImmutableHashSet<int> pushes)
        {
            Pushes = pushes;
            return [.. unwritten];
        }
    }

    private sealed class Slots : IRootSlotAllocator
    {
        public ImmutableDictionary<RootSource, int> Allocated { get; } = ImmutableDictionary<RootSource, int>.Empty.Add(new(RootSourceKind.Local, 2), 0);

        public ImmutableDictionary<RootSource, int> Allocate(IReadOnlyList<SafepointRootMap> safepoints) => Allocated;
    }
}
