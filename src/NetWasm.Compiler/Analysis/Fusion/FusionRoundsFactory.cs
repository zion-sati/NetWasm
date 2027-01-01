// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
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
using NetWasm.Compiler.Analysis.Fusion.Queries;
using NetWasm.Compiler.Analysis.Fusion.ReusedLocals;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.FieldLocals;
using NetWasm.Compiler.Analysis.ReceiverFlow;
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
        // Whether to open only what pays in the size modes: constructors that do more than fill their object only in methods with a
        // loop, and none of the queries for which their budget is too small.
        bool opensSparingly,
        ClassTestChoices? classTests)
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
        var classes = new ReplaceableClassReader(calledMethods, finalizers);
        var constructions = new ReplaceableConstructionReader(classes, new ConstructorFieldStoreReader(methodBodies,
            calledMethods, initializationTriggers, fields, new ReplaceableFieldClassifier(types), getters));
        var objectLocals = new NewObjectLocalFinder(entries, uses, constructions);
        var holds = new StackHoldReader(new StackEffectResolver(calledMethods));
        StackHeldObjectRewriter ObjectsOnTheStack(IObjectLoadFinder loads) => new(
            entries, holds, loads, graphs, stacks, new StackValueOriginAnalysis(),
            new HeldObjectTakerReader(fields, calledMethods));
        var duplicates = new DuplicatedLoadRewriter(entries, new StackEffectResolver(calledMethods), new AddressTakenVariableFinder());
        var newLocals = new NewObjectLocalRewriter(entries, constructions);
        IMethodRewriteRule[] arrangements =
        [
            duplicates,
            new TestedLoadRewriter(new BranchEntryCounter()),
            new LocalCopyRewriter(entries, consumers, uses),
            new StackHeldLoadRewriter(entries, consumers, uses, graphs, stacks, new StackValueOriginAnalysis()),
            ObjectsOnTheStack(new NewObjectLoadFinder(uses, constructions)),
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
        var exactBodies = new ExactArgumentBodyReader(methodBodies, specializer, new MethodSpecializer([nullTests, droppedTypes, ObjectsOnTheStack(new ArgumentLoadFinder()), .. arrangements]));
        var argumentUses = new ObjectArgumentUseReader(
            exactBodies,
            entries, methods, takers, classifier);
        var summarizer = new ParameterUseSummarizer(argumentUses);
        var exposer = new MethodSpecializer(
        [
            newLocals,
            new ReusedLocalRewriter(graphs, uses, new ReachingStores(StoredSlots.LocalsAndTheirStart), new ObjectStoreFinder(constructions), new StoreWebFinder()),
            new MetObjectLocalRewriter(new MetObjectFinder(entries, objectLocals)),
            new UndisposedObjectRewriter(new UndisposedObjectFinder(uses, objectLocals, entries,
                new EmptyCleanupClassifier(calledMethods, new ExactTargetResolver(dispatchTargets, methodBodies), methodBodies), graphs,
                new ReachingStores(StoredSlots.LocalsAndTheirStart), new StoreWebFinder())),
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
        var constructing = new PlannedCallWriter(new ConstructionExpander(creations));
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
            constructing,
            new CleanupCallFinder(methodBodies),
            inliner,
            RepeatedCleanupRemoverFactory.Create(graphs, exactBodies, argumentUses, fields,
                new UnsharedObjectVerifier(entries, methods, takers, classifier, passages)),
            settling,
            graphs,
            stacks));
        // A field cleared through its address is a store once it is a local's.
        ImmutableArray<IMethodSpecializer> finishing =
        [
            .. fusedBodies.Select(rules => new MethodSpecializer(
            [
                addressFolder,
                new UnreachedStoreRewriter(graphs, new ReachingStores(StoredSlots.Locals), new AddressTakenVariableFinder()),
                .. rules,
            ])),
        ];
        FusedBodyFinisher Finisher(int queries) => new(finishing, new FusionSizeDecider(budget * queries));
        LeftoverObjectRounds Leftovers(IFusedBodyFinisher finisher, bool isFused) => new(objects, settling, finisher, graphs, stacks, isFused);
        FusionRounds Fusions(IInliningRounds first, IPassedObjectInliner opened, int queries, bool isChanged)
        {
            var finisher = Finisher(queries);
            var step = new FusionStep(exposing, settling, constructions, opened, graphs, stacks, objects, gains, finisher);
            return new(first, step, Leftovers(finisher, isFused: false), Leftovers(finisher, isFused: true), graphs, stacks, budget * queries, trialBudget * queries, isChanged);
        }

        var filled = new FilledObjectFinder();
        var joins = new JoinedAllocationFinder(objectTypes, filled, objectLocals);
        var paths = new AllocationPathCopier(
            new JoinedValueUseFinder(new StackEffectResolver(calledMethods), new ValueCarrierClassifier(calledMethods, typeDefinitions)),
            new PathEndFinder(),
            new PathLocalFinder(),
            new PathCopier(new ReturnTailReader()));
        var layout = BlockLayoutRewriterFactory.Create(graphs, dominance);
        var starts = new MethodRewriteSequence(
        [
            IdleStartRewriterFactory.Create(graphs, stacks, new NonThrowingInstructionClassifier(), objectTypes),
            new JoinedStoreSinker(new BranchEntryCounter()),
        ]);
        PathSplitFusions Splits(ImmutableArray<ImmutableHashSet<int>> owners, IPassedObjectInliner opened) => new(
            Fusions(rounds, opened, owners.Length, isChanged: true),
            exposing,
            settling,
            new PassedObjectRounds(opened, constructions, trialBudget * owners.Length),
            new IdleStartPathSplitter(new ObjectPathSplitter(graphs, stacks, joins, paths, layout, owners), starts),
            graphs,
            stacks);
        var madeObjects = new DelegateObjectFinder(filled);
        var working = new WorkingConstructorReader(classes, objectTypes, initializationTriggers, summarizer);
        var fillers = new ObjectFactoryClassifier(methodBodies, specializer, objectTypes, madeObjects);
        var madeThere = new ObjectFactoryCallFinder(calledMethods, fillers, graphs, stacks, new StackValueOriginAnalysis());
        var madeWithWork = new ObjectFactoryCallFinder(calledMethods, new WorkingObjectFactoryClassifier(fillers, methodBodies, specializer, entries, working),
            graphs, stacks, new StackValueOriginAnalysis());
        var madeAnywhere = new ObjectFactoryCallFinder(calledMethods,
            new PassedOnFactoryClassifier(methodBodies, specializer, objectTypes, madeObjects, calledMethods), graphs, stacks, new StackValueOriginAnalysis());
        var made = new MadeObjectReader(objectTypes);
        var staying = new StayingObjectReader(entries, methods, holds, takers, classifier, passages);
        var constructed = new WorkingConstructionReader(working, staying);
        var promises = new BroughtObjectPromiseReader(made, new MethodRewriteSequence([newLocals, duplicates]), staying);
        var constructionOpener = new ConstructionOpener(working, constructing);
        var opener = new ConstructingCallOpener(new CallOpener(new ReceiverCheckWriter(calledMethods), inliner, graphs, stacks), constructed, constructionOpener);
        QueryFusionPass Opening(IQueryCallReader calls, ICallOpener opening, IQueryPromiseReader promised) => new(
            calls,
            new BatchFuser(
                opening,
                new ObjectFlowOwnerFinder(calledMethods, graphs, stacks, new StackValueOriginAnalysis(), uses),
                promised,
                new FusionAttemptsFactory(
                    (owners, opened) => new SplitPathFusions(
                        Fusions(rounds, opened, owners.Length, isChanged: true), Splits(owners, opened), graphs, stacks),
                    passed, budget),
                new BroughtObjectGainReader(objects, made)));
        // Calls that only pass on what another call makes come after the others, and those whose objects take more than filling, such as
        // ToList's, after both: a query over such an object goes first.
        // The second pass reads the first's calls too: what it opens may hold one the first has not seen, as in SkipLast. The size modes
        // leave the test for a source with a count a call there, so its loop stays behind the source's interface.
        var factories = new QueryFusionRounds(
            new MadeObjectRounds(
                rounds, constructions, made => Fusions(new SettledRounds(), passed, made, isChanged: false), graphs, stacks),
            [
                Opening(new FactoryCallReader(madeThere), opener, promises),
                Opening(new FactoryCallReader(opensSparingly ? new UntriedFactoryCallFinder(madeAnywhere, madeThere) : madeAnywhere), new PassedOnCallOpener(opener, madeAnywhere), promises),
                Opening(new FactoryCallReader(new UntriedFactoryCallFinder(madeWithWork, madeThere)), opener, promises),
                Opening(opensSparingly ? new LoopingMethodCallReader(constructed) : constructed, constructionOpener, new EveryQueryPromiseReader()),
            ]);
        var joined = new QueryFusionRounds(
            factories,
            [
                new QueryFusionPass(
                    new JoinedObjectReader(graphs, stacks, joins),
                    new BatchFuser(new OpenedCalls(), new CallLineOwnerFinder(), new EveryQueryPromiseReader(), new FusionAttemptsFactory(Splits, passed, budget), new RemovedObjectGainReader(made))),
            ]);
        var valueRules = new MethodSpecializer(heldValues);
        var known = new KnownClassRounds(
            new MethodSpecializer([new KnownClassArgumentRewriter(new CopyArgumentTypeReader(), valueRules), new MadeObjectCallRewriter(calledMethods, valueRules)]),
            exposing,
            // What no path of its own could be made for.
            new SettlingRounds(
                joined,
                new LeftoverObjectRounds(
                    BoxedLocalRulesFactory.Chosen(graphs, calledMethods, dispatchTargets, methodBodies, typeDefinitions), settling, Finisher(1), graphs, stacks, isFused: false),
                graphs,
                stacks),
            graphs,
            stacks);
        return classTests is null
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
                classTests,
                new ReceiverDependentCallClassifier(),
                new ClassTestWriter(),
                counter,
                graphs,
                stacks);
    }
}
