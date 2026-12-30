// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.LocalValues;

// The stores that change nothing go first, so that a local loses the ones that would keep its distance from showing.
internal static class LocalValueRulesFactory
{
    public static IMethodRewriteRule[] Create(IControlFlowGraphBuilder graphs, IReadOnlyList<IMethodRewriteRule> unreadCode)
    {
        var methods = new LocalMethodReader(new AddressTakenVariableFinder());
        var stores = new StoredLocalValueReader(new PlainSumSignReader());
        var runner = new HeldValueRunner(stores);
        var flow = new LocalValueFlow(graphs, runner, new HeldValueJoiner());
        return
        [
            new RepeatedStoreRewriter(methods, flow, runner, stores),
            new DerivedLocalRewriter(methods, new DerivedLocalFinder(new LocalLoadReader(flow, runner), new LocalUseReader()), unreadCode),
        ];
    }

    // Reads a count that checked additions keep as the counter it goes along with.
    public static IMethodRewriteRule CreateForCheckedCounters(IControlFlowGraphBuilder graphs, IReadOnlyList<IMethodRewriteRule> unreadCode)
    {
        var runner = new HeldValueRunner(new StoredLocalValueReader(new CheckedSumSignReader(new PlainSumSignReader())));
        return new DerivedLocalRewriter(new LocalMethodReader(new AddressTakenVariableFinder()),
            new CheckedCounterFinder(new DerivedLocalFinder(
                new LocalLoadReader(new LocalValueFlow(graphs, runner, new HeldValueJoiner()), runner), new LocalUseReader())),
            unreadCode);
    }
}
