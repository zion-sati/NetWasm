// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

public interface IWholeProgramAnalyzerFactory
{
    IWholeProgramAnalyzer Create(
        MetadataCompilationSnapshot metadata,
        ITypeRepository typeRepository,
        IFieldRepository fieldRepository,
        IMethodRepository methodRepository,
        ITypeFinder typeFinder,
        ITypeDefinitionResolver typeDefinitions,
        ITypeIdentityResolver typeIdentities,
        IBaseTypeIdentityResolver baseTypeIdentities,
        IImplementedInterfaceResolver implementedInterfaces,
        IMethodBodyReader methodBodies,
        IMethodInstanceResolver methodInstances,
        IMethodImplementationResolver methodImplementations,
        ISymbolFormatter symbols,
        Func<MethodDefinitionModel, JavaScriptAsyncMethodBinding?> javaScriptAsyncBindings,
        IRuntimeIntrinsicRegistry intrinsics,
        WasmOptimizationSettings optimizationSettings,
        PlatformWorldCapabilities world,
        // Methods nothing is inlined into, since their functions came out over an engine limit.
        ImmutableHashSet<EntityKey>? inliningExcludedCallers = null,
        // Run the receiver flow analysis over the final program and attach its report (a diagnostic).
        bool reportsReceiverFlow = false,
        // Audit precise dispatched calls against the analysis's sets, failing fast through this method.
        EntityKey? receiverFlowAuditFailure = null,
        // Check what each reduction round's program build carries over from the last against a fresh build.
        bool verifiesRoundReuse = false,
        // Shuffle each batch of the closure's work by this seed (tests: what depends on arrival order).
        int? closureOrderSeed = null,
        // Fail where code starts that the value sets would leave out (a qualification build).
        bool auditsValueSets = false);

    // The same analyzer, its fact reducers recording their answers in `facts` and held to the answers it holds
    // (IProgramFactRecorder: code splitting's analyses of the program without a piece). An implementation that takes none
    // records none and holds none: a piece analysis then answers for itself, and the whole program's answers say every
    // query stays true.
    internal IWholeProgramAnalyzer Create(
        MetadataCompilationSnapshot metadata,
        ITypeRepository typeRepository,
        IFieldRepository fieldRepository,
        IMethodRepository methodRepository,
        ITypeFinder typeFinder,
        ITypeDefinitionResolver typeDefinitions,
        ITypeIdentityResolver typeIdentities,
        IBaseTypeIdentityResolver baseTypeIdentities,
        IImplementedInterfaceResolver implementedInterfaces,
        IMethodBodyReader methodBodies,
        IMethodInstanceResolver methodInstances,
        IMethodImplementationResolver methodImplementations,
        ISymbolFormatter symbols,
        Func<MethodDefinitionModel, JavaScriptAsyncMethodBinding?> javaScriptAsyncBindings,
        IRuntimeIntrinsicRegistry intrinsics,
        WasmOptimizationSettings optimizationSettings,
        PlatformWorldCapabilities world,
        ImmutableHashSet<EntityKey>? inliningExcludedCallers,
        bool reportsReceiverFlow,
        EntityKey? receiverFlowAuditFailure,
        bool verifiesRoundReuse,
        int? closureOrderSeed,
        bool auditsValueSets,
        IProgramFactRecorder facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        return Create(metadata, typeRepository, fieldRepository, methodRepository, typeFinder, typeDefinitions, typeIdentities,
            baseTypeIdentities, implementedInterfaces, methodBodies, methodInstances, methodImplementations, symbols,
            javaScriptAsyncBindings, intrinsics, optimizationSettings, world, inliningExcludedCallers, reportsReceiverFlow,
            receiverFlowAuditFailure, verifiesRoundReuse, closureOrderSeed, auditsValueSets);
    }
}
