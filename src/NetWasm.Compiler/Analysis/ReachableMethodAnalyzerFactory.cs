// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Metadata;
using NetWasm.Extensions.Logging;
using NetWasm.Extensions.Logging.Abstractions;

namespace NetWasm.Compiler.Analysis;

internal sealed class ReachableMethodAnalyzerFactory(
    ITypedStackValidatorFactory stackValidators,
    IControlFlowGraphBuilderFactory graphBuilders,
    Arrays.IArrayBoundsCheckEliminatorFactory arrayBounds,
    Arrays.IRepeatedArrayAccessEliminatorFactory repeatedAccesses,
    NullChecks.IObjectNullCheckEliminatorFactory constructedObjects,
    NullChecks.IByRefNullCheckEliminatorFactory byRefNullChecks,
    IIntegerCheckEliminatorFactory integerChecks,
    ILogger<DiagnosticReachableMethodAnalyzer> logger) : IReachableMethodAnalyzerFactory
{
    internal ReachableMethodAnalyzerFactory(
        ITypedStackValidatorFactory stackValidators,
        IControlFlowGraphBuilderFactory graphBuilders,
        Arrays.IArrayBoundsCheckEliminatorFactory arrayBounds,
        Arrays.IRepeatedArrayAccessEliminatorFactory repeatedAccesses,
        NullChecks.IObjectNullCheckEliminatorFactory constructedObjects,
        NullChecks.IByRefNullCheckEliminatorFactory byRefNullChecks,
        IIntegerCheckEliminatorFactory integerChecks) : this(
            stackValidators,
            graphBuilders,
            arrayBounds,
            repeatedAccesses,
            constructedObjects,
            byRefNullChecks,
            integerChecks,
            NullLogger<DiagnosticReachableMethodAnalyzer>.Instance)
    {
    }

    private readonly ITypedStackValidatorFactory _stackValidators = stackValidators ??
        throw new ArgumentNullException(nameof(stackValidators));
    private readonly IControlFlowGraphBuilderFactory _graphBuilders = graphBuilders ??
        throw new ArgumentNullException(nameof(graphBuilders));
    private readonly Arrays.IArrayBoundsCheckEliminatorFactory _arrayBounds = arrayBounds ??
        throw new ArgumentNullException(nameof(arrayBounds));
    private readonly Arrays.IRepeatedArrayAccessEliminatorFactory _repeatedAccesses = repeatedAccesses ??
        throw new ArgumentNullException(nameof(repeatedAccesses));
    private readonly NullChecks.IObjectNullCheckEliminatorFactory _constructedObjects = constructedObjects ??
        throw new ArgumentNullException(nameof(constructedObjects));
    private readonly NullChecks.IByRefNullCheckEliminatorFactory _byRefNullChecks = byRefNullChecks ??
        throw new ArgumentNullException(nameof(byRefNullChecks));
    private readonly IIntegerCheckEliminatorFactory _integerChecks = integerChecks ??
        throw new ArgumentNullException(nameof(integerChecks));
    private readonly ILogger<DiagnosticReachableMethodAnalyzer> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public IReachableMethodAnalyzer Create(
        IMethodBodyReader methodBodies,
        ITypeRepository types,
        ITypeDefinitionResolver typeDefinitions,
        IFieldRepository fields,
        IMethodRepository methods,
        IMethodSpecializer specializer,
        IManagedMethodOptimizer optimizer,
        ICalledMethodResolver calledMethods,
        IRuntimeIntrinsicRegistry intrinsics,
        Loops.IVectorLoopMethodResolver vectorLoopMethods,
        IStaticAccessInitializerClassifier staticInitializers,
        WasmOptimizationSettings settings,
        int nativeIntegerSize,
        IImplicitExceptionDiscovery exceptionDiscovery,
        IReachabilityInstructionAnalyzer instructionAnalyzer,
        Constants.IPureReferenceComparisonClassifier comparisons,
        CalleeFacts.ICallerViewFingerprinter callerViews) =>
        new DiagnosticReachableMethodAnalyzer(
            ReachableMethodAnalyzerComposition.Create(
            methodBodies,
            types,
            fields,
            methods,
            specializer,
            optimizer,
            // A body a whole-program reduction rewrote finds its proofs again.
            CreateProofs(types, fields, methods, calledMethods, intrinsics, vectorLoopMethods, staticInitializers, settings,
                nativeIntegerSize),
            ArrayStoreProverFactory.Create(typeDefinitions, fields, settings),
            exceptionDiscovery,
            _stackValidators,
            _graphBuilders.Create(),
            instructionAnalyzer,
            new TypeSwitches.TypeSwitchPartitioner(
                new TypeSwitches.TypeComparisonSiteFinder(calledMethods,
                    comparisons, new NonFallthroughEntryFinder()),
                new TypeSwitches.ExceptionalDominanceAnalyzer(new DominatorTreeBuilder()),
                new TypeSwitches.TypeComparisonGuardFinder(), new TypeSwitches.TypeSwitchRegionAssigner()),
            MethodContributionComposition.CreateFingerprinter(settings.PatchAppends,
                ReplaceableMethodClassifierFactory.Create(settings.PatchableAssemblies), callerViews, types, fields),
            MethodContributionComposition.CreateItemFingerprinter(settings.PatchAppends, types, fields)),
            _logger, new CompilerDiagnosticProvenanceBinder());

    // The managed optimizer's closing proof passes, from the same factories under the same settings and services: a
    // versioned loop's copy skips the null checks of the span reads its test covers, and a failed test calls the
    // method's loop twin where the settings place versions so, as in the optimizer.
    private MethodBodyProofChain CreateProofs(
        ITypeRepository types,
        IFieldRepository fields,
        IMethodRepository methods,
        ICalledMethodResolver calledMethods,
        IRuntimeIntrinsicRegistry intrinsics,
        Loops.IVectorLoopMethodResolver vectorLoopMethods,
        IStaticAccessInitializerClassifier staticInitializers,
        WasmOptimizationSettings settings,
        int nativeIntegerSize)
    {
        var graphBuilder = _graphBuilders.Create();
        var stackValidator = _stackValidators.Create(types, fields, methods);
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());
        var marks = new VersionMarkReader(intrinsics);
        return new(
            _arrayBounds.Create(graphBuilder, stackValidator, dominance, intrinsics, settings,
                new Arrays.ArrayLoopNonZeroReadServices(calledMethods, intrinsics, vectorLoopMethods)),
            _repeatedAccesses.Create(graphBuilder, stackValidator, dominance, calledMethods,
                new FieldLoadEffectsFactory(calledMethods, new PureAddressCallClassifier(new PureMathCallClassifier(), intrinsics), marks, fields,
                    new FieldStorageClassifier(),
                    new FieldStorePlaceFinder(new FieldDeclaringTypeReader(types, fields),
                        new AddressedTypeReader(fields, new SlotDeclaredTypeReader(new ArgumentTypeReader())), new NonFallthroughEntryFinder(),
                        new StackValueConsumerFinder(new StackValueTakerFinder(new StackEffectResolver(calledMethods)))),
                    staticInitializers, new SlotDeclaredTypeReader(new ArgumentTypeReader()), new AddressTakenVariableFinder()), marks, settings),
            _constructedObjects.Create(graphBuilder, stackValidator, dominance, calledMethods, intrinsics, settings),
            _byRefNullChecks.Create(graphBuilder, stackValidator, dominance, calledMethods, intrinsics, settings, nativeIntegerSize),
            _integerChecks.Create(graphBuilder, stackValidator, calledMethods, intrinsics, settings),
            InitializedStaticAccessProver.Create(graphBuilder, dominance, new StaticFieldAccessClassifier(),
                new StaticFieldOwnerReader(fields), settings));
    }
}
