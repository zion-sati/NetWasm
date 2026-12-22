// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using NetWasm.Compiler.Wasm.Tests.FieldArguments;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;
using static NetWasm.Compiler.Wasm.Tests.StructLanes.StructLaneFixtures;

namespace NetWasm.Compiler.Wasm.Tests.StructLanes;

public sealed class TemporaryLanePlannerTests
{
    private readonly TemporaryLanePlanner _planner = new(new FieldPlaces(), new CallsTakeLanes());

    // The whole load, a value the call takes too, and the call.
    private static readonly CilInstruction[] Passed = [Load(20), Value(21), MakePair(22)];

    [Fact]
    public void EachFieldStoreTakesItsLane()
    {
        var planned = Plan([Value(0), Address(1), Clear(2), Address(3), Value(4), StoreField(5, "B"), Address(6), Value(7),
            StoreField(8, "A")]);

        Assert.NotNull(planned);
        Assert.Equal([1, 3, 6], planned.Addresses);
        Assert.Equal([(5, 1), (8, 0)], planned.Stores);
        Assert.Equal(2, planned.Clear);
    }

    [Fact]
    public void ALocalNotFirstClearedHasNoLanes()
    {
        Assert.Null(Plan([]));
        Assert.Null(Plan([Address(0), Value(1), StoreField(2, "A")]));
    }

    // After the clear: a call, a whole store, a store the whole load comes before, a value of the local itself, a load
    // through the address, a field with no place and one that is no lane.
    [Fact]
    public void AnyOtherUseHasNoLanes()
    {
        Assert.Null(Cleared(MakePair(2)));
        Assert.Null(Cleared(Value(2), Store(3)));
        Assert.Null(Cleared(Address(2)));
        Assert.Null(Cleared(Address(2), Load(3), StoreField(4, "A")));
        Assert.Null(Cleared(Address(2), Value(3), At(4, CilOperation.Pop)));
        Assert.Null(Cleared(Address(2), Value(3), StoreField(4, "Missing")));
        Assert.Null(Cleared(Address(2), Value(3), StoreField(4, "C")));
    }

    [Fact]
    public void ALocalUsedAfterTheCallHasNoLanes()
    {
        Assert.NotNull(Plan([Address(0), Clear(1)], Value(23)));
        Assert.Null(Plan([Address(0), Clear(1)], Value(23), Address(24)));
    }

    [Fact]
    public void AFieldsValueIsOnePush() =>
        Assert.Equal(
        [
            .. new[]
            {
                CilOperation.LoadLocal, CilOperation.LoadArgument, CilOperation.LoadLocalAddress, CilOperation.LoadArgumentAddress,
                CilOperation.LoadInt32, CilOperation.LoadInt64, CilOperation.LoadFloat32, CilOperation.LoadFloat64,
                CilOperation.LoadVector128, CilOperation.LoadNull,
            }.Order(),
        ], Enum.GetValues<CilOperation>().Distinct()
            .Where(value => Cleared(Address(2), Arg(3, value, 5), StoreField(4, "A")) is not null).Order());

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new TemporaryLanePlanner(null!, new CallsTakeLanes()));
        Assert.Throws<ArgumentNullException>(() => new TemporaryLanePlanner(new FieldPlaces(), null!));
        Assert.Throws<ArgumentNullException>(() => _planner.Plan([.. Passed], 0, 0, 2, null!));
    }

    private TemporaryLanes? Cleared(params CilInstruction[] uses) => Plan([Address(0), Clear(1), .. uses]);

    private TemporaryLanes? Plan(CilInstruction[] before, params CilInstruction[] after) =>
        _planner.Plan([.. before, .. Passed, .. after], 0, before.Length, before.Length + 2, PairShape);
}
