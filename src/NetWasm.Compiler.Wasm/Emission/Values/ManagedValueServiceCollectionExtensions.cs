// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.GarbageCollection;
using NetWasm.Compiler.Wasm.Emission.Values.AggregateAnalysis;

namespace NetWasm.Compiler.Wasm.Emission.Values;

internal static class ManagedValueServiceCollectionExtensions
{
    public static IServiceCollection AddManagedValuePlanning(
        this IServiceCollection services)
    {
        services.AddSingleton<IRootSlotAllocator, RootSlotAllocator>();
        services.AddSingleton<IManagedAggregateStorageFinder, ManagedAggregateStorageFinder>();
        services.AddSingleton<IManagedAggregateRootObligationRecorder, ManagedAggregateRootObligationRecorder>();
        services.AddSingleton<IManagedAggregateFieldResolver, ManagedAggregateFieldResolver>();
        services.AddSingleton<IManagedAggregateFieldAddressResolver, ManagedAggregateFieldAddressResolver>();
        services.AddSingleton<IManagedAggregateFieldAccessRecorder, ManagedAggregateFieldAccessRecorder>();
        services.AddSingleton<IManagedAggregateObjectAccessRecorder, ManagedAggregateObjectAccessRecorder>();
        services.AddSingleton<IManagedAggregateClearRecorder, ManagedAggregateClearRecorder>();
        services.AddSingleton<IManagedAggregateCallEffectApplier, ManagedAggregateCallEffectApplier>();
        services.AddSingleton<IManagedAggregateInstructionTransfer, ManagedAggregateInstructionTransfer>();
        services.AddSingleton<IManagedAggregateProducedValueCounter, ManagedAggregateProducedValueCounter>();
        services.AddSingleton<IManagedAggregateOutgoingKindReader, ManagedAggregateOutgoingKindReader>();
        services.AddSingleton<IManagedAggregateBlockExitTransfer, ManagedAggregateBlockExitTransfer>();
        services.AddSingleton<IManagedAggregateBlockTransfer, ManagedAggregateBlockTransfer>();
        services.AddSingleton<IStructuredLoopDepthMeasurer, StructuredLoopDepthMeasurer>();
        services.AddSingleton<IUnamortizedAggregateStoreRejector, UnamortizedAggregateStoreRejector>();
        services.AddSingleton<IManagedAggregateValueAnalyzer,
            ManagedAggregateValueAnalyzer>();
        services.AddSingleton<IAggregateSsaGraphBuilder, AggregateSsaGraphBuilder>();
        services.AddSingleton<IAggregateSsaStorageSelector, AggregateSsaStorageSelector>();
        services.AddSingleton<IAggregateSsaInputCollector, AggregateSsaInputCollector>();
        services.AddSingleton<IAggregateSsaLivenessFinder, AggregateSsaLivenessFinder>();
        services.AddSingleton<IAggregateSsaValueNumberer, AggregateSsaValueNumberer>();
        services.AddSingleton<IAggregateSsaStateSolver, AggregateSsaStateSolver>();
        services.AddSingleton<IAggregateSsaUsePlanner, AggregateSsaUsePlanner>();
        services.AddSingleton<IAggregateSsaPhiDrafter, AggregateSsaPhiDrafter>();
        services.AddSingleton<IAggregateSsaPhiSimplifier, AggregateSsaPhiSimplifier>();
        services.AddSingleton<IAggregateSsaEdgeCopyFinder, AggregateSsaEdgeCopyFinder>();
        services.AddSingleton<IAggregateSsaHeldStoreElider, AggregateSsaHeldStoreElider>();
        services.AddSingleton<IAggregateSsaPlanAssembler, AggregateSsaPlanAssembler>();
        services.AddSingleton<IManagedAggregateSsaPlanner,
            ManagedAggregateSsaPlanner>();
        services.AddSingleton<IManagedAggregateRootMapProjector,
            ManagedAggregateRootMapProjector>();
        services.AddSingleton<IManagedMethodValuePlanBuilder,
            ManagedMethodValuePlanBuilder>();
        services.AddSingleton<IManagedAggregateValueInitializer,
            ManagedAggregateValueInitializer>();
        services.AddSingleton<IManagedAggregateValueInstructionEmitter,
            ManagedAggregateValueInstructionEmitter>();
        services.AddSingleton<IManagedAggregateValueReloadEmitter,
            ManagedAggregateValueReloadEmitter>();
        return services;
    }
}
