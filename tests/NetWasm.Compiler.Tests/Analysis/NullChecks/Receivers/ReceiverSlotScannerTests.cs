// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.NullChecks.Receivers;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.Receivers.ReceiverGraphs;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.Receivers;

public sealed class ReceiverSlotScannerTests
{
    private static (CilOperation, CilOperand?) Use(CilOperation operation, int index) => (operation, new CilOperand.Index(index));

    [Fact]
    public void CollectsExposedSlotsAndStoreCounts()
    {
        var uses = new ReceiverSlotScanner(new AddressTakenVariableFinder()).Scan(Body([
            Use(CilOperation.LoadLocalAddress, 1), Use(CilOperation.LoadArgumentAddress, 2), Use(CilOperation.StoreLocal, 0),
            Use(CilOperation.StoreLocal, 0), Use(CilOperation.StoreArgument, 1), (CilOperation.Return, null)]), thisIsNonNull: true);

        Assert.Equal([(false, 1), (true, 2)], System.Linq.Enumerable.Order(uses.Exposed));
        Assert.Equal(2, uses.StoreCounts[(false, 0)]);
        Assert.Equal(1, uses.StoreCounts[(true, 1)]);
        Assert.True(uses.ThisHolds);
    }

    [Theory]
    [InlineData(CilOperation.Nop, false, false)]
    [InlineData(CilOperation.Nop, true, true)]
    [InlineData(CilOperation.LoadArgumentAddress, true, false)]
    [InlineData(CilOperation.StoreArgument, true, false)]
    public void ThisHoldsOnlyWhileProvenAndNeitherStoredNorExposed(CilOperation change, bool nonNull, bool holds) =>
        Assert.Equal(holds, new ReceiverSlotScanner(new AddressTakenVariableFinder()).Scan(
            Body([change == CilOperation.Nop ? (change, null) : Use(change, 0), (CilOperation.Return, null)]), nonNull).ThisHolds);
}
