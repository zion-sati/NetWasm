// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.NativeInterop;
using NetWasm.Compiler.Core.StaticData;
using NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;
using NetWasm.Extensions.Logging;
using NetWasm.Extensions.Logging.Abstractions;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal static class PlanningServiceCollectionExtensions
{
    public static IServiceCollection AddWasmPlanning(this IServiceCollection services)
    {
        services.TryAddSingleton<ILogger>(NullLogger.Instance);
        services.AddSingleton<IEntryPointValidator, EntryPointValidator>();
        services.TryAddSingleton<INativeDeclarationValidator>(static _ => new ReservedImportModuleValidator(new NativeDeclarationValidator()));
        services.TryAddSingleton<INativeCallbackDeclarationValidator,
            NativeCallbackDeclarationValidator>();
        services.TryAddSingleton<INativeAggregateAbiPlanner, NativeAggregateAbiPlanner>();
        services.TryAddSingleton<INativeAbiSignaturePlanner, NativeAbiSignaturePlanner>();
        services.TryAddSingleton<INativeAbiPlanner, NativeAbiPlanner>();
        services.AddSingleton<INativeImportPlanner, NativeImportPlanner>();
        services.AddSingleton<INativeCallSitePlanner, NativeCallSitePlanner>();
        services.AddSingleton<INativeCallbackPlanBuilder, NativeCallbackPlanBuilder>();
        services.AddSingleton<IInteropImportNeedsReader, InteropImportNeedsReader>();
        services.AddSingleton<IInteropImportPlacer, InteropImportPlacer>();
        services.AddSingleton<InteropImportPlanner>();
        services.AddSingleton<IInteropImportPlanner>(provider =>
            provider.GetRequiredService<InteropImportPlanner>());
        services.AddSingleton<IWasmModulePlanInvariantValidator,
            WasmModulePlanInvariantValidator>();
        services.AddSingleton<IFinalizationPlanBuilder, FinalizationPlanBuilder>();
        services.AddModulePlanning();
        services.AddSingleton<WasmModulePlanner>();
        services.AddSingleton<IWasmModulePlanner>(provider =>
            provider.GetRequiredService<WasmModulePlanner>());
        services.AddSingleton<IManagedBoundaryFailureDispositionResolver,
            ManagedBoundaryFailurePolicy>();
        services.AddSingleton<IManagedBoundaryPlanValidator, ManagedBoundaryPlanValidator>();
        services.AddTransient<ManagedBoundaryPlanBuilder>();
        services.AddTransient<IManagedBoundaryPlanBuilder>(provider =>
            provider.GetRequiredService<ManagedBoundaryPlanBuilder>());
        services.AddSingleton<IFilterNamer, FilterNamer>();
        services.AddSingleton<IFilterFuncletPlanner, FilterFuncletPlanner>();
        services.AddSingleton<IExceptionClauseTableEncoder, ExceptionClauseTableEncoder>();
        services.AddSingleton<IStaticDataAllocatorFactory, StaticDataAllocatorFactory>();
        services.AddSingleton<ModuleDataPlanner>();
        services.AddSingleton<IStaticInitializerFailurePlanner, StaticInitializerFailurePlanner>();
        services.AddSingleton<ILibraryAllocationFunctionPlanner, NoLibraryAllocations>();
        services.AddSingleton<IStaticInitializerFunctionPlanner, StaticInitializerFunctionPlanner>();
        services.AddSingleton<IJSImportForwarderPlanner, JSImportForwarderPlanner>();
        services.AddSingleton<IStructuredExceptionGroupKeyFactory, StructuredExceptionGroupKeyFactory>();
        services.AddSingleton<IStackTraceMethodClassifier, StackTraceMethodClassifier>();
        services.AddSingleton<IEditedSymbolPlanner, EditedSymbolPlanner>();
        services.AddSingleton<IMovedLineNamer, MovedLineNamer>();
        services.AddSingleton<ISymbolNamesFactory, SymbolNamesFactory>();
        services.AddSingleton<IStackTraceTableBuilderFactory, StackTraceTableBuilderFactory>();
        services.AddSingleton<IStackTraceMethodPlanBuilder,
            StackTraceMethodPlanBuilder>();
        services.AddSingleton<IStackTraceMethodIdProvider,
            StackTraceMethodIdProvider>();
        services.AddSingleton<IStructuredMethodEmissionPlanner, StructuredMethodEmissionPlanner>();
        services.AddSingleton<IModuleDataPlanner>(provider =>
            provider.GetRequiredService<ModuleDataPlanner>());
        services.AddSingleton<IFunctionNumberer, FunctionNumberer>();
        services.AddSingleton<IFunctionIndexResolverFactory,
            FunctionIndexResolverFactory>();
        services.AddSingleton<IModuleExportCollector, ModuleExportCollector>();
        services.AddSingleton<IModuleExportValidator, ModuleExportValidator>();
        services.AddSingleton<IModuleImportCollector, ModuleImportCollector>();
        services.AddSingleton<IComponentBuiltInImportResolver, ComponentBuiltInImportResolver>();
        services.AddSingleton<ISymbolBuildIdCalculator, SymbolBuildIdCalculator>();
        services.AddSingleton<WasmModuleTargetFactory>();
        services.AddSingleton<IWasmModuleTargetFactory>(provider =>
            provider.GetRequiredService<WasmModuleTargetFactory>());
        services.AddSingleton<ICanonicalAbiTypeFlattener, CanonicalAbiTypeFlattener>();
        services.AddSingleton<ICanonicalAbiSignaturePlanner, CanonicalAbiSignaturePlanner>();
        services.AddSingleton<ICanonicalAbiFunctionTypePlanner,
            CanonicalAbiFunctionTypePlanner>();
        return services;
    }
}
