// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Delegates;
using NetWasm.Compiler.Analysis.Reachability.Expansion;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Reachability;

internal static class RuntimeReachabilityExpanderFactory
{
    public static IRuntimeReachabilityExpander Create(
        ISharedObjectDispatchResolver sharedObjectDispatch,
        IObjectDispatchSharing objectDispatchSharing,
        IDelegateTypeRecognizer delegateTypes,
        IRuntimeIntrinsicTypeRootPlanner runtimeIntrinsicTypeRoots,
        ISharedArrayTypeOfResolver sharedArrayTypeOf,
        ITypeDefinitionResolver typeDefinitions,
        ITypeIdentityResolver typeIdentities,
        IObjectArrayDelegateAdapterPlanner objectArrayDelegateAdapters,
        IAnalysisStepRecorder steps,
        bool verifies = false)
    {
        var reachedTypes = new ReachedTypeReader(typeIdentities);
        return new RuntimeReachabilityExpander(
            new SharedObjectDispatchExpander(sharedObjectDispatch, objectDispatchSharing),
            new DelegateExceptionExpander(delegateTypes),
            new IntrinsicTypeRootGrower(runtimeIntrinsicTypeRoots, reachedTypes),
            new IntrinsicTypeRootVerifier(runtimeIntrinsicTypeRoots, reachedTypes),
            new IntrinsicTypeRootApplier(delegateTypes, typeDefinitions),
            new SharedArrayRooter(sharedArrayTypeOf),
            new ObjectArrayDelegateAdapterExpander(objectArrayDelegateAdapters, verifies),
            steps,
            verifies);
    }
}
