// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressLifetimes;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Analysis.Loops.FlagVersioning;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Allocations.BoxedLocals;

internal static class BoxedLocalRulesFactory
{
    public static IMethodRewriteRule[] Create(
        ICalledMethodResolver calledMethods,
        IDispatchTargetResolver dispatchTargets,
        ICalleeMethodBodyReader methodBodies,
        ITypeDefinitionResolver typeDefinitions,
        INonNullBodyFlow nonNull)
    {
        var boxes = new BoxedStructReader(new NullableTypeResolver());
        var entries = new NonFallthroughEntryFinder();
        var uses = new LocalUseReader();
        return
        [
            new PassedBoxRewriter(boxes, entries, uses),
            new BoxStoreRewriter(boxes, entries),
            new CopiedBoxRewriter(boxes, entries, uses),
            new BoxedLocalRewriter(new BoxedLocalFinder(Reader(calledMethods, dispatchTargets, methodBodies, typeDefinitions, boxes), entries, uses, nonNull)),
        ];
    }

    // For a box one path makes where another has an object of its own. Splitting the paths comes first, as it asks nothing.
    public static INonEscapingAllocationReplacer Chosen(
        IControlFlowGraphBuilder graphs,
        ICalledMethodResolver calledMethods,
        IDispatchTargetResolver dispatchTargets,
        ICalleeMethodBodyReader methodBodies,
        ITypeDefinitionResolver typeDefinitions)
    {
        var boxes = new BoxedStructReader(new NullableTypeResolver());
        var uses = new LocalUseReader();
        return new StoredBoxReplacer(
            new MethodRewriteSequence(
            [
                new JoinedCopyRewriter(new BranchEntryCounter()),
                new PassingLocalRewriter(new NonFallthroughEntryFinder(), uses),
                new JoinedBoxStoreRewriter(boxes, new BranchEntryCounter()),
            ]),
            new ChosenBoxRewriter(new ChosenBoxFinder(Reader(calledMethods, dispatchTargets, methodBodies, typeDefinitions, boxes), new NonFallthroughEntryFinder(), uses)),
            new MethodRewriteSequence(
            [
                // Which box there is may be known all through a loop.
                ConstantBranchFoldingFactory.Create(graphs),
                new FlagLoopVersioner(new FlagLocalFinder(new NonFallthroughEntryFinder(), uses), new VersionedLoopFinder(new JumpEnteredLoopFinder()),
                    ArrayLoopVersioner.LoopInstructionBudget),
            ]));
    }

    private static BoxedLocalReader Reader(
        ICalledMethodResolver calledMethods,
        IDispatchTargetResolver dispatchTargets,
        ICalleeMethodBodyReader methodBodies,
        ITypeDefinitionResolver typeDefinitions,
        BoxedStructReader boxes) =>
        new(calledMethods, new ReceiverReferenceClassifier(new AddressCarrierClassifier(typeDefinitions)), boxes, new ExactTargetResolver(dispatchTargets, methodBodies));
}
