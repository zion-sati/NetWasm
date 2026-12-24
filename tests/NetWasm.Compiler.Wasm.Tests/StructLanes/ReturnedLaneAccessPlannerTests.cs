// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Tests.FieldArguments;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;
using static NetWasm.Compiler.Wasm.Tests.StructLanes.StructLaneFixtures;

namespace NetWasm.Compiler.Wasm.Tests.StructLanes;

public sealed class ReturnedLaneAccessPlannerTests
{
    private readonly ReturnedLaneAccessPlanner _planner = new(new FieldPlaces(), new CallsTakeLanes());

    [Fact]
    public void EachAccessTakesItsLane()
    {
        var planned = Plan(Value(0), At(1, CilOperation.Pop), Address(2), Clear(3), Address(4), Value(5), StoreField(6, "B"),
            Address(7), LoadField(8, "A"), At(9, CilOperation.Pop), Load(10));

        Assert.NotNull(planned);
        Assert.Equal([2, 4, 7], planned.Addresses);
        Assert.Equal(ImmutableDictionary<int, int>.Empty.Add(6, 1), planned.Stores);
        Assert.Equal(ImmutableDictionary<int, int>.Empty.Add(8, 0), planned.Loads);
        Assert.Equal([3], planned.Clears);
    }

    [Fact]
    public void ALocalNotFirstClearedHasNoLanes()
    {
        Assert.Null(Plan(Load(0)));
        Assert.Null(Plan(Address(0), LoadField(1, "A"), At(2, CilOperation.Pop), Load(3)));
    }

    // After the clear: a call, a store of the whole local, an address nothing in the block takes, one an indirect load
    // takes, a field with no place and one that is no lane.
    [Fact]
    public void AnyOtherUseHasNoLanes()
    {
        Assert.Null(Cleared(MakePair(2)));
        Assert.Null(Cleared(Store(2)));
        Assert.Null(Cleared(Address(2), At(3, CilOperation.Rethrow)));
        Assert.Null(Cleared(Address(2), At(3, CilOperation.Pop)));
        Assert.Null(Cleared(Address(2), LoadField(3, "Missing")));
        Assert.Null(Cleared(Address(2), LoadField(3, "C")));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new ReturnedLaneAccessPlanner(null!, new CallsTakeLanes()));
        Assert.Throws<ArgumentNullException>(() => new ReturnedLaneAccessPlanner(new FieldPlaces(), null!));
        Assert.Throws<ArgumentNullException>(() => _planner.Plan([Load(0)], 0, null!));
    }

    private ReturnedLaneAccesses? Cleared(params CilInstruction[] uses) => Plan([Address(0), Clear(1), .. uses, Load(20)]);

    private ReturnedLaneAccesses? Plan(params CilInstruction[] instructions) => _planner.Plan([.. instructions], 0, PairShape);
}
