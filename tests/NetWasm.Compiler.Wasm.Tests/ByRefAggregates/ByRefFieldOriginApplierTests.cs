// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.IntermediateRepresentation.Calls;
using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Tests.Aggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Aggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ByRefAggregates;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.Origins;
using static NetWasm.Compiler.Wasm.Tests.Aggregates.AggregateFixture;

namespace NetWasm.Compiler.Wasm.Tests.ByRefAggregates;

using static ByRefFixture;

public sealed class ByRefFieldOriginApplierTests
{
    private static (bool Applied, ByRefOriginScan Scan, string Stack) Apply(
        CilOperation operation, AggregateFieldProjection? field, params ByRefOrigin[][] sets)
    {
        var scan = ByRefFixture.Scan();
        var stack = ByRefFixture.Stack(sets);
        var applied = new ByRefFieldOriginApplier(new Reader(field)).Apply(scan, AggregateFixture.I(7, operation), stack);
        return (applied, scan, Show(stack));
    }

    private static readonly AggregateFieldProjection Field = new(4, 4, CliValueKind.I4);

    [Fact]
    public void HasNoRuleForOtherInstructions() => Assert.False(Apply(CilOperation.Add, Field, [Parameter()]).Applied);

    [Fact]
    public void AFieldLoadOrStoreOfAParameterIsItsLane()
    {
        var load = Apply(CilOperation.LoadField, Field, [Parameter()]);
        Assert.Equal("{}", load.Stack);
        Assert.Equal(new(0, 4, 4, CliValueKind.I4, false), load.Scan.Projections[7]);

        var store = Apply(CilOperation.StoreField, Field, [Parameter()], []);
        Assert.Equal("", store.Stack);
        Assert.Equal(new(0, 4, 4, CliValueKind.I4, false), store.Scan.Projections[7]);
        Assert.Empty(store.Scan.Rejected);
    }

    [Fact]
    public void AFieldAddressOfAParameterIsItsLanesAddress()
    {
        var address = Apply(CilOperation.LoadFieldAddress, Field, [Parameter()]);

        Assert.Equal("{0*}", address.Stack);
        Assert.Empty(address.Scan.Projections);
        Assert.Equal("{}", Apply(CilOperation.LoadFieldAddress, Field, []).Stack);
    }

    [Fact]
    public void AnAccessThroughAnythingElseProjectsNothing()
    {
        Assert.Equal("{}", Apply(CilOperation.LoadField, Field).Stack);
        var other = Apply(CilOperation.LoadField, Field, [[]]);
        Assert.Empty(other.Scan.Projections);
        Assert.Empty(other.Scan.Rejected);
    }

    [Fact]
    public void AnAccessThatIsNoLaneLetsTheParameterEscape()
    {
        Assert.Equal([0], Apply(CilOperation.LoadField, null, [Parameter()]).Scan.Rejected);
        Assert.Equal([0], Apply(CilOperation.LoadField, Field, [Lane()]).Scan.Rejected);
        Assert.Equal([0, 1], Apply(CilOperation.LoadField, Field, [Parameter(), Parameter(1)]).Scan.Rejected.Order());
        Assert.Equal([3], Apply(CilOperation.LoadField, Field, [Parameter(3)]).Scan.Rejected);
    }

    [Fact]
    public void AStoredAddressEscapesAndAStoreWithoutItsOperandsLetsWhatIsThereEscape()
    {
        Assert.Equal([1], Apply(CilOperation.StoreField, Field, [Parameter()], [Parameter(1)]).Scan.Rejected);
        var short_ = Apply(CilOperation.StoreField, Field, [Parameter()]);
        Assert.Equal([0], short_.Scan.Rejected);
        Assert.Equal("", short_.Stack);
    }

    [Fact]
    public void AScanNeedsItsCandidates() => Assert.Throws<ArgumentNullException>(() => new ByRefOriginScan(null!));

    [Fact]
    public void RejectsAMissingReader() => Assert.Throws<ArgumentNullException>(() => new ByRefFieldOriginApplier(null!));

    private sealed class Reader(AggregateFieldProjection? field) : IAggregateFieldProjectionReader
    {
        public AggregateFieldProjection? Read(CliTypeIdentity aggregate, CilOperand operand) => field;
    }
}
