// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal interface IManagedMethodOptimizerFactory
{
    IManagedMethodOptimizer Create(
        IMethodBodyReader methodBodies,
        ITypeRepository types,
        IFieldRepository fields,
        IMethodRepository methods,
        IMethodSpecializer specializer,
        ICalledMethodResolver calledMethods,
        IRuntimeIntrinsicRegistry intrinsics,
        // Whether a method's IL body is what a call of it runs.
        Constants.IRunningBodyClassifier runningBodies,
        IMethodSpecializer constantCallFolding,
        IDispatchTargetResolver dispatchTargets,
        IFinalizerResolver finalizers,
        ITypeDefinitionResolver typeDefinitions,
        Loops.IArrayLoopMethodResolver arrayLoopMethods,
        Loops.ISpanLengthResolver spanLengths,
        Loops.IVectorLoopMethodResolver vectorLoopMethods,
        // Whether a static access may run its type's initializer.
        IStaticAccessInitializerClassifier staticInitializers,
        // The method that creates an object whose constructor the optimizer inlines.
        Fusion.IObjectCreationMethodResolver objectCreations,
        WasmOptimizationSettings settings,
        // The target's native int size, 4 or 8 bytes.
        int nativeIntegerSize,
        // Methods nothing is inlined into, since their functions came out over an engine limit.
        ImmutableHashSet<EntityKey>? inliningExcludedCallers = null,
        // The calls a whole-program reduction chose to inline (FewCallSiteInliningProgramReducer), if any.
        IMembership<(string Caller, string Callee)>? programInlining = null,
        // What a fused method does with the delegates (HeldDelegateRulesFactory) and other objects it holds; needed where objects fuse.
        IMethodRewriteRule[]? heldValues = null,
        // Whether a counted loop that only adds up becomes the values it leaves.
        bool computesLoopFinalValues = false,
        // Tells a delegate's constructor, so that a delegate nothing uses is not made.
        IDelegateMethodClassifier? delegateMethods = null,
        Constants.INonNullBodyFlow? nonNull = null,
        // Drops the caching of a delegate nothing uses (UnusedCachedDelegateRuleFactory).
        IMethodRewriteRule? unusedCachedDelegates = null);
}
