// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.Allocation;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.ArrayStores;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

internal static class BarebonesServiceCollectionExtensions
{
    // What emits a method's body in a barebones module, for the module's own services and for each worker's.
    public static IServiceCollection UseBarebonesBodies(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.Replace(ServiceDescriptor.Singleton<IImplicitExceptionEmitter, TrappingCheckEmitter>());
        services.Replace(ServiceDescriptor.Singleton<IRuntimeImportResolver, BarebonesRuntimeImports>());
        services.Replace(ServiceDescriptor.Singleton<IObjectAllocationCallEmitter, LibraryObjectAllocationCallEmitter>());
        services.Replace(ServiceDescriptor.Singleton<IArrayAllocationCallEmitter, LibraryArrayAllocationCallEmitter>());
        services.Replace(ServiceDescriptor.Singleton<IAllocationFailureCheckEmitter, NoAllocationFailureCheck>());
        services.Replace(ServiceDescriptor.Singleton<IArrayStoreTypeTestEmitter, ListedArrayStoreTypeTest>());
        services.Replace(ServiceDescriptor.Singleton<INativeDeclarationValidator, NativeDeclarationValidator>());
        services.Replace(ServiceDescriptor.Singleton<ICollectingRuntimeImportResolver, NoCollectingImports>());
        services.Replace(ServiceDescriptor.Singleton<IHostCallBoundaryEmitter, BarebonesHostCallBoundaryEmitter>());
        services.Replace(ServiceDescriptor.Singleton<IProtectedCodeThrowClassifier, NoProtectedCodeThrows>());
        services.Replace(ServiceDescriptor.Singleton<IValueFrameAllocator, StackPointerFrameAllocator>());
        services.Replace(ServiceDescriptor.Singleton<IValueFrameReleaser, StackPointerFrameReleaser>());
        services.AddSingleton<IFixedStackBlockFinder, FixedStackBlockFinder>();
        services.AddSingleton<ValueFrameLayoutPlanner>();
        services.Replace(ServiceDescriptor.Singleton<IValueFrameLayoutPlanner>(static provider => new FixedStackBlockPlanner(
            provider.GetRequiredService<ValueFrameLayoutPlanner>(), provider.GetRequiredService<IFixedStackBlockFinder>())));
        services.Replace(ServiceDescriptor.Singleton<IValueFrameReferenceMapPlanner, UnmappedFrameReferencePlanner>());
        services.Replace(ServiceDescriptor.Singleton<IMethodDefectExceptionFactory>(
            static _ => new RuntimeNeedDiagnosticFactory(new MethodDefectExceptionFactory())));
        return services;
    }

    // What UseBarebonesBodies gives a program without a throw, for one with a throw.
    public static IServiceCollection UseBarebonesExceptions(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<IHandlerThrowClassifier, HandlersThrowsAndCallsThrow>();
        services.Replace(ServiceDescriptor.Singleton<IProtectedCodeThrowClassifier, ThrowsAndCallsThrow>());
        services.Replace(ServiceDescriptor.Singleton<IThrowEmitter, TaggedThrowEmitter>());
        services.Replace(ServiceDescriptor.Singleton<IThrownRegionEmitter, BarebonesThrownRegionEmitter>());
        services.Replace(ServiceDescriptor.Singleton<IStaticConstructorCallEmitter, StoppingStaticConstructorCallEmitter>());
        services.Replace(ServiceDescriptor.Singleton<ILandingPadRestoreEmitter, StackPointerRestoreEmitter>());
        return services;
    }

    public static IServiceCollection UseBarebonesModule(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.UseBarebonesBodies();
        services.Replace(ServiceDescriptor
            .Singleton<IStaticInitializerFunctionEmitter, TrappingStaticInitializerFunctionEmitter>());
        services.AddSingleton<IStaticConstructorCallEmitter, StaticConstructorCallEmitter>();
        services.Replace(ServiceDescriptor.Singleton<IStaticInitializerFailurePlanner, NoStaticInitializerFailures>());
        services.Replace(ServiceDescriptor.Singleton<ILibraryAllocationFunctionPlanner, LibraryAllocationFunctionPlanner>());
        services.Replace(ServiceDescriptor.Singleton<INativeCallbackBoundaryEmitter, BarebonesCallbackBoundaryEmitter>());
        services.AddSingleton<IBarebonesMemoryPlanner, BarebonesMemoryPlanner>();
        services.AddSingleton<IStartFunctionAppender, StartFunctionAppender>();
        services.AddSingleton<INativePointerFunctionAppender, NativePointerFunctionAppender>();
        services.AddSingleton<IFunctionTablePlanner, FunctionTablePlanner>();
        services.Replace(ServiceDescriptor.Singleton<IWasmModuleEmitter, BarebonesModuleEmitter>());
        return services;
    }
}
