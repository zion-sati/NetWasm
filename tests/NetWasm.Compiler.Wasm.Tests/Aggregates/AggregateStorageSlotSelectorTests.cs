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

public sealed class AggregateStorageSlotSelectorTests
{
    private static string Select(int size, int touches, params (CilOperation Operation, int Offset, int Size)[] accesses)
    {
        var projections = accesses.Select((access, index) => KeyValuePair.Create(index,
            new AddressTakenAggregateProjection(0, access.Offset, access.Size,
                access.Size == 8 ? CliValueKind.I8 : CliValueKind.I4)));
        var operations = accesses.Select((access, index) => (access.Operation, index))
            .ToDictionary(item => item.index, item => item.Operation);
        return string.Join(" ", new AggregateStorageSlotSelector().Select(size, projections, operations, touches)
            .Select(slot => $"{slot.ByteOffset}:{slot.Size}"));
    }

    [Fact]
    public void KeepsLanesAsWideAsTheAccesses()
    {
        Assert.Equal("0:8 8:4", Select(12, 0, (CilOperation.LoadField, 0, 8), (CilOperation.LoadField, 8, 4)));
        Assert.Equal("0:4 4:4", Select(8, 0, (CilOperation.LoadField, 0, 4), (CilOperation.LoadField, 4, 4)));
    }

    [Fact]
    public void SplitsALongIntoIntLanesWhenIntsAreReadOfIt() => Assert.Equal("0:4 4:4",
        Select(8, 0, (CilOperation.LoadField, 0, 4), (CilOperation.LoadField, 4, 4), (CilOperation.StoreField, 0, 8)));

    [Fact]
    public void SplitsALongThatDoesNotStartTheAggregate() => Assert.Equal("0:8 8:4 12:4",
        Select(16, 0, (CilOperation.LoadField, 8, 4), (CilOperation.LoadField, 12, 4), (CilOperation.StoreField, 8, 8)));

    [Fact]
    public void SynchronizationsFavorFewerLanes() => Assert.Equal("0:8", Select(8, 3));

    [Fact]
    public void NothingHasNoLanes() => Assert.Equal("", Select(0, 0));
}
