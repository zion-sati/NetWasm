// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DynamicArguments;

internal static class DynamicArgumentServiceCollectionExtensions
{
    public static IServiceCollection AddDynamicArguments(this IServiceCollection services)
    {
        services.AddSingleton<IAcceptedArgumentTypeFinder, AcceptedArgumentTypeFinder>();
        services.AddSingleton<IBoxedTypeIdEmitter, BoxedTypeIdEmitter>();
        services.AddSingleton<IDynamicArgumentCheckEmitter, DynamicArgumentCheckEmitter>();
        services.AddSingleton<IDynamicArgumentLoadEmitter, DynamicArgumentLoadEmitter>();
        return services;
    }
}
