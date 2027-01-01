// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.SettledPrograms;

// The optimizer of an analysis that starts from settled bodies.
internal sealed class SettledMethodOptimizerFactory : IManagedMethodOptimizerFactory
{
    public IManagedMethodOptimizer Create(
        IMethodBodyReader methodBodies,
        ITypeRepository types,
        IFieldRepository fields,
        IMethodRepository methods,
        IMethodSpecializer specializer,
        ICalledMethodResolver calledMethods,
        IRuntimeIntrinsicRegistry intrinsics,
        IRunningBodyClassifier runningBodies,
        IMethodSpecializer constantCallFolding,
        IDispatchTargetResolver dispatchTargets,
        IFinalizerResolver finalizers,
        ITypeDefinitionResolver typeDefinitions,
        Loops.IArrayLoopMethodResolver arrayLoopMethods,
        Loops.ISpanLengthResolver spanLengths,
        Loops.IVectorLoopMethodResolver vectorLoopMethods,
        IStaticAccessInitializerClassifier staticInitializers,
        Fusion.IObjectCreationMethodResolver objectCreations,
        ReturnedArguments.IReturnedValueMembersResolver returnedValues,
        IDelegateMethodClassifier delegateMethods,
        WasmOptimizationSettings settings,
        int nativeIntegerSize,
        ImmutableHashSet<EntityKey>? inliningExcludedCallers = null,
        IMembership<(string Caller, string Callee)>? programInlining = null,
        IMethodRewriteRule[]? heldValues = null,
        bool computesLoopFinalValues = false,
        Constants.INonNullBodyFlow? nonNull = null,
        IMethodRewriteRule? unusedCachedDelegates = null,
        Fusion.Guards.ClassTestChoices? classTests = null,
        bool throws = true) => new SettledMethodOptimizer();
}
