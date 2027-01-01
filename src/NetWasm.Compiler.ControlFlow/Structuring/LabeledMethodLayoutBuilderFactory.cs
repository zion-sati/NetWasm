// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal static class LabeledMethodLayoutBuilderFactory
{
    internal static LabeledMethodLayoutBuilder Create(
        IReducibleControlFlowStructurer labels,
        INestedFlowClassifier nestedFlows,
        INormalLeaveTargetFinder leaveTargets)
    {
        var ranges = new LabeledRangeStructurer(labels);
        return new(
            new ExceptionGroupStructurer(
                new ExceptionGroupSourceReader(),
                new ExceptionGroupTreeBuilder(new ExceptionGroupParentFinder(), new ExceptionScopeFinder()),
                nestedFlows,
                new LoopCrossedPartFinder(),
                new ExceptionGroupLeaveTargetFinder(leaveTargets),
                new LabeledExceptionGroupBuilder(ranges, new ExceptionClauseBuilder(ranges))),
            ranges,
            new ExceptionGroupCollector());
    }
}
