// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

internal static class RegionEntryThreaderFactory
{
    // Threads a method's states, those its handlers use too, and takes protected blocks apart where that settles one.
    public static RegionEntryThreader Create(IControlFlowGraphBuilder graphs, ITypedStackValidator stacks, IControlFlowDominanceAnalyzer dominance,
        ICalledMethodResolver calledMethods, INonThrowingInstructionClassifier quiet, int growth)
    {
        var targets = new SplitTargetReader();
        return new(graphs,
            new RegionEntrySplitPlanner(new EntryTestFinder(quiet),
                new RegionPartFinder(new ExceptionalDominanceAnalyzer(new DominatorTreeBuilder()), quiet), stacks, growth),
            new RegionSplitWriter(new RegionPartWriter(targets), new KeptBlockWriter(targets), new SplitRegionReader(), new CodeLabelResolver()),
            LocalStateThreaderFactory.Create(graphs, dominance, calledMethods, growth, new NoHandledLocals(),
                new StateCountingStoreFinder(new CountingStoreFinder())));
    }
}
