// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.NullChecks.Receivers;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.NullChecks.Receivers.ReceiverGraphs;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.NullChecks.Receivers;

public sealed class DominatingStoreProverTests
{
    private static readonly Slot Local = (false, 0);

    // The entry block branches to two returns, at offsets 2 and 3.
    private static int[] Prove(int? storedAt, bool unproven = true)
    {
        var graph = Graph([(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(3)),
            (CilOperation.Return, null), (CilOperation.Return, null)]);
        var stores = new Dictionary<Slot, int>();
        if (storedAt is { } offset) stores[Local] = BlockAt(graph, offset);
        return [.. new DominatingStoreProver(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()))
            .Prove(graph, unproven ? [new UnprovenReceiver(BlockAt(graph, 2), 2, Local)] : [], stores)];
    }

    [Fact]
    public void ProvesALoadTheOneStoreDominates() => Assert.Equal([2], Prove(0));

    [Fact]
    public void ProvesNothingStoredInItsOwnBlockOrBesideIt()
    {
        Assert.Empty(Prove(2));
        Assert.Empty(Prove(3));
    }

    [Fact]
    public void ProvesNothingWithoutBothASingleStoreAndAnAccess()
    {
        Assert.Empty(Prove(null));
        Assert.Empty(Prove(0, unproven: false));
    }

    [Fact]
    public void RequiresTheDominanceAnalyzer() => Assert.Throws<ArgumentNullException>(() => new DominatingStoreProver(null!));
}
