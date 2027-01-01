// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;

namespace NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;

internal static class StructLaneServiceCollectionExtensions
{
    public static IServiceCollection AddStructLanes(this IServiceCollection services)
    {
        services.TryAddSingleton<ILanePreservationClassifier, LanePreservationClassifier>();
        services.TryAddSingleton<ILocalReferenceReader, LocalReferenceReader>();
        services.TryAddSingleton<ILaneAccessReader, LaneAccessReader>();
        services.TryAddSingleton<IReturnedLaneAccessPlanner, ReturnedLaneAccessPlanner>();
        services.TryAddSingleton<IReturnedLaneFinder, ReturnedLaneFinder>();
        services.TryAddSingleton<ICallResultReadPlanner, CallResultReadPlanner>();
        services.TryAddSingleton<ICallResultLaneFinder, CallResultLaneFinder>();
        services.TryAddSingleton<IArgumentProducerFinder, ArgumentProducerFinder>();
        services.TryAddSingleton<ITemporaryLanePlanner, TemporaryLanePlanner>();
        services.TryAddSingleton<IArgumentLaneFinder, ArgumentLaneFinder>();
        services.TryAddSingleton<IWholeStoreTypeReader, WholeStoreTypeReader>();
        services.TryAddSingleton<ICallResultStoreFinder, CallResultStoreFinder>();
        services.TryAddSingleton<IReturnedCallFinder, ReturnedCallFinder>();
        services.TryAddSingleton<IStructLanePlanner, StructLanePlanner>();
        return services;
    }
}
