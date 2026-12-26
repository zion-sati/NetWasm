// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.Fusion;

internal static class FusionRoundsFactory
{
    // The rounds with fusions after them, each within the budget of instructions, or the rounds alone where it is zero.
    public static IInliningRounds Create(
        IInliningRounds rounds,
        IManagedMethodInliner inliner,
        IManagedInliningResolver resolver,
        INonEscapingAllocationReplacer objects,
        IControlFlowGraphBuilder graphs,
        ITypedStackValidator stacks,
        IControlFlowDominanceAnalyzer dominance,
        ICalleeMethodBodyReader methodBodies,
        ICalleeKeptAddressReader keptAddresses,
        IMethodSpecializer specializer,
        ICalledMethodResolver calledMethods,
        IDispatchTargetResolver dispatchTargets,
        ITypeRepository types,
        IFieldRepository fieldRepository,
        ITypeDefinitionResolver typeDefinitions,
        IFinalizerResolver finalizers,
        IMethodInitializationTriggerClassifier initializationTriggers,
        IConstantGetterReader getters,
        // Rules for what a method knows of the values an object held, once they are its own.
        IMethodRewriteRule[] heldValues,
        // Rules for a method whose objects are replaced (FusedBodyRulesFactory).
        IMethodRewriteRule[] fusedBodies,
        ILocalAddressDereferenceFolder addressFolder,
        int budget)
    {
        if (budget == 0) return rounds;
        var fields = new AccessedFieldReader(fieldRepository);
        var copies = new ObjectCopyReader();
        var merger = new ObjectFreshnessMerger();
        var entries = new NonFallthroughEntryFinder();
        var consumers = new StackValueConsumerFinder(new StackEffectResolver(calledMethods));
        var addresses = new FieldAddressUseReader(consumers, fields, calledMethods, keptAddresses, typeDefinitions);
        var methods = new ObjectReplacementMethodReader(graphs, stacks, new HandlerInstructionFinder());
        var uses = new LocalUseReader();
        IMethodRewriteRule[] arrangements =
        [
            new DuplicatedLoadRewriter(entries, new StackEffectResolver(calledMethods), new AddressTakenVariableFinder()),
            new LocalCopyRewriter(entries, consumers, uses),
            new StackHeldLoadRewriter(entries, consumers, uses, graphs, stacks, new StackValueOriginAnalysis()),
            new StackHeldReceiverRewriter(entries, consumers, uses, graphs, stacks, new StackValueOriginAnalysis(), fields),
            new HeldReferenceRewriter(graphs, dominance, entries, uses, new StoreReachDecider()),
        ];
        var classifier = new ObjectConsumerClassifier(calledMethods, dispatchTargets, fields, addresses);
        var nonNull = new NonNullBodyFlow(graphs, stacks, NonNullValueFlowFactory.Create(calledMethods, new StackEffectResolver(calledMethods)));
        var nullTests = new ConstantCallFoldingRule(
            new NonNullTestRewriter(nonNull),
            new MethodSpecializer([ConstantBranchFoldingFactory.Create(graphs)]));
        var droppedTypes = new DroppedTypeReadRewriter(nonNull, entries);
        var argumentUses = new ObjectArgumentUseReader(
            new ExactArgumentBodyReader(methodBodies, specializer, new MethodSpecializer([nullTests, droppedTypes, .. arrangements])),
            entries, methods, consumers, classifier);
        var summarizer = new ParameterUseSummarizer(argumentUses);
        var constructions = new ReplaceableConstructionReader(calledMethods, finalizers, new ConstructorFieldStoreReader(methodBodies,
            calledMethods, initializationTriggers, fields, new ReplaceableFieldClassifier(types), getters));
        var exposer = new MethodSpecializer(
        [
            new NewObjectLocalRewriter(entries, constructions),
            .. arrangements,
            nullTests,
            new NonNullReceiverCallRewriter(nonNull, calledMethods),
            droppedTypes,
            .. heldValues,
        ]);
        var counter = new ReplaceableObjectCounter(constructions);
        var exposing = new ObjectExposingRounds(rounds, exposer, graphs, stacks);
        var fusions = new FusionRounds(
            rounds,
            exposing,
            constructions,
            new FusionPlanner(
                entries,
                new ReplaceableAllocationFinder(constructions),
                methods,
                new ObjectFusionPlanner(
                    new ObjectLocalFinder(copies),
                    copies,
                    new ObjectUseReader(consumers, fields, addresses),
                    new ObjectPassageReader(consumers, classifier, summarizer, new OpenedCalleeClassifier(argumentUses, summarizer)),
                    new ObjectUseInterruptionDetector(),
                    new ObjectFreshnessProver(new BlockFreshnessReader(merger),
                        new ObjectFreshnessTransfer(new HandlerFreshnessRecorder(merger)), merger)),
                new PlannedCallMeasurer(resolver, summarizer),
                budget),
            new PlannedCallWriter(),
            inliner,
            graphs,
            stacks,
            objects,
            new FusionGainDecider(counter),
            // A field cleared through its address is a store once it is a local's.
            new MethodSpecializer(
            [
                addressFolder,
                new UnreachedStoreRewriter(graphs, new ReachingStores(StoredSlots.Locals), new AddressTakenVariableFinder()),
                .. fusedBodies,
            ]));
        return new ObjectFactoryRounds(
            fusions,
            new ObjectFactoryCallFinder(calledMethods, new ObjectFactoryClassifier(methodBodies, specializer, constructions), graphs, stacks,
                new StackValueOriginAnalysis()),
            new ReceiverCheckWriter(calledMethods),
            inliner,
            graphs,
            stacks,
            new FactoryGainDecider(objects, counter),
            new SplitPathFusions(
                fusions,
                exposing,
                new ObjectPathSplitter(
                    graphs,
                    stacks,
                    new JoinedAllocationFinder(constructions),
                    new JoinedValueUseFinder(new StackEffectResolver(calledMethods), new ValueCarrierClassifier(calledMethods, typeDefinitions)),
                    new PathEndFinder(),
                    new PathLocalFinder(),
                    new PathCopier()),
                graphs,
                stacks));
    }
}
