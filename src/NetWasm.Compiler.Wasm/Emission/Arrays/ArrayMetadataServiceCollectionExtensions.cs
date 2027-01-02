// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.ExactArrayStores;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

internal static class ArrayMetadataServiceCollectionExtensions
{
    public static IServiceCollection AddArrayMetadataCaching(this IServiceCollection services)
    {
        services.AddSingleton<IVersionMarkReader, VersionMarkReader>();
        services.AddSingleton<IArrayAccessOriginCollector, ArrayAccessOriginCollector>();
        services.AddSingleton<IRepeatedCodeReader, RepeatedCodeReader>();
        services.AddSingleton<ILoopArrayReadFinder, LoopArrayReadFinder>();
        services.AddSingleton<IRepeatedArrayStoreFinder, RepeatedArrayStoreFinder>();
        services.AddSingleton<IArrayMetadataCachingPlanner, ArrayMetadataCachingPlanner>();
        services.AddSingleton<IArrayLengthRunPlanner, ArrayLengthRunPlanner>();
        services.AddSingleton<ISoleRuntimeTypeClassifier, SoleRuntimeTypeClassifier>();
        services.AddSingleton<IExactElementTypeProver, ExactElementTypeProver>();
        services.AddSingleton<IPushedSlotReader, PushedSlotReader>();
        services.AddSingleton<IExactSlotTransfer, ExactSlotTransfer>();
        services.AddSingleton<IInstructionSuccessorFinder, InstructionSuccessorFinder>();
        services.AddSingleton<IExactArrayStateSolver, ExactArrayStateSolver>();
        services.AddSingleton<IExactArrayStoreAnalysis, ExactArrayStoreAnalysis>();
        services.AddSingleton<IArrayStoreCheckPlanner, ArrayStoreCheckPlanner>();
        services.AddSingleton<IArrayFirstAccessFinder, ArrayFirstAccessFinder>();
        services.AddSingleton<IArrayLoopEntryReadFinder, ArrayLoopEntryReadFinder>();
        services.AddSingleton<IArrayMetadataReadEmitter, ArrayMetadataReadEmitter>();
        services.AddSingleton<IArrayFirstAccessEmitter, ArrayFirstAccessEmitter>();
        services.AddSingleton<IArrayMetadataSnapshotEmitter, ArrayMetadataSnapshotEmitter>();
        services.AddSingleton<IHeldArraySnapshotFinder>(provider =>
            new HeldArraySnapshotFinder(new LastingCallClassifier(
                CallingInstructionClassifier.Instance, provider.GetRequiredService<IRuntimeIntrinsicRegistry>())));
        services.AddSingleton<IArrayLoopEntrySnapshotPlanner, ArrayLoopEntrySnapshotPlanner>();
        services.AddSingleton<IArrayLoopEntrySnapshotEmitter, ArrayLoopEntrySnapshotEmitter>();
        services.AddSingleton<IArrayLoopEntryNullCheckEmitter, ArrayLoopEntryNullCheckEmitter>();
        services.AddSingleton<IArrayElementAddressEmitter, ArrayElementAddressEmitter>();
        return services;
    }
}
