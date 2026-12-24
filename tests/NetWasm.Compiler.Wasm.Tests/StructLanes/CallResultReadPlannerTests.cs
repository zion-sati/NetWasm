// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Tests.FieldArguments;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;
using static NetWasm.Compiler.Wasm.Tests.StructLanes.StructLaneFixtures;

namespace NetWasm.Compiler.Wasm.Tests.StructLanes;

public sealed class CallResultReadPlannerTests
{
    private readonly CallResultReadPlanner _planner = new(new FieldPlaces(), new CallsTakeLanes());

    // The call after the last read may take the lanes.
    [Fact]
    public void EachReadTakesItsLane() =>
        Assert.Equal([new(3, 4, 0), new(6, 7, 1)], Plan(3,
            Value(2), Address(3), LoadField(4, "A"), At(5, CilOperation.Pop), Address(6), LoadField(7, "B"), MakePair(8)));

    // A call before the last read, a whole load, an address nothing takes, a store through it, a field with no place, one
    // that is no lane, a reference elsewhere, and no read at all.
    [Fact]
    public void AnyOtherUseHasNoLanes()
    {
        Assert.Empty(Plan(3, Address(2), LoadField(3, "A"), MakePair(4), Address(5), LoadField(6, "B")));
        Assert.Empty(Plan(2, Load(2)));
        Assert.Empty(Plan(2, Address(2)));
        Assert.Empty(Plan(2, Address(2), Value(3), StoreField(4, "A")));
        Assert.Empty(Plan(2, Address(2), LoadField(3, "Missing")));
        Assert.Empty(Plan(2, Address(2), LoadField(3, "C")));
        Assert.Empty(Plan(3, Address(2), LoadField(3, "A")));
        Assert.Empty(Plan(1, Value(2)));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new CallResultReadPlanner(null!, new CallsTakeLanes()));
        Assert.Throws<ArgumentNullException>(() => new CallResultReadPlanner(new FieldPlaces(), null!));
        Assert.Throws<ArgumentNullException>(() => _planner.Plan([], 0, 0, 1, null!));
    }

    private CallResultRead[] Plan(int references, params CilInstruction[] after) =>
        [.. _planner.Plan([MakePair(0), Store(1), .. after], 0, 0, references, PairShape)];
}
