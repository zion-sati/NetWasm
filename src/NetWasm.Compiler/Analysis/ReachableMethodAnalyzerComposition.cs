// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Generations;
using NetWasm.Compiler.Analysis.ReachableMethods;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal static class ReachableMethodAnalyzerComposition
{
    public static IReachableMethodAnalyzer Create(
        IMethodBodyReader methodBodies,
        ITypeRepository types,
        IFieldRepository fields,
        IMethodRepository methods,
        IMethodSpecializer specializer,
        IManagedMethodOptimizer optimizer,
        IMethodBodyProver proofs,
        IArrayStoreProver arrayStores,
        IImplicitExceptionDiscovery exceptionDiscovery,
        ITypedStackValidatorFactory stackValidators,
        IControlFlowGraphBuilder graphBuilder,
        IReachabilityInstructionAnalyzer instructionAnalyzer,
        ITypeSwitchPartitioner typeSwitches) =>
        new ReachableMethodAnalyzer(
            new StartingBodyReader(methodBodies, specializer, new ReoptimizationClassifier()),
            new ReachableBodyOptimizer(
                new ManagedBodyValidator(graphBuilder, stackValidators.Create(types, fields, methods)), optimizer, proofs, new UnreachableCodeEraser(new UnreachableInstructionEraser())),
            typeSwitches,
            new GroupedExceptionFinder(arrayStores, exceptionDiscovery),
            instructionAnalyzer,
            new RemovedConstructionFinder(graphBuilder, typeSwitches, instructionAnalyzer, new UnreachableCodeEraser(new UnreachableInstructionEraser())),
            new TypeSwitchFactsBuilder(),
            new MethodContributionFingerprinter(new YoungConstructorChainReader(), new CollectionReturnPathAnalyzer(), new TypeSwitchGroupFactNamer(),
                new FieldWriteFinder(new ControlTargetFinder()), new UnconditionalSafepointClassifier()));
}
