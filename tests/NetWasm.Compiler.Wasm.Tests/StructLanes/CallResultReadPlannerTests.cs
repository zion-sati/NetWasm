// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Tests.FieldArguments;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;
using static NetWasm.Compiler.Wasm.Tests.StructLanes.StructLaneFixtures;

namespace NetWasm.Compiler.Wasm.Tests.StructLanes;

public sealed class CallResultReadPlannerTests
{
    private readonly CallResultReadPlanner _planner = new(new LaneAccessReader(new FieldPlaces()), new CallsTakeLanes());

    // The call after the last read may take the lanes.
    [Fact]
    public void EachReadTakesItsLane()
    {
        var planned = Plan(3, Value(2), Address(3), LoadField(4, "A"), At(5, CilOperation.Pop), Address(6), LoadField(7, "B"), MakePair(8));

        Assert.NotNull(planned);
        Assert.Equal([3, 6], planned.Addresses);
        Assert.Equal(ImmutableDictionary<int, int>.Empty.Add(4, 0).Add(7, 1), planned.Loads);
    }

    // A call before the last read, also where the read is of an address pushed before the call, a whole load, an address
    // nothing takes, a store through it, a clear, a reference elsewhere, and no read at all.
    [Fact]
    public void AnyOtherUseHasNoLanes()
    {
        Assert.Null(Plan(3, Address(2), LoadField(3, "A"), MakePair(4), Address(5), LoadField(6, "B")));
        Assert.Null(Plan(2, Load(2)));
        Assert.Null(Plan(2, Address(2)));
        Assert.Null(Plan(2, Address(2), Value(3), StoreField(4, "A")));
        Assert.Null(Plan(2, Address(2), Clear(3)));
        Assert.Null(Plan(3, Address(2), LoadField(3, "A")));
        Assert.Null(Plan(1, Value(2)));
    }

    // The second read of a duplicated address may come after anything that leaves the address on the stack.
    [Fact]
    public void WhatTakesTheLanesUnderADuplicatedAddressLeavesNone()
    {
        CilInstruction[] uses =
            [Address(2), At(3, CilOperation.Duplicate), LoadField(4, "A"), At(5, CilOperation.Box), At(6, CilOperation.Pop), LoadField(7, "B")];

        Assert.NotNull(Plan(2, uses));
        Assert.Null(new CallResultReadPlanner(new LaneAccessReader(new FieldPlaces()), new BoxesTakeLanes())
            .Plan([MakePair(0), Store(1), .. uses], 0, 0, 2, PairShape));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new CallResultReadPlanner(null!, new CallsTakeLanes()));
        Assert.Throws<ArgumentNullException>(() => new CallResultReadPlanner(new LaneAccessReader(new FieldPlaces()), null!));
        Assert.Throws<ArgumentNullException>(() => _planner.Plan([], 0, 0, 1, null!));
    }

    private LaneAccesses? Plan(int references, params CilInstruction[] after) =>
        _planner.Plan([MakePair(0), Store(1), .. after], 0, 0, references, PairShape);

    private sealed class BoxesTakeLanes : ILanePreservationClassifier
    {
        public bool Preserves(CilOperation operation) => operation != CilOperation.Box;
    }
}
