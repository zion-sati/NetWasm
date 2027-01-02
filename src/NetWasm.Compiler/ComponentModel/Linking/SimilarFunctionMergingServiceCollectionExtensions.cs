// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.SimilarFunctions;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.ComponentModel.Linking;

internal static class SimilarFunctionMergingServiceCollectionExtensions
{
    public static IServiceCollection AddCompilerSimilarFunctionMerging(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<IWasmFunctionTypeReader, WasmFunctionTypeReader>();
        services.AddSingleton<IWasmFunctionShapeReader, WasmFunctionShapeReader>();
        services.AddSingleton<IWasmSimilarFunctionFinder, WasmSimilarFunctionFinder>();
        services.AddSingleton<IWasmFunctionLengthReader, WasmFunctionLengthReader>();
        services.AddSingleton<IWasmLoopCallReader, WasmLoopCallReader>();
        services.AddSingleton<IWasmSharedCopySelector, WasmSharedCopySelector>();
        services.AddSingleton<IWasmSharedFunctionPlanner, WasmSharedFunctionPlanner>();
        services.AddSingleton<IWasmReferenceTypesReader, WasmReferenceTypesReader>();
        services.AddSingleton<IWasmSharedFunctionTablePlacer, WasmSharedFunctionTablePlacer>();
        services.AddSingleton<IWasmSharedFunctionProfitability, WasmSharedFunctionProfitability>();
        services.AddSingleton<IWasmSharedFunctionSlotPlanner, WasmSharedFunctionSlotPlanner>();
        services.AddSingleton<IWasmSharedFunctionTypePlanner, WasmSharedFunctionTypePlanner>();
        services.AddSingleton<IWasmSharedBodyWriter, WasmSharedBodyWriter>();
        services.AddSingleton<IWasmForwardingBodyWriter, WasmForwardingBodyWriter>();
        services.AddSingleton<IWasmFunctionAdditionWriter, WasmFunctionAdditionWriter>();
        services.AddSingleton<IWasmSimilarFunctionMerger, WasmSimilarFunctionMerger>();
        services.AddSingleton<IWasmCoreModuleSimilarFunctionEditor, WasmCoreModuleSimilarFunctionEditor>();
        return services;
    }
}
