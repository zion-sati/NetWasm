// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

internal static class IdleStartRewriterFactory
{
    public static IMethodRewriteRule Create(IControlFlowGraphBuilder graphs, ITypedStackValidator stacks, INonThrowingInstructionClassifier quiet, IReplaceableObjectTypeReader objects)
    {
        var targets = new SplitTargetReader();
        // Nothing reads the null before the block any more, and without it the local is the loop's own.
        return new ConstantCallFoldingRule(
            new IdleStartRewriter(graphs, new IdleStartPlanner(stacks,
                [new NullHandlerReader(), new StateHandlerReader(new StateOperationEvaluator(new IntegerComparisonOperationDecider()))], new BusyLocalAnalyzer(), quiet, objects),
                new RegionSplitWriter(new RegionPartWriter(targets), new KeptBlockWriter(targets), new SplitRegionReader(), new CodeLabelResolver())),
            new MethodSpecializer([new UnreachedStoreRewriter(graphs, new ReachingStores(StoredSlots.Locals), new AddressTakenVariableFinder())]));
    }
}
