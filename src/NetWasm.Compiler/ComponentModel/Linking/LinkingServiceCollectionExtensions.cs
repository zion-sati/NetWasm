// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Debugging;
using NetWasm.Compiler.ComponentModel.Inlining;
using NetWasm.Compiler.ComponentModel.Layout;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ComponentModel.ManagedExecutables;
using NetWasm.Compiler.ComponentModel.Merging;
using NetWasm.Compiler.ComponentModel.NativeLibraries;
using NetWasm.Compiler.ComponentModel.Snapshots;
using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;

namespace NetWasm.Compiler.ComponentModel.Linking;

internal static class LinkingServiceCollectionExtensions
{
    public static IServiceCollection AddCompilerComponentModelLinking(
        this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<IManagedOptimizationModeResolver, ManagedOptimizationModeResolver>();
        services.AddSingleton<IWasmOptimizationSettingsResolver, WasmOptimizationSettingsResolver>();
        services.AddSingleton<IManagedInliningHintsParser, ManagedInliningHintsParser>();
        services.AddSingleton<IManagedCompilerOptimizationOverridesParser,
            ManagedCompilerOptimizationOverridesParser>();
        services.AddSingleton<IWasmInlineAnnotationFilter, WasmInlineAnnotationFilter>();
        services.AddSingleton<IWasmCoreModuleInlineAnnotationEditor, WasmCoreModuleInlineAnnotationEditor>();
        services.AddSingleton<IWasmOffsetSectionGuard, WasmOffsetSectionGuard>();
        services.AddSingleton<IWasmFunctionSignatureReader, WasmFunctionSignatureReader>();
        services.AddSingleton<IWasmLoopBodyPlanner, WasmLoopBodyPlanner>();
        services.AddSingleton<IWasmLoopBodyWriter, WasmLoopBodyWriter>();
        services.AddSingleton<IWasmLoopBodyLayout, WasmLoopBodyLayout>();
        services.AddSingleton<IWasmCodeSectionRebuilder, WasmCodeSectionRebuilder>();
        services.AddSingleton<IWasmLoopBranchLayout, WasmLoopBranchLayout>();
        services.AddSingleton<IWasmCoreModuleLoopBranchLayoutEditor, WasmCoreModuleLoopBranchLayoutEditor>();
        services.AddSingleton<IWasmCommutativeOperandOrder, WasmCommutativeOperandOrder>();
        services.AddSingleton<IWasmCoreModuleCommutativeOperandOrderEditor, WasmCoreModuleCommutativeOperandOrderEditor>();
        services.AddSingleton<IWasmLinearMemoryReader, WasmLinearMemoryReader>();
        services.AddSingleton<IWasmHeldValueEntryWriter, WasmHeldValueEntryWriter>();
        services.AddSingleton<IWasmHeldValuePlanner, WasmHeldValuePlanner>();
        services.AddSingleton<IWasmHeldValues, WasmHeldValues>();
        services.AddSingleton<IWasmCoreModuleHeldValueEditor, WasmCoreModuleHeldValueEditor>();
        services.AddSingleton<IWasmTrapBranchSplitPlanner, WasmTrapBranchSplitPlanner>();
        services.AddSingleton<IWasmTrapBranchSplitter, WasmTrapBranchSplitter>();
        services.AddSingleton<IWasmCoreModuleTrapBranchSplitEditor, WasmCoreModuleTrapBranchSplitEditor>();
        services.AddCompilerSimilarFunctionMerging();
        services.AddSingleton<IWasmDebugLineScanner, WasmDebugLineScanner>();
        services.AddSingleton<IWasmDebugInformationWriter, WasmDebugInformationWriter>();
        services.AddSingleton<IWasmCoreModuleMerger, WasmCoreModuleMerger>();
        services.AddSingleton<INativeLibraryLinkArgumentBuilder, NativeLibraryLinkArgumentBuilder>();
        services.AddSingleton<IExportedFunctionNameReader, ExportedFunctionNameReader>();
        services.AddSingleton<INativeLibraryLinkFailureExplainer, NativeLibraryLinkFailureExplainer>();
        services.AddSingleton<INativeLibraryLinker, NativeLibraryLinker>();
        services.AddSingleton<IComponentCoreModuleMergeRunner, WasmCoreModuleMergeRunner>();
        services.AddSingleton<IWasmFunctionExportFinder, WasmFunctionExportFinder>();
        services.AddSingleton<IWasmInitialMemoryEnlarger, WasmInitialMemoryEnlarger>();
        services.AddSingleton<IStartupSnapshotFailureReader, StartupSnapshotFailureReader>();
        services.AddSingleton<IStartupSnapshotEvaluator, StartupSnapshotEvaluator>();
        services.AddSingleton<ComponentCoreModuleOptimizer>();
        // The reporting optimizer's own dependencies, so the component model composes alone; the
        // diagnostics registration configures the same logging when both are present.
        services.AddLogging();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IComponentCoreModuleOptimizer>(provider => new ReportingComponentCoreModuleOptimizer(
            provider.GetRequiredService<ComponentCoreModuleOptimizer>(),
            provider.GetRequiredService<NetWasm.Extensions.Logging.ILogger<ReportingComponentCoreModuleOptimizer>>(),
            provider.GetRequiredService<TimeProvider>()));
        services.AddSingleton<INetWasmHostComponentShimWriter, PortableCommandHostComponentShimWriter>();
        services.AddSingleton<IManagedExecutableComponentAdapterWriter>(provider =>
            new ManagedExecutableComponentAdapterWriter(
            [
                new(ManagedExecutableCompletionShape.Synchronous,
                    new SynchronousManagedExecutableComponentAdapterWriter(
                        provider.GetRequiredService<IWasmTextModuleWriter>())),
                new(ManagedExecutableCompletionShape.Asynchronous,
                    new CallbackManagedExecutableComponentAdapterWriter(
                        provider.GetRequiredService<IWasmTextModuleWriter>())),
            ]));
        services.AddSingleton<IComponentCoreModuleLinker,
            ComponentCoreModuleLinker>();
        services.AddSingleton<IComponentCoreModuleInputValidator,
            ComponentCoreModuleInputValidator>();
        services.AddSingleton<IComponentCoreModuleWorkspaceFactory,
            ComponentCoreModuleWorkspaceFactory>();
        services.AddSingleton<IComponentCoreModuleLinkExecution,
            ComponentCoreModuleLinkExecution>();
        return services;
    }
}
