// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;

internal static class AsyncExportServiceCollectionExtensions
{
    public static IServiceCollection AddAsyncExportEmission(this IServiceCollection services)
    {
        services.AddSingleton<IAsyncExportFramePlanner, AsyncExportFramePlanner>();
        services.AddSingleton<IAsyncExportParameterEmitter, AsyncExportParameterEmitter>();
        services.AddSingleton<IAsyncExportArgumentEmitter, AsyncExportArgumentEmitter>();
        services.AddSingleton<IAsyncExportCallEmitter, AsyncExportCallEmitter>();
        services.AddSingleton<IAsyncExportUnwindEmitter, AsyncExportUnwindEmitter>();
        services.AddSingleton<IAsyncExportHandleEmitter, AsyncExportHandleEmitter>();
        services.AddSingleton<IAsyncExportFinalizerEmitter, AsyncExportFinalizerEmitter>();
        return services;
    }
}
