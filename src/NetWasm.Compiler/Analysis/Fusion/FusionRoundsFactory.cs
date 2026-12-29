// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Analysis.AddressTakenValues;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Allocations.BoxedLocals;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.BlockLayout;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Analysis.Fusion.Cleanups;
using NetWasm.Compiler.Analysis.Fusion.Guards;
using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Analysis.StateThreading.Entries;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.Fusion;

internal static class FusionRoundsFactory
{
    // The rounds with fusions after them, each within the budget of instructions, or the rounds alone where it is zero. The
    // trial budget is what one may bring in while what it leaves is worked out.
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
        IDelegateMethodClassifier delegateMethods,
        ITypeRepository types,
        IFieldRepository fieldRepository,
        ITypeDefinitionResolver typeDefinitions,
        IFinalizerResolver finalizers,
        IMethodInitializationTriggerClassifier initializationTriggers,
        IConstantGetterReader getters,
        IObjectCreationMethodResolver creations,
        // Rules for what a method knows of the values an object held, once they are its own.
        IMethodRewriteRule[] heldValues,
        // Sets of rules for a method whose objects are replaced, the preferred one first (FusedBodyRulesFactory).
        IMethodRewriteRule[][] fusedBodies,
        ILocalAddressDereferenceFolder addressFolder,
        INonNullBodyFlow nonNull,
        int budget,
        int trialBudget,
        MadeObjectClassTestPolicy classTests)
    {
        if (budget == 0) return rounds;
        var fields = new AccessedFieldReader(fieldRepository);
        var copies = new ObjectCopyReader();
        var entries = new NonFallthroughEntryFinder();
        var takers = new StackValueTakerFinder(new StackEffectResolver(calledMethods));
        var consumers = new StackValueConsumerFinder(takers);
        var addresses = FieldAddressUseReaderFactory.Create(takers, fields, calledMethods, keptAddresses, typeDefinitions);
        var methods = new ObjectReplacementMethodReader(graphs, stacks, new HandlerInstructionFinder());
        var uses = new LocalUseReader();
        var constructions = new ReplaceableConstructionReader(calledMethods, finalizers, new ConstructorFieldStoreReader(methodBodies,
            calledMethods, initializationTriggers, fields, new ReplaceableFieldClassifier(types), getters));
        var objectLocals = new NewObjectLocalFinder(entries, uses, constructions);
        IMethodRewriteRule[] arrangements =
        [
            new DuplicatedLoadRewriter(entries, new StackEffectResolver(calledMethods), new AddressTakenVariableFinder()),
            new TestedLoadRewriter(new BranchEntryCounter()),
            new LocalCopyRewriter(entries, consumers, uses),
            new StackHeldLoadRewriter(entries, consumers, uses, graphs, stacks, new StackValueOriginAnalysis()),
            new StackHeldObjectRewriter(entries, new StackHoldReader(new StackEffectResolver(calledMethods)), constructions, uses, graphs, stacks,
                new StackValueOriginAnalysis(), new HeldObjectTakerReader(fields, calledMethods)),
            new HeldReferenceRewriter(graphs, dominance, entries, uses, new StoreReachDecider()),
            new NullOrObjectLocalRewriter(new NullOrObjectLocalFinder(
                new NullOrObjectLocalReader(entries, uses, constructions), graphs, dominance, new StoreReachDecider(), new ReachingStores(StoredSlots.LocalsAndTheirStart),
                new MadeWhileHeldDecider()), new HeldObjectCallReader(entries, calledMethods, new ExactTargetResolver(dispatchTargets, methodBodies))),
        ];
        var classifier = new ObjectConsumerClassifier(calledMethods, dispatchTargets, delegateMethods, fields, addresses);
        var nullTests = new ConstantCallFoldingRule(
            new NonNullTestRewriter(nonNull),
            new MethodSpecializer([ConstantBranchFoldingFactory.Create(graphs)]));
        var droppedTypes = new DroppedTypeReadRewriter(nonNull, entries);
        var exactBodies = new ExactArgumentBodyReader(methodBodies, specializer, new MethodSpecializer([nullTests, droppedTypes, .. arrangements]));
        var argumentUses = new ObjectArgumentUseReader(
            exactBodies,
            entries, methods, takers, classifier);
        var summarizer = new ParameterUseSummarizer(argumentUses);
        var exposer = new MethodSpecializer(
        [
            new NewObjectLocalRewriter(entries, constructions),
            new MetObjectLocalRewriter(new MetObjectFinder(entries, objectLocals)),
            new UndisposedObjectRewriter(new UndisposedObjectFinder(uses, objectLocals, entries,
                new EmptyCleanupClassifier(calledMethods, new ExactTargetResolver(dispatchTargets, methodBodies), methodBodies), graphs,
                new ReachingStores(StoredSlots.LocalsAndTheirStart))),
            .. arrangements,
            nullTests,
            new NonNullReceiverCallRewriter(nonNull, calledMethods),
            droppedTypes,
            .. heldValues,
        ]);
        var objectTypes = new ReplaceableObjectTypeReader(constructions, new BoxedStructReader(new NullableTypeResolver()));
        var counter = new ReplaceableObjectCounter(objectTypes);
        var gains = new FusionGainDecider(counter);
        var exposing = new RememberedRounds(new ObjectExposingRounds(rounds, exposer, graphs, stacks));
        var settling = new SettlingRounds(rounds, exposing, graphs, stacks);
        var passages = new ObjectPassageReader(takers, classifier, summarizer, new OpenedCalleeClassifier(argumentUses, summarizer));
        var passed = new RememberedObjectInliner(new PassedObjectInliner(
            new FusionPlanner(
                entries,
                new ReplaceableAllocationFinder(constructions),
                methods,
                new AllocationGrouper(new ObjectLocalFinder(copies)),
                new ObjectFusionPlanner(
                    new ObjectLocalFinder(copies),
                    copies,
                    new ObjectUseReader(consumers, fields, addresses),
                    passages,
                    new DelegatePassageReader(calledMethods, delegateMethods, takers, classifier, passages),
                    new ObjectUseInterruptionDetector(),
                    ObjectFreshnessProverFactory.Create()),
                new PlannedCallMeasurer(resolver, summarizer)),
            new PlannedCallWriter(new ConstructionExpander(creations)),
            new CleanupCallFinder(methodBodies),
            inliner,
            RepeatedCleanupRemoverFactory.Create(graphs, exactBodies, argumentUses, fields,
                new UnsharedObjectVerifier(entries, methods, takers, classifier, passages)),
            settling,
            graphs,
            stacks));
        // A field cleared through its address is a store once it is a local's.
        var finisher = new FusedBodyFinisher(fusedBodies.Select(rules => new MethodSpecializer(
        [
            addressFolder,
            new UnreachedStoreRewriter(graphs, new ReachingStores(StoredSlots.Locals), new AddressTakenVariableFinder()),
            .. rules,
        ])), new FusionSizeDecider(budget));
        var step = new FusionStep(
            exposing,
            settling,
            constructions,
            passed,
            graphs,
            stacks,
            objects,
            gains,
            finisher);
        LeftoverObjectRounds Leftovers(bool isFused) => new(objects, settling, finisher, graphs, stacks, isFused);
        FusionRounds Fusions(int trial, bool isChanged) =>
            new(rounds, step, Leftovers(isFused: false), Leftovers(isFused: true), graphs, stacks, budget, trial, isChanged);
        var filled = new FilledObjectFinder();
        var joins = new JoinedAllocationFinder(objectTypes, filled, objectLocals);
        var splits = new PathSplitFusions(
            Fusions(budget, isChanged: true),
            exposing,
            settling,
            new PassedObjectRounds(passed, constructions, budget),
            new IdleStartPathSplitter(
                new ObjectPathSplitter(
                    graphs,
                    stacks,
                    joins,
                    new JoinedValueUseFinder(new StackEffectResolver(calledMethods), new ValueCarrierClassifier(calledMethods, typeDefinitions)),
                    new PathEndFinder(),
                    new PathLocalFinder(),
                    new PathCopier(),
                    BlockLayoutRewriterFactory.Create(graphs, dominance)),
                new MethodRewriteSequence(
                [
                    IdleStartRewriterFactory.Create(graphs, stacks, new NonThrowingInstructionClassifier(), objectTypes),
                    new JoinedStoreSinker(new BranchEntryCounter()),
                ])),
            graphs,
            stacks);
        var madeObjects = new DelegateObjectFinder(filled);
        var madeThere = new ObjectFactoryCallFinder(calledMethods, new ObjectFactoryClassifier(methodBodies, specializer, objectTypes, madeObjects), graphs, stacks,
            new StackValueOriginAnalysis());
        var madeAnywhere = new ObjectFactoryCallFinder(calledMethods,
            new PassedOnFactoryClassifier(methodBodies, specializer, objectTypes, madeObjects, calledMethods), graphs, stacks, new StackValueOriginAnalysis());
        var factories = new ObjectFactoryRounds(
            Fusions(trialBudget, isChanged: false),
            madeThere,
            new UntriedFactoryCallFinder(madeAnywhere, madeThere),
            madeAnywhere,
            new ReceiverCheckWriter(calledMethods),
            inliner,
            graphs,
            stacks,
            new FactoryGainDecider(objects, counter),
            new SplitPathFusions(Fusions(trialBudget, isChanged: true), splits, graphs, stacks));
        var valueRules = new MethodSpecializer(heldValues);
        var known = new KnownClassRounds(
            new MethodSpecializer([new KnownClassArgumentRewriter(new CopyArgumentTypeReader(), valueRules), new MadeObjectCallRewriter(calledMethods, valueRules)]),
            exposing,
            // What no path of its own could be made for.
            new SettlingRounds(
                new JoinedObjectRounds(factories, graphs, stacks, joins, splits, gains),
                new LeftoverObjectRounds(
                    BoxedLocalRulesFactory.Chosen(graphs, calledMethods, dispatchTargets, methodBodies, typeDefinitions), settling, finisher, graphs, stacks, isFused: false),
                graphs,
                stacks),
            graphs,
            stacks);
        return classTests == MadeObjectClassTestPolicy.Disabled
            ? known
            : new ClassTestRounds(
                known,
                new DeclaredClassCallFinder(
                    calledMethods,
                    typeDefinitions,
                    TypeFactRuleFactory.Analyzer(graphs, stacks, calledMethods, fieldRepository),
                    TypeFactRuleFactory.Reader(calledMethods, typeDefinitions),
                    new ExactTargetResolver(dispatchTargets, methodBodies),
                    new PassedOnFactoryClassifier(methodBodies, specializer, objectTypes, madeObjects, calledMethods)),
                new ClassTestWriter(),
                counter,
                graphs,
                stacks);
    }
}
