// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.LoopLayouts;

namespace NetWasm.Compiler.Tests.Analysis;

public sealed class FinallyStoredVariableFinderTests
{
    // A store ahead of the handlers, one in each, and one past them: local 0 to 3, and argument 1 beside local 1.
    private static readonly CilMethodBody Stores = Body([], Local(CilOperation.StoreLocal, 0), Local(CilOperation.StoreLocal, 1),
        Local(CilOperation.StoreArgument, 1), Local(CilOperation.LoadLocal, 4), Local(CilOperation.LoadLocalAddress, 5),
        Local(CilOperation.StoreLocal, 2), Local(CilOperation.StoreLocal, 3));

    [Fact]
    public void OnlyWhatAFinallyStoresIsFound() =>
        Assert.Equal([(false, 1), (true, 1)], Find((CilExceptionRegionKind.Finally, 1, 4), (CilExceptionRegionKind.Catch, 5, 1)));

    [Fact]
    public void EachFinallyCountsOneInsideAnotherAndOneThatEndsTheBodyToo()
    {
        Assert.Equal([(false, 1), (false, 2), (true, 1)], Find((CilExceptionRegionKind.Finally, 1, 5), (CilExceptionRegionKind.Finally, 2, 1)));
        Assert.Equal([(false, 0), (false, 3)], Find((CilExceptionRegionKind.Finally, 0, 1), (CilExceptionRegionKind.Finally, 6, 1)));
    }

    [Theory]
    [InlineData(CilExceptionRegionKind.Catch)]
    [InlineData(CilExceptionRegionKind.Fault)]
    public void AnotherHandlerStoresNothingALeaveSkips(CilExceptionRegionKind kind) => Assert.Empty(Find((kind, 0, 7)));

    [Fact]
    public void ABodyWithoutHandlersHasNone() => Assert.Empty(Find());

    [Fact]
    public void ItsServiceAndBodyAreRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new FinallyStoredVariableFinder(null!));
        Assert.Throws<ArgumentNullException>(() => new FinallyStoredVariableFinder(new SlotAccessReader()).Find(null!));
    }

    // Of the instructions from the given ones on, in handlers whose protected blocks do not matter here.
    private static IEnumerable<(bool, int)> Find(params (CilExceptionRegionKind Kind, int First, int Count)[] handlers)
    {
        var rows = Stores.Instructions;
        return new FinallyStoredVariableFinder(new SlotAccessReader()).Find(Stores with
        {
            ExceptionRegions = [.. handlers.Select(handler => new CilExceptionRegion(handler.Kind, 0, 0, rows[handler.First].Offset,
                rows[handler.First + handler.Count - 1].NextOffset - rows[handler.First].Offset, null, null))],
        }).Order();
    }
}
