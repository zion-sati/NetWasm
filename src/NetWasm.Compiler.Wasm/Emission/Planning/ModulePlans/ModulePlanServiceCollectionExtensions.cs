// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

internal static class ModulePlanServiceCollectionExtensions
{
    public static IServiceCollection AddModulePlanning(this IServiceCollection services)
    {
        services.AddSingleton<ICalledIntrinsicReader, CalledIntrinsicReader>();
        services.AddSingleton<IRuntimeImportSelector, RuntimeImportSelector>();
        services.AddSingleton<IFunctionImportPlacer, FunctionImportPlacer>();
        services.AddSingleton<IManagedDefinitionOrderer, ManagedDefinitionOrderer>();
        services.AddSingleton<IStackTraceFramePlanner, StackTraceFramePlanner>();
        services.AddSingleton<IInvokedDelegateReader, InvokedDelegateReader>();
        services.AddSingleton<IDelegateInvokeFinder, DelegateInvokeFinder>();
        services.AddSingleton<IFunctionIndexAllocator, FunctionIndexAllocator>();
        services.AddSingleton<IInteropConversionBinder, InteropConversionBinder>();
        return services;
    }
}
