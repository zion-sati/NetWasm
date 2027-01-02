// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal static class ExceptionGroupStructurerFactory
{
    internal static IExceptionGroupStructurer Create(
        IExceptionScopeFinder scopes,
        ILoopContinuationBuilder loopContinuations,
        INestedFlowClassifier nestedFlows,
        IBlockRangeStructurer ranges,
        INormalLeaveTargetFinder leaveTargets,
        ITerminalContinuationFinder terminalContinuations,
        IContinuationExtentFinder continuationExtents)
    {
        var nestedRanges = new NestedGroupRangeStructurer(ranges);
        var returnContinuations = new ReturnContinuationClassifier();
        return new ExceptionGroupStructurer(
            new ExceptionGroupSourceReader(),
            new ExceptionGroupTreeBuilder(new ExceptionGroupParentFinder(), scopes),
            nestedFlows,
            new LoopCrossedPartFinder(),
            new ExceptionGroupLeaveTargetFinder(leaveTargets),
            new ExceptionGroupBuilder(
                new ContinuationBoundaryFinder(),
                new ProtectedPartBuilder(nestedRanges),
                new ContinuationTargetPlanner(new InternalLoopFinder(), continuationExtents),
                new ContinuationJoiner(
                    new ExitJoinCandidateRanker(),
                    new ContinuationBodyVerifier(),
                    new SelfContainedWayFinder(),
                    new NextProtectedBlockWayFinder()),
                new ContinuationBuilder(ranges, loopContinuations, returnContinuations),
                new ContinuationDispatchPlanner(returnContinuations, terminalContinuations, continuationExtents),
                new ExceptionClauseBuilder(nestedRanges)));
    }
}
