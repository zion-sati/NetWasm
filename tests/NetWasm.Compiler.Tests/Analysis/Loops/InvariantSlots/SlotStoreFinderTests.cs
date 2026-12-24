// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;
using Xunit;
using static NetWasm.Compiler.Tests.LoopInvariantSlotPlannerTests;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantSlots;

public sealed class SlotStoreFinderTests
{
    [Fact]
    public void GivesEachSlotsStoresInOrder()
    {
        var body = Flow([Arg(0), (CilOperation.StoreArgument, Index(0)), Local(1), (CilOperation.StoreLocal, Index(1)),
            Local(1), (CilOperation.StoreArgument, Index(0)), Ret()]).Graph.MethodBody;

        var finder = new SlotStoreFinder();
        var stores = finder.Find(body.Instructions);

        Assert.Equal(["(False, 1): 3", "(True, 0): 1,5"],
            stores.OrderBy(entry => entry.Key).Select(entry => $"{entry.Key}: {string.Join(",", entry.Value)}"));
    }
}
