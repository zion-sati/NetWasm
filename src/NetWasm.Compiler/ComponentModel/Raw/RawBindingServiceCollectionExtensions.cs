// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using Microsoft.Extensions.DependencyInjection;

namespace NetWasm.Compiler.ComponentModel.Raw;

internal static class RawBindingServiceCollectionExtensions
{
    public static IServiceCollection AddCompilerRawBindings(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<IRawCanonicalImportIdentityFormatter, RawCanonicalImportIdentityFormatter>();
        services.AddSingleton<IRawCanonicalFunctionLayoutPlanner, RawCanonicalFunctionLayoutPlanner>();
        services.AddSingleton<IRawWitFunctionLayoutBuilder, RawWitFunctionLayoutBuilder>();
        services.AddSingleton<IRawWitImportCatalogBuilder, RawWitImportCatalogBuilder>();
        services.AddSingleton<IRawImportBindingSelector, RawImportBindingSelector>();
        services.AddSingleton<IRawResourceIntrinsicLayoutPlanner, RawResourceIntrinsicLayoutPlanner>();
        services.AddSingleton<IRawPayloadImportNamer, RawPayloadImportNamer>();
        services.AddSingleton<IRawPayloadCoreSignaturePlanner, RawPayloadCoreSignaturePlanner>();
        services.AddSingleton<IRawWitImportLayoutBuilder>(provider => new RawWitImportLayoutBuilder(
        [
            new(typeof(RawWitImportDeclaration.Callable), new RawCallableImportLayoutBuilder(
                provider.GetRequiredService<IRawWitFunctionLayoutBuilder>())),
            new(typeof(RawWitImportDeclaration.Resource), new RawResourceImportLayoutBuilder(
                provider.GetRequiredService<IRawResourceIntrinsicLayoutPlanner>())),
            new(typeof(RawWitImportDeclaration.Payload), new RawPayloadImportLayoutBuilder(
                provider.GetRequiredService<IWitCanonicalTypeResolver>(),
                provider.GetRequiredService<IRawPayloadImportNamer>(),
                provider.GetRequiredService<IRawPayloadCoreSignaturePlanner>())),
        ]));
        services.AddSingleton<IRawWitBindingPlanBuilder, RawWitBindingPlanBuilder>();
        services.AddSingleton<IRawCliCoreSignatureProjector, RawCliCoreSignatureProjector>();
        services.AddSingleton<IRawFinalImportSignatureValidator, RawFinalImportSignatureValidator>();
        services.AddSingleton<IRawAdapterWriter, RawAdapterWriter>();
        services.AddSingleton<IRawModuleInspectionProcess, RawModuleInspectionProcess>();
        services.AddSingleton<IRawModuleInspectionProtocolReader, RawModuleInspectionProtocolReader>();
        services.AddSingleton<RawModuleImportSignatureReader>();
        services.AddSingleton<IWasmFunctionImportReader, WasmFunctionImportReader>();
        // Import sections are read in process; the Node inspection reads the type forms this reader does not model.
        services.AddSingleton<IRawModuleImportSignatureReader>(provider =>
            new WasmBinaryImportSignatureReader(
                provider.GetRequiredService<IWasmFunctionImportReader>(),
                provider.GetRequiredService<RawModuleImportSignatureReader>()));
        services.AddSingleton<IRawCompilerImportDeclarationBuilder, RawCompilerImportDeclarationBuilder>();
        services.AddSingleton<IRawCoreRuntimeImportDeclarationBuilder, RawCoreRuntimeImportDeclarationBuilder>();
        services.AddSingleton<IRawBuildImportSourceValidator,
            RawBuildImportSourceValidator>();
        services.AddSingleton<IRawBuildImportValidator, RawBuildImportValidator>();
        services.AddSingleton<IRawRuntimeBindingPlanner, RawRuntimeBindingPlanner>();
        services.AddSingleton<IRawBindingFunctionProjector, RawBindingFunctionProjector>();
        services.AddSingleton<IWitInterfaceFunctionMerger, WitInterfaceFunctionMerger>();
        services.AddSingleton<IRawDeploymentFunctionProjector,
            RawDeploymentFunctionProjector>();
        return services;
    }
}
