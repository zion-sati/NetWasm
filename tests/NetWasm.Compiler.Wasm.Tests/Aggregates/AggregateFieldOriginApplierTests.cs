// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
using static NetWasm.Compiler.Wasm.Tests.Aggregates.AggregateFixture;

namespace NetWasm.Compiler.Wasm.Tests.Aggregates;

public sealed class AggregateFieldOriginApplierTests
{
    private static AddressOriginScan Scan() => new(new Dictionary<int, CliTypeIdentity> { [0] = Aggregate, [1] = Aggregate });

    private static (bool Applied, AddressOriginScan Scan, string Stack) Apply(
        CilOperation operation, AggregateFieldProjection? field, params int[][] stack)
    {
        var scan = Scan();
        var origins = Addresses(stack);
        var applied = new AggregateFieldOriginApplier(new Reader(field)).Apply(scan, I(7, operation), origins);
        return (applied, scan, Show(origins));
    }

    private static readonly AggregateFieldProjection Lane = new(4, 4, CliValueKind.I4);

    [Fact]
    public void HasNoRuleForOtherInstructions()
    {
        var result = Apply(CilOperation.Add, Lane, [0]);

        Assert.False(result.Applied);
        Assert.Equal("{0}", result.Stack);
    }

    [Theory]
    [InlineData(CilOperation.LoadField)]
    [InlineData(CilOperation.StoreField)]
    public void RecordsTheLaneAnAccessThroughOneLocalsAddressReads(CilOperation operation)
    {
        var result = operation == CilOperation.LoadField
            ? Apply(operation, Lane, [], [1])
            : Apply(operation, Lane, [], [1], []);

        Assert.True(result.Applied);
        Assert.Equal(operation == CilOperation.LoadField ? "{},{}" : "{}", result.Stack);
        Assert.Equal(new AddressTakenAggregateProjection(1, 4, 4, CliValueKind.I4), result.Scan.Projections[7]);
        Assert.Empty(result.Scan.Rejected);
    }

    [Fact]
    public void LeavesAccessesThroughOtherValuesAlone()
    {
        var load = Apply(CilOperation.LoadField, Lane, [0], []);
        Assert.Equal("{0},{}", load.Stack);
        Assert.Empty(load.Scan.Projections);

        var empty = Apply(CilOperation.LoadField, Lane);
        Assert.True(empty.Applied);
        Assert.Equal("", empty.Stack);

        var store = Apply(CilOperation.StoreField, Lane, [], []);
        Assert.Equal("", store.Stack);
        Assert.Empty(store.Scan.Projections);
    }

    [Fact]
    public void AnAccessThatIsNoLaneOrMayBeEitherOfTwoLocalsLetsThemEscape()
    {
        Assert.Equal([0], Apply(CilOperation.LoadField, null, [0]).Scan.Rejected);
        Assert.Equal([0, 1], Apply(CilOperation.LoadField, Lane, [0, 1]).Scan.Rejected.Order());
        Assert.Equal([0], Apply(CilOperation.StoreField, null, [0], []).Scan.Rejected);
    }

    [Fact]
    public void AStoredAddressEscapes()
    {
        var result = Apply(CilOperation.StoreField, Lane, [0], [1]);

        Assert.Equal([1], result.Scan.Rejected);
        Assert.Equal(0, result.Scan.Projections[7].LocalIndex);
    }

    [Fact]
    public void AStoreWithoutItsOperandsLetsWhatIsThereEscape()
    {
        var result = Apply(CilOperation.StoreField, Lane, [1]);

        Assert.Equal([1], result.Scan.Rejected);
        Assert.Equal("", result.Stack);
    }

    [Fact]
    public void RejectsAMissingReader() => Assert.Throws<ArgumentNullException>(() => new AggregateFieldOriginApplier(null!));

    private sealed class Reader(AggregateFieldProjection? field) : IAggregateFieldProjectionReader
    {
        public AggregateFieldProjection? Read(CliTypeIdentity aggregate, CilOperand operand) => field;
    }
}
