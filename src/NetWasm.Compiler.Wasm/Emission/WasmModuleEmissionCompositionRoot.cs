// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Barebones;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.PatchedPrograms;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;
using NetWasm.Extensions.Logging;

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Emission;

/// <summary>
/// Explicit composition root for an emission graph whose repository and layout
/// capabilities are supplied by the compiler pipeline for one module.
/// </summary>
internal static class WasmModuleEmissionCompositionRoot
{
    public static WasmModuleEmissionResult Emit(
        ITypeRepository types,
        ITypeDefinitionResolver typeDefinitions,
        IFieldRepository fields,
        IMethodRepository methods,
        ISymbolFormatter symbols,
        ITypeClassifier typeClassifier,
        IRuntimeIntrinsicRegistry intrinsics,
        ITargetLayout targetLayout,
        IValueLayoutProvider valueLayouts,
        ITypeLayoutProvider typeLayouts,
        IInstanceFieldLayoutProvider instanceFields,
        IStaticFieldLayoutProvider staticFields,
        IStaticDataLayout staticData,
        IMemberDescriptorLayout memberDescriptors,
        IRuntimeObjectLayout runtimeObjects,
        IManagedExceptionObjectProvider exceptionObjects,
        ITypeDescriptorSource typeDescriptors,
        WasmEmissionRequest request,
        ILogger<WasmModuleEmitterFactory> logger,
        IManagedLayoutForkSource? layoutForks,
        int workerCount,
        NetWasm.Compiler.Wasm.ModuleEncoding.IWasmFunctionLimitValidator? functionLimits = null)
    {
        var services = new ServiceCollection();
        if (functionLimits is not null)
            services.AddSingleton(functionLimits);
        services.AddWasmModuleEmission(
            types,
            typeDefinitions,
            fields,
            methods,
            symbols,
            typeClassifier,
            intrinsics,
            targetLayout,
            valueLayouts,
            typeLayouts,
            instanceFields,
            staticFields,
            staticData,
            memberDescriptors,
            runtimeObjects,
            exceptionObjects,
            typeDescriptors,
            logger);
        if (request.Barebones)
        {
            services.UseBarebonesModule();
        }
        if (request.BarebonesExceptions)
        {
            services.UseBarebonesExceptions();
        }
        if (request.PatchReserve != PatchReserve.None)
            services.UsePatchedProgramBodies();
        if (request.CompiledUnits?.Structuring is { } structuring)
            services.AddSingleton(structuring);
        if (layoutForks is not null && (workerCount > 1 || request.CompiledUnits is not null))
        {
            var units = request.CompiledUnits;
            var shared = new ManagedBodySharedCapabilities(
                types, typeDefinitions, fields, methods, symbols,
                typeClassifier, intrinsics, targetLayout, typeLayouts,
                staticFields, staticData, memberDescriptors, runtimeObjects, exceptionObjects,
                typeDescriptors, logger, units)
            {
                Barebones = request.Barebones,
                BarebonesExceptions = request.BarebonesExceptions,
                TakesEdits = request.PatchReserve != PatchReserve.None,
            };
            services.AddSingleton<IManagedBodyWorkerFactory>(
                new ManagedBodyWorkerFactory(shared));
            services.AddSingleton<IManagedBodyBatchEmitterFactory>(provider =>
                new ManagedBodyBatchEmitterFactory(layoutForks, workerCount,
                    provider.GetRequiredService<IManagedBodyWorkerFactory>(), LargeStackWorkRunnerFactory.Shared));
            services.Replace(ServiceDescriptor.Singleton<
                IManagedDefinitionSetAppender,
                ParallelManagedDefinitionSetAppender>());
            services.Replace(ServiceDescriptor.Singleton<
                IConstructedMethodSetAppender,
                ParallelConstructedMethodSetAppender>());
            if (units is not null)
                services.Replace(ServiceDescriptor.Singleton(units));
        }
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
        var target = provider.GetRequiredService<IWasmModuleTargetFactory>()
            .Create(request);
        return provider.GetRequiredService<IWasmModuleEmitter>().Emit(target);
    }
}
