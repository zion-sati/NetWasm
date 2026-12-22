// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Arrays.LoopVersions;

namespace NetWasm.Compiler.Analysis.Arrays;

// A planner with a non-zero read finder also plans the runs whose test lets the copy's reads skip their null checks.
internal static class ArrayLoopVersionPlannerFactory
{
    public static ArrayLoopVersionPlanner Create(
        IArrayLoopInductionAnalyzer induction, IArrayLoopNonZeroReadFinder? nonZeroReads = null)
    {
        var aligner = new OriginStackAligner();
        var tracker = new ValueOriginTracker();
        return new ArrayLoopVersionPlanner(
            induction,
            new AddressTakenLocalFinder(),
            new LoopStoreCounter(),
            new DerivedSumReader(aligner, tracker),
            new LoopCheckScanner(aligner, new LoopCheckCollectorChain(
            [
                new SpanRangeCheckCollector(),
                new CounterCheckCollector(),
                new FixedCheckCollector(),
                new BoundedCheckCollector(),
            ]), tracker),
            new IndexLivenessChecker(),
            new LoopEntryBranchFinder(),
            new ArrayLoopVersionBuilder(nonZeroReads));
    }
}
