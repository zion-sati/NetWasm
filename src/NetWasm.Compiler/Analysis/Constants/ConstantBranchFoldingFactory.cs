// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal static class ConstantBranchFoldingFactory
{
    public static ConstantBranchFolding Create(IControlFlowGraphBuilder graphs) =>
        new([
            new StoredParameterLoadForwarder(new StackEffectResolver(OperandCalledMethodResolver.Instance),
                new NonFallthroughEntryFinder()),
            new ConstantBranchThreader(new BranchTargetFinder()),
            new ConstantJoinRewriter(),
            new ConstantBranchRewriter(graphs, new ConstantValueFlow(new StackEffectResolver(OperandCalledMethodResolver.Instance), UnreadStaticArrayLengths.Instance),
                new IntegerComparisonOperationDecider()),
            new FloatConstantBranchRewriter(graphs, new ConstantValueFlow(new StackEffectResolver(OperandCalledMethodResolver.Instance), UnreadStaticArrayLengths.Instance),
                new FloatingConstantReader(), new FloatingComparisonOperationDecider()),
            new ConstantSwitchRewriter(new BranchOperandCounter(), new LoweredSwitchTestReader()),
            new UnreachedRegionRemover(graphs),
            new UnreachableInstructionRewriter(graphs, new UnreachableInstructionEraser()),
            new DeadJumpRewriter(graphs),
        ]);
}
