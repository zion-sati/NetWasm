// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Optimization;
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
        var branchJoins = new TerminalBranchJoinSelector(new BranchJoinSelector(
            joins,
            reachableBlocks,
            distances,
            branchOverlaps,
            subgraphCycles,
            branchPrefixDuplication));
        var domains = new ControlFlowDomainFinder(reachableBlocks, new OutermostFirstExceptionRegionOrderer());
        var exitExtensions = new LoopExitExtensionCollector();
        var exitPartitions = new LoopExitPartitioner(exitExtensions, _reachableSetOverlaps);
        var activeBlockRetention = new LoopActiveBlockRetentionSelector();
        var loopEligibility = new LoopRegionEligibilityClassifier(subgraphCycles);
        var switchChains = new SwitchChainReader();
        var switchTables = new SwitchTablePolicy(16, 16384);
        var entryTargets = new LoopEntryTargetFinder();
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
                new TerminatingExitJoinFinder(),
                entryTargets,
                branchPrefixDuplication),
            switchChains,
            switchTables,
            joins,
            exitPartitions,
            loopEligibility,
            entryTargets);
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
                        new ContinuationDispatcherBuilder(reachableBlocks)),
                    new DispatcherSequenceStepExecutor(
                        new ActiveControlFlowBlockClipper(),
                        activeBlockRetention),
                    new SwitchSequenceStepExecutor(postDominators, switchChains, new SwitchJoinSelector(), switchTables),
                    new BranchingSequenceStepExecutor(
                        joins,
                        reachableBlocks,
                        branchJoins,
                        branchOverlaps,
                        new DispatcherExitSelector(),
                        elseIfChains)]));
        var stateBuilder = new ControlFlowStructuringStateBuilder(
            new ExceptionContinuationGraphProjector(),
            _components,
            _naturalLoops,
            domains,
            loops,
            cycles);
        var reducibleControlFlow = dispatcherElimination == DispatcherEliminationPolicy.Reducible
            ? new ReducibleControlFlowStructurer(new CilConditionalBranchClassifier(), elseIfChains,
                new IrreducibleCycleSplitter())
            : null;
        var ranges = new BlockRangeStructurer(structuredControlFlow, reducibleControlFlow);
        var exceptionGroups = new ExceptionGroupStructurer(
            new ExceptionScopeFinder(),
            new LoopContinuationBuilder(ranges),
            new NestedFlowClassifier(),
            ranges,
            new NormalLeaveTargetFinder(),
            new TerminalContinuationFinder(),
            new ContinuationExtentFinder(reachableBlocks));
        var finalValidator = new Final.StructuredMethodValidator(
            new Final.StructuredInstructionContractValidator(),
            new Final.StructuredBlockOwnershipValidator(),
            new Final.StructuredTargetValidator(),
            new Final.StructuredExceptionValidator(),
            new Final.StructuredStackContractValidator(),
            new Final.StructuredEdgeValidator());
        return new ValidatedStructuredMethodBuilder(
            stateBuilder,
            exceptionGroups,
            structuredControlFlow,
            new PlacedExceptionGroupSelector(new Draft.ExceptionGroupCollector()),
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
                new Final.StructuredMethodFactory(finalValidator)),
            reducibleControlFlow);
    }
}
