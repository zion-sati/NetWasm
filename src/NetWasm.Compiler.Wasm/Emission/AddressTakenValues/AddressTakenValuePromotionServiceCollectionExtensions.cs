// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues.ScalarPromotion;

namespace NetWasm.Compiler.Wasm.Emission.AddressTakenValues;

internal static class AddressTakenValuePromotionServiceCollectionExtensions
{
    public static IServiceCollection AddAddressTakenValuePromotion(
        this IServiceCollection services)
    {
        services.TryAddSingleton<IAddressTakenScalarPromotionPlanner>(
            static _ => AddressTakenScalarPromotionPlannerFactory.Create());
        services.TryAddSingleton<IAddressTakenScalarSynchronizationEmitter,
            AddressTakenScalarSynchronizationEmitter>();
        services.TryAddSingleton<IAddressTakenAggregatePromotionPlanner>(static provider =>
            AddressTakenAggregatePromotionPlannerFactory.Create(
                provider.GetRequiredService<IFieldRepository>(),
                provider.GetRequiredService<ITypeDefinitionResolver>(),
                provider.GetRequiredService<IValueLayoutProvider>(),
                provider.GetRequiredService<IInstanceFieldLayoutProvider>()));
        services.TryAddSingleton<IManagedByRefAggregatePromotionPlanner>(static provider =>
            ManagedByRefAggregatePromotionPlannerFactory.Create(
                provider.GetRequiredService<IFieldRepository>(),
                provider.GetRequiredService<ITypeDefinitionResolver>(),
                provider.GetRequiredService<IValueLayoutProvider>(),
                provider.GetRequiredService<IInstanceFieldLayoutProvider>(),
                provider.GetRequiredService<IArgumentSignatureTypeResolver>(),
                provider.GetRequiredService<ICilTypeOperandResolver>(),
                provider.GetRequiredService<IRuntimeIntrinsicRegistry>()));
        services.TryAddSingleton<IManagedByRefAggregateInitializationEmitter,
            ManagedByRefAggregateInitializationEmitter>();
        services.TryAddSingleton<IAddressTakenAggregateProjectionEmitter,
            AddressTakenAggregateProjectionEmitter>();
        services.TryAddSingleton<IAddressTakenAggregateSynchronizationEmitter,
            AddressTakenAggregateSynchronizationEmitter>();
        return services;
    }
}
