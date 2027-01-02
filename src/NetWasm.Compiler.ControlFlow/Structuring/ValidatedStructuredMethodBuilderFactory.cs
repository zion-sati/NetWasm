// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow.Structuring.Branching;
using NetWasm.Compiler.ControlFlow.Structuring.ClosedRegions;
using NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;
using Draft = NetWasm.Compiler.ControlFlow.Draft;
using Final = NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Structuring;

public sealed class ValidatedStructuredMethodBuilderFactory : IValidatedStructuredMethodBuilderFactory
{
    private readonly IControlFlowPostDominanceAnalyzer _postDominance;
    private readonly IControlFlowComponentAnalyzer _components;
    private readonly IControlFlowNaturalLoopAnalyzer _naturalLoops;
    private readonly IReachableSetOverlapClassifier _reachableSetOverlaps;
    private readonly ILoopConditionChooser _loopConditions;
    private readonly IDispatcherBoundaryClipper _dispatcherBoundaries;

    public ValidatedStructuredMethodBuilderFactory()
        : this(
            new ControlFlowPostDominanceAnalyzer(new DominatorTreeBuilder()),
            new ControlFlowComponentAnalyzer(),
            new ControlFlowNaturalLoopAnalyzer(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())),
            new ReachableSetOverlapClassifier(),
            new LoopConditionChooser(),
            new DispatcherBoundaryClipper())
    {
    }

    public ValidatedStructuredMethodBuilderFactory(
        IControlFlowPostDominanceAnalyzer postDominance,
        IControlFlowComponentAnalyzer components,
        IControlFlowNaturalLoopAnalyzer naturalLoops,
        IReachableSetOverlapClassifier reachableSetOverlaps,
        ILoopConditionChooser loopConditions,
        IDispatcherBoundaryClipper dispatcherBoundaries)
    {
        _postDominance = postDominance ?? throw new ArgumentNullException(nameof(postDominance));
        _components = components ?? throw new ArgumentNullException(nameof(components));
        _naturalLoops = naturalLoops ?? throw new ArgumentNullException(nameof(naturalLoops));
        _reachableSetOverlaps = reachableSetOverlaps ??
            throw new ArgumentNullException(nameof(reachableSetOverlaps));
        _loopConditions = loopConditions ?? throw new ArgumentNullException(nameof(loopConditions));
        _dispatcherBoundaries = dispatcherBoundaries ??
            throw new ArgumentNullException(nameof(dispatcherBoundaries));
    }

    public IValidatedStructuredMethodBuilder Create(
        BranchPrefixDuplicationPolicy branchPrefixDuplication =
            BranchPrefixDuplicationPolicy.SizeAware,
        DispatcherEliminationPolicy dispatcherElimination =
            DispatcherEliminationPolicy.Disabled)
    {
        var controlFlowProjector = new Final.StructuredControlFlowProjector();
        var distances = new ControlFlowDistanceFinder();
        var postDominators = new ControlFlowPostDominatorFinder(_postDominance);
        var joins = new CommonReachableBlockFinder(postDominators, distances);
        var reachableBlocks = new ReachableBlockFinder(distances);
        var errors = new IrreducibleControlFlowExceptionFactory();
        var conditionalBranches = new CilConditionalBranchClassifier();
        var elseIfChains = ElseIfChainPolicy.For(branchPrefixDuplication);
        var wholeRegionDispatchers = new WholeRegionDispatcherBuilder(conditionalBranches);
        var exceptionAwareDispatcherBlocks = new ExceptionAwareDispatcherBlockSelector();
        var exceptionAwareDispatcherShells = new ExceptionAwareDispatcherShellBuilder(
            wholeRegionDispatchers,
            exceptionAwareDispatcherBlocks,
            new DispatcherLoopIslandSelector());
        var branchOverlaps = new BranchReachabilityOverlapClassifier(reachableBlocks);
        var cycles = new ControlFlowCycleClassifier();
        var subgraphCycles = new ControlFlowSubgraphCycleClassifier(
            _components,
            cycles);
        var branchJoins = new TerminalBranchJoinSelector(new BudgetedBranchJoinSelector(
            new BranchJoinSelector(joins, reachableBlocks, distances, branchOverlaps, subgraphCycles, branchPrefixDuplication),
            new BranchJoinSelector(joins, reachableBlocks, distances, branchOverlaps, subgraphCycles,
                BranchPrefixDuplicationPolicy.Disabled)));
        var domains = new ControlFlowDomainFinder(reachableBlocks, new OutermostFirstExceptionRegionOrderer());
        var exitExtensions = new LoopExitExtensionCollector();
        var exitPartitions = new LoopExitPartitioner(exitExtensions, _reachableSetOverlaps);
        var activeBlockRetention = new LoopActiveBlockRetentionSelector();
        var loopEligibility = new LoopRegionEligibilityClassifier(subgraphCycles);
        var switchChains = new SwitchChainReader();
        var switchTables = new SwitchTablePolicy(16, 16384);
        var entryTargets = new LoopEntryTargetFinder();
        var continuations = new CatchContinuationFinder();
        var enteredProtectedBlocks = new EnteredProtectedBlockFinder();
        var exitJoins = new TerminatingExitJoinFinder(new ExitJoinCandidateRanker(), new ExitJoinPathVerifier());
        var continuationJoins = new ContinuationJoinFinder(new ExitJoinCandidateRanker(), new ExitJoinPathVerifier(),
            new ContinuationJoinVerifier());
        var loops = new SwitchLoopRegionFactory(
            new LoopRegionFactory(
                _reachableSetOverlaps,
                _loopConditions,
                joins,
                reachableBlocks,
                errors,
                exitPartitions,
                new LoopContinueTargetFinder(joins, reachableBlocks),
                loopEligibility,
                exitJoins,
                entryTargets,
                new LoopExitTargetFinder(continuations, enteredProtectedBlocks),
                new LoopLeaveTargetFinder(continuations, enteredProtectedBlocks),
                new GoingOnExitJoinFinder(new SelfContainedWayFinder(), exitJoins),
                branchPrefixDuplication),
            switchChains,
            switchTables,
            joins,
            exitPartitions,
            loopEligibility,
            entryTargets);
        var conditionalArms = new ConditionalArmsReader(new CilConditionalBranchClassifier());
        var conditionalDrafts = new ConditionalDraftBuilder();
        var regionTerminals = new RegionTerminalFinder();
        var reservedBlocks = new ReservedBlockClassifier();
        var closedRegions = new ClosedRegionFinder(reservedBlocks);
        var orderedArms = new OrderedComparisonArmFinder();
        var orderedNesting = new OrderedChainNestingPolicy();
        var structuredControlFlow = new StructuredControlFlowBuilder(
            exceptionAwareDispatcherShells,
            new StructuredSequenceStepChain(
                [
                    // Optimized CIL can start a loop and its enclosing protected
                    // region at the same block. Preserve the exception boundary,
                    // then structure the loop inside its protected body.
                    new ExceptionRegionSequenceStepExecutor(
                        _reachableSetOverlaps,
                        _dispatcherBoundaries,
                        joins,
                        reachableBlocks,
                        new DispatcherFallthroughExitClassifier(),
                        new ContinuationDispatcherBuilder(new ContinuationCodeFinder(), continuationJoins),
                        new ExceptionGroupEntryFinder(),
                        new DispatcherExitFinder(),
                        new DispatcherCodeFinder()),
                    new DispatcherSequenceStepExecutor(
                        new ActiveControlFlowBlockClipper(),
                        activeBlockRetention),
                    new SwitchSequenceStepExecutor(postDominators, switchChains, new SwitchJoinSelector(), switchTables,
                        regionTerminals, reservedBlocks, closedRegions),
                    new BranchingSequenceStepExecutor(
                        conditionalArms,
                        new BranchPlanner(
                            branchJoins,
                            new ReachedDispatcherFinder(reachableBlocks),
                            new DispatcherExitSelector(),
                            joins,
                            branchOverlaps),
                        new BranchDispatcherPlanner(reachableBlocks, joins),
                        new ElseIfChainFinder(conditionalArms, regionTerminals, reservedBlocks, closedRegions),
                        new ElseIfChainStructurer(new ElseIfChainAssembler(elseIfChains, conditionalDrafts, orderedArms, orderedNesting)),
                        conditionalDrafts)]));
        var exceptionContinuations = new ExceptionContinuationGraphProjector(continuations);
        var stateBuilder = new ControlFlowStructuringStateBuilder(
            exceptionContinuations,
            _components,
            _naturalLoops,
            domains,
            loops,
            cycles);
        var labels = new ReducibleControlFlowStructurer(new CilConditionalBranchClassifier(), elseIfChains,
            new IrreducibleCycleSplitter(), orderedArms, orderedNesting);
        var reducibleControlFlow = dispatcherElimination == DispatcherEliminationPolicy.Reducible ? labels : null;
        var dispatcherLabels = reducibleControlFlow is null
            ? null
            : new DispatcherLabeler(new LabeledDispatcherBuilder(
                new DispatcherRangeFinder(new DispatcherExitClassifier(), new SequenceBlockFinder()),
                reducibleControlFlow,
                new DispatcherExitPlacer(),
                new FreeLabelFinder()));
        var ranges = new BlockRangeStructurer(structuredControlFlow, reducibleControlFlow, dispatcherLabels);
        var nestedFlows = new NestedFlowClassifier(new ProtectedPartStartReader(), new TryTreeBuilder(), new PartTransferClassifier());
        var leaveTargets = new NormalLeaveTargetFinder();
        var exceptionGroups = ExceptionGroupStructurerFactory.Create(
            new ExceptionScopeFinder(),
            new LoopContinuationBuilder(ranges),
            nestedFlows,
            ranges,
            leaveTargets,
            new TerminalContinuationFinder(),
            new ContinuationExtentFinder(reachableBlocks));
        var finalValidator = new Final.StructuredMethodValidatorFactory().Create();
        var labeled = LabeledMethodLayoutBuilderFactory.Create(labels, nestedFlows, leaveTargets);
        return new DispatchedLayoutFallbackBuilder(
            new LabeledLayoutFallbackBuilder(
                Builder(new RepeatedLayoutReplacer(Layout(stateBuilder), labeled, new RepeatedProtectedBlockClassifier())),
                Builder(labeled)),
            Builder(Layout(new ScopeDispatcherStateBuilder(exceptionContinuations, domains))));

        StructuredMethodLayoutBuilder Layout(IControlFlowStructuringStateBuilder states) => new(
            states,
            exceptionGroups,
            structuredControlFlow,
            new PlacedExceptionGroupSelector(new Draft.ExceptionGroupCollector()),
            reducibleControlFlow,
            dispatcherLabels);

        ValidatedStructuredMethodBuilder Builder(IStructuredMethodLayoutBuilder layouts) => new(
            layouts,
            new Draft.ExceptionRegionOwnershipProjectorDraft(
                new Draft.ExceptionGroupCollector(),
                new Draft.ExceptionGroupParentMapBuilder(new ExceptionScopeFinder())),
            new Draft.StructuredControlFlowOwnershipResolverDraft(
                new Draft.StructuredControlFlowOccurrenceCollector(),
                new Draft.StructuredControlFlowOwnerSelector(),
                new Draft.StructuredControlFlowOwnershipProjector()),
            new Draft.StructuredControlFlowValidatorDraft(),
            new Final.StructuredMethodCompleter(
                new Final.StructuredMethodDraftAdapter(new Final.StructuredBlockDefinitionFactory(),
                    new global::NetWasm.Compiler.ControlFlow.Draft.ExceptionGroupCollector(),
                    new global::NetWasm.Compiler.ControlFlow.Structured.ExceptionGroupIdAssigner(),
                    new global::NetWasm.Compiler.ControlFlow.Draft.ExceptionGroupParentMapBuilder(
                        new global::NetWasm.Compiler.ControlFlow.Structuring.ExceptionScopeFinder()),
                            controlFlowProjector,
                new Final.StructuredExceptionGroupProjector(controlFlowProjector)),
                new Final.StructuredMethodFactory(finalValidator)));
    }
}
