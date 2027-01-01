// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Loops.FallingIndexes;

internal static class FallingIndexRulesFactory
{
    public static IMethodRewriteRule Create(IControlFlowGraphBuilder graphs, bool enabled) =>
        enabled
            ? new FallingIndexCheckRewriter(new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new RoslynLoopFinder(),
                new DescendingCounterConditionReader(new StandaloneExpressionClassifier(), CounterUpdateReaderFactory.FallingBeforeCondition()),
                new FallingIndexStartReader(), new AddressTakenVariableFinder(), Constants.ConstantBranchFoldingFactory.Create(graphs))
            : new MethodRewriteSequence([]);
}
