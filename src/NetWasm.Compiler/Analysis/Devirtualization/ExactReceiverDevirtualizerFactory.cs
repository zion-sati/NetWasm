// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Devirtualization;

internal static class ExactReceiverDevirtualizerFactory
{
    public static IExactReceiverDevirtualizer Create(
        ICalledMethodResolver calledMethods,
        IDispatchTargetResolver dispatchTargets,
        ICalleeMethodBodyReader methodBodies,
        IFieldRepository fields,
        IControlFlowGraphBuilder graphs,
        ITypedStackValidator stacks,
        IControlFlowDominanceAnalyzer dominance,
        ISlotDeclaredTypeReader slotTypes,
        bool enabled)
    {
        var constrained = new ConstrainedReadRecognizer(calledMethods);
        var declared = new DeclaredArrayTypeReader(fields);
        var pushed = new PushedArrayTypeReader(declared, new ReturnedArrayTypeReader(methodBodies, declared, new NonFallthroughEntryFinder()), slotTypes);
        return new ExactReceiverDevirtualizer(calledMethods, graphs, stacks, dominance, constrained, pushed,
            new ExactAllocationLocalFinder(constrained), new ArrayLocalFinder(pushed),
            new ExactReceiverTypeReader(pushed, new StoreReachDecider()), new ExactTargetResolver(dispatchTargets, methodBodies),
            new ArrayMethodResolver(dispatchTargets), enabled);
    }
}
