// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

internal static class BarebonesServiceCollectionExtensions
{
    // What emits a method's body in a barebones module, for the module's own services and for each worker's.
    public static IServiceCollection UseBarebonesBodies(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.Replace(ServiceDescriptor.Singleton<IImplicitExceptionEmitter, TrappingCheckEmitter>());
        services.Replace(ServiceDescriptor.Singleton<IRuntimeImportResolver, BarebonesRuntimeImports>());
        services.Replace(ServiceDescriptor.Singleton<ICollectingRuntimeImportResolver, NoCollectingImports>());
        services.Replace(ServiceDescriptor.Singleton<IHostCallBoundaryEmitter, BarebonesHostCallBoundaryEmitter>());
        services.Replace(ServiceDescriptor.Singleton<IValueFrameAllocator, StackPointerFrameAllocator>());
        services.Replace(ServiceDescriptor.Singleton<IValueFrameReleaser, StackPointerFrameReleaser>());
        services.Replace(ServiceDescriptor.Singleton<IValueFrameReferenceMapPlanner, UnmappedFrameReferencePlanner>());
        services.Replace(ServiceDescriptor.Singleton<IMethodDefectExceptionFactory>(
            static _ => new RuntimeNeedDiagnosticFactory(new MethodDefectExceptionFactory())));
        return services;
    }

    public static IServiceCollection UseBarebonesModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.UseBarebonesBodies();
        services.Replace(ServiceDescriptor
            .Singleton<IStaticInitializerFunctionEmitter, TrappingStaticInitializerFunctionEmitter>());
        services.Replace(ServiceDescriptor.Singleton<INativeCallbackBoundaryEmitter, BarebonesCallbackBoundaryEmitter>());
        services.AddSingleton<IBarebonesMemoryPlanner, BarebonesMemoryPlanner>();
        services.AddSingleton<IStartFunctionAppender, StartFunctionAppender>();
        services.AddSingleton<INativePointerFunctionAppender, NativePointerFunctionAppender>();
        services.AddSingleton<IFunctionTablePlanner, FunctionTablePlanner>();
        services.Replace(ServiceDescriptor.Singleton<IWasmModuleEmitter, BarebonesModuleEmitter>());
        return services;
    }
}
