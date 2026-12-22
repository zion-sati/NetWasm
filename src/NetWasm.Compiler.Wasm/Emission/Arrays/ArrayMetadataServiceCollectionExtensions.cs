// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.ExactArrayStores;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

internal static class ArrayMetadataServiceCollectionExtensions
{
    public static IServiceCollection AddArrayMetadataCaching(this IServiceCollection services)
    {
        services.AddSingleton<IVersionMarkReader, VersionMarkReader>();
        services.AddSingleton<IArrayAccessOriginCollector, ArrayAccessOriginCollector>();
        services.AddSingleton<IArrayMetadataCachingPlanner, ArrayMetadataCachingPlanner>();
        services.AddSingleton<IArrayLengthRunPlanner, ArrayLengthRunPlanner>();
        services.AddSingleton<IExactElementTypeProver, ExactElementTypeProver>();
        services.AddSingleton<IExactArrayPushProver, ExactArrayPushProver>();
        services.AddSingleton<IExactSlotTransfer, ExactSlotTransfer>();
        services.AddSingleton<IInstructionSuccessorFinder, InstructionSuccessorFinder>();
        services.AddSingleton<IExactArrayStateSolver, ExactArrayStateSolver>();
        services.AddSingleton<IExactArrayStoreAnalysis, ExactArrayStoreAnalysis>();
        services.AddSingleton<IArrayStoreCheckPlanner, ArrayStoreCheckPlanner>();
        services.AddSingleton<IArrayMetadataSnapshotEmitter, ArrayMetadataSnapshotEmitter>();
        services.AddSingleton<IArrayLoopEntryNullCheckEmitter, ArrayLoopEntryNullCheckEmitter>();
        services.AddSingleton<IArrayElementAddressEmitter, ArrayElementAddressEmitter>();
        return services;
    }
}
