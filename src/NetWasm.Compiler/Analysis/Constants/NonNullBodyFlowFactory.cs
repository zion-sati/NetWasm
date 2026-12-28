// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal static class NonNullBodyFlowFactory
{
    public static INonNullBodyFlow Create(IControlFlowGraphBuilder graphs, ITypedStackValidator stacks, ICalledMethodResolver calledMethods) =>
        new RememberingNonNullBodyFlow(
            new NonNullBodyFlow(graphs, stacks, NonNullValueFlowFactory.Create(calledMethods, new StackEffectResolver(calledMethods))),
            new RecentResults<CilMethodBody, NonNullFlow>());
}
