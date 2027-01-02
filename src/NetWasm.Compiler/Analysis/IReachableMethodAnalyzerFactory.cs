// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal interface IReachableMethodAnalyzerFactory
{
    IReachableMethodAnalyzer Create(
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
        // Whether a static access may run its type's initializer.
        IStaticAccessInitializerClassifier staticInitializers,
        WasmOptimizationSettings settings,
        // The target's native int size, 4 or 8 bytes.
        int nativeIntegerSize,
        IImplicitExceptionDiscovery exceptionDiscovery,
        IReachabilityInstructionAnalyzer instructionAnalyzer,
        Constants.IPureReferenceComparisonClassifier comparisons,
        CalleeFacts.ICallerViewFingerprinter callerViews);
}
