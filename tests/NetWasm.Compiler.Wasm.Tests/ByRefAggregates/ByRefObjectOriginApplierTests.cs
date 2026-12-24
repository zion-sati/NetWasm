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

public sealed class ByRefObjectOriginApplierTests
{
    private static (bool Applied, ByRefOriginScan Scan, string Stack) Apply(
        CilOperation operation, CliTypeIdentity accessed, params ByRefOrigin[][] sets)
    {
        var scan = ByRefFixture.Scan();
        var stack = ByRefFixture.Stack(sets);
        var header = AggregateFixture.Method([AggregateFixture.Aggregate], [[(AggregateFixture.I(7, operation), 0)]]).Header;
        var applied = new ByRefObjectOriginApplier(new Operand(accessed), new AggregateFixture())
            .Apply(scan, header, header.Instructions[0], stack);
        return (applied, scan, Show(stack));
    }

    private static readonly CliTypeIdentity Int = AggregateFixture.IntType;

    [Fact]
    public void HasNoRuleForOtherInstructions() => Assert.False(Apply(CilOperation.Add, Int, [Lane()]).Applied);

    [Theory]
    [InlineData(CilOperation.LoadObject)]
    [InlineData(CilOperation.StoreObject)]
    public void AValueOfTheLanesKindAndSizeThroughItsAddressIsItsProjection(CilOperation operation)
    {
        var result = operation == CilOperation.LoadObject
            ? Apply(operation, Int, [Lane()])
            : Apply(operation, Int, [Lane()], []);

        Assert.True(result.Applied);
        Assert.Equal(operation == CilOperation.LoadObject ? "{}" : "", result.Stack);
        Assert.True(result.Scan.Projections[7].AddressAlreadyProjected);
        Assert.Empty(result.Scan.Rejected);
    }

    [Fact]
    public void AnotherKindOrSizeOrAWholeParameterEscapes()
    {
        Assert.Equal([0], Apply(CilOperation.LoadObject, AggregateFixture.LongType, [Lane()]).Scan.Rejected);
        Assert.Equal([0], Apply(CilOperation.LoadObject, AggregateFixture.Aggregate, [Lane(kind: CliValueKind.ValueType)]).Scan.Rejected);
        Assert.Equal([0], Apply(CilOperation.LoadObject, Int, [Parameter()]).Scan.Rejected);
        Assert.Equal([0, 1], Apply(CilOperation.LoadObject, Int, [Lane(), Lane(1)]).Scan.Rejected.Order());
    }

    [Fact]
    public void AnAccessThroughAnotherAddressProjectsNothing()
    {
        Assert.Equal("{}", Apply(CilOperation.LoadObject, Int).Stack);
        Assert.Empty(Apply(CilOperation.LoadObject, Int, [[]]).Scan.Projections);
        Assert.Empty(Apply(CilOperation.StoreObject, Int, [], []).Scan.Projections);
    }

    [Fact]
    public void AStoredAddressEscapesAndAStoreWithoutItsOperandsLetsWhatIsThereEscape()
    {
        Assert.Equal([1], Apply(CilOperation.StoreObject, Int, [Lane()], [Parameter(1)]).Scan.Rejected);
        var short_ = Apply(CilOperation.StoreObject, Int, [Lane()]);
        Assert.Equal([0], short_.Scan.Rejected);
        Assert.Equal("", short_.Stack);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new ByRefObjectOriginApplier(null!, new AggregateFixture()));
        Assert.Throws<ArgumentNullException>(() => new ByRefObjectOriginApplier(new Operand(Int), null!));
    }

    private sealed class Operand(CliTypeIdentity type) : ICilTypeOperandResolver
    {
        public CliTypeIdentity Resolve(CilInstruction instruction, MethodInstanceModel? methodInstance) => type;
    }
}
