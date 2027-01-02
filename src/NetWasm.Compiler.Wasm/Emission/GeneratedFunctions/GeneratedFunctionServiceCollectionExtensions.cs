// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.JavaScriptInterop;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.AsyncExports;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.Startup;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal static class GeneratedFunctionServiceCollectionExtensions
{
    public static IServiceCollection AddWasmGeneratedFunctionEmission(
        this IServiceCollection services)
    {
        services.AddStartupGeneratedFunctionEmission();
        services.AddSingleton<IStaticInitializerFunctionEmitter, StaticInitializerFunctionEmitter>();
        services.AddSingleton<IStaticInitializationFailureEmitter, StaticInitializationFailureEmitter>();
        services.AddSingleton<IStaticInitializerFunctionAppender, StaticInitializerFunctionAppender>();
        services.AddSingleton<IGeneratedFunctionWriterFactory,
            GeneratedFunctionWriterFactory>();
        services.AddSingleton<IExceptionGetterFinder, ExceptionGetterFinder>();
        services.AddSingleton<IExceptionGetterDispatchEmitter, ExceptionGetterDispatchEmitter>();
        services.AddSingleton<IRuledOutThrowFunctionAppender, RuledOutThrowFunctionAppender>();
        services.AddSingleton<IManagedThrowFunctionAppender,
            ManagedThrowFunctionAppender>();
        services.AddSingleton<IRequestedExportMethodSelector, RequestedExportMethodSelector>();
        services.AddSingleton<ImplicitThrows.IImplicitThrowTailScanner, ImplicitThrows.ImplicitThrowTailScanner>();
        services.AddSingleton<ImplicitThrows.IImplicitThrowTailRewriter, ImplicitThrows.ImplicitThrowTailRewriter>();
        services.AddSingleton<ImplicitThrows.IImplicitThrowFolder, ImplicitThrows.ImplicitThrowFolder>();
        services.AddSingleton<CheckedAccesses.IMemoryAccessScanner, CheckedAccesses.MemoryAccessScanner>();
        services.AddSingleton<CheckedAccesses.ICheckedAccessFunctionBuilder, CheckedAccesses.CheckedAccessFunctionBuilder>();
        services.AddSingleton<CheckedAccesses.IMemoryAccessInstrumenter, CheckedAccesses.MemoryAccessInstrumenter>();
        services.AddSingleton<UnusedImports.IImportFeatureReader, UnusedImports.ImportFeatureReader>();
        services.AddSingleton<UnusedImports.INamedFeatureReader, UnusedImports.NamedFeatureReader>();
        services.AddSingleton<UnusedImports.IUnusedRuntimeImportReplacer, UnusedImports.UnusedRuntimeImportReplacer>();
        services.AddSingleton<Outlining.Regions.IOutlineDropChecker, Outlining.Regions.OutlineDropChecker>();
        services.AddSingleton<Outlining.Regions.ITailRegionBoundsReader, Outlining.Regions.TailRegionBoundsReader>();
        services.AddSingleton<Outlining.Regions.IOutlineOpenerChecker, Outlining.Regions.OutlineOpenerChecker>();
        services.AddSingleton<Outlining.Regions.IOutlineBranchReader, Outlining.Regions.OutlineBranchReader>();
        services.AddSingleton<Outlining.Regions.ITailRegionFlowReader, Outlining.Regions.TailRegionFlowReader>();
        services.AddSingleton<Outlining.Regions.ITailRegionPlanner, Outlining.Regions.TailRegionPlanner>();
        services.AddSingleton<Outlining.IWasmOutlineRegionAnalyzer, Outlining.WasmOutlineRegionAnalyzer>();
        services.AddSingleton<Outlining.IWasmOutlineFunctionTypePlanner, Outlining.WasmOutlineFunctionTypePlanner>();
        services.AddSingleton<Outlining.IWasmOutlineFunctionWriter, Outlining.WasmOutlineFunctionWriter>();
        services.AddSingleton<Outlining.IWasmOutlinedBodyWriter, Outlining.WasmOutlinedBodyWriter>();
        services.AddSingleton<Outlining.IWasmFunctionOutliner, Outlining.WasmFunctionOutliner>();
        services.AddSingleton<ISuspendPathMarkerClassifier, SuspendPathMarkerClassifier>();
        services.AddSingleton<Outlining.IWasmOutlineRegionSelectorProvider, Outlining.SuspendPathRegionSelectorFactory>();
        services.AddSingleton<IReferenceComparisonEmitter,
            ReferenceComparisonEmitter>();
        services.AddSingleton<IDelegateArgumentRootEmitter, DelegateArgumentRootEmitter>();
        services.AddSingleton<UnlistedDelegateTargetThrowEmitter>();
        services.AddSingleton<IUnlistedDelegateTargetEmitter>(static services =>
            ActivatorUtilities.CreateInstance<KeptDelegateTargetEmitter>(services, services.GetRequiredService<UnlistedDelegateTargetThrowEmitter>()));
        services.AddSingleton<IKeptDelegateTargetTypeReader, KeptDelegateTargetTypeReader>();
        services.AddSingleton<IDelegateDispatchEmitter, DelegateDispatchEmitter>();
        services.AddSingleton<IDelegateInvokeFunctionEmitter,
            DelegateInvokeFunctionEmitter>();
        services.AddSingleton<IDelegateMulticastFunctionEmitter,
            DelegateMulticastFunctionEmitter>();
        services.AddSingleton<IDelegateInvocationTargetSelector,
            DelegateInvocationTargetSelector>();
        services.AddSingleton<IDelegateFunctionAppender, DelegateFunctionAppender>();
        services.AddSingleton<IAddedDelegateFunctionEmitter, AddedDelegateFunctionEmitter>();
        services.AddSingleton<IAddedFilterFunctionEmitter, AddedFilterFunctionEmitter>();
        services.AddSingleton<ISharedVirtualDispatchFunctionEmitter, SharedVirtualDispatchFunctionEmitter>();
        services.AddSingleton<ISharedVirtualDispatchFunctionAppender, SharedVirtualDispatchFunctionAppender>();
        services.AddSingleton<IJSImportForwarderFunctionEmitter, JSImportForwarderFunctionEmitter>();
        services.AddSingleton<IJSImportForwarderFunctionAppender, JSImportForwarderFunctionAppender>();
        services.AddSingleton<IRuntimeCoreInitializer, RuntimeCoreInitializer>();
        services.AddSingleton<IEntryTestPlanner, EntryTestPlanner>();
        services.AddSingleton<IEntryRuntimeInitializer, EntryRuntimeInitializer>();
        services.AddSingleton<IFinalizerSafepointEmitter, FinalizerSafepointEmitter>();
        services.AddSingleton<IEmptyFunctionClassifier, EmptyFunctionClassifier>();
        services.AddSingleton<ITypeObjectRegistrationEmitter, TypeObjectRegistrationEmitter>();
        services.AddSingleton<IAddedTypeObjectFunctionEmitter, AddedTypeObjectFunctionEmitter>();
        services.AddSingleton<IRuntimeInitializerFunctionEmitter, RuntimeInitializerFunctionEmitter>();
        services.AddSingleton<IRuntimeInitializerFunctionAppender, RuntimeInitializerFunctionAppender>();
        services.AddSingleton<IStartupSnapshotFunctionEmitter, StartupSnapshotFunctionEmitter>();
        services.AddSingleton<IStartupSnapshotExportAppender, StartupSnapshotExportAppender>();
        services.AddSingleton<IEntryInitializerFunctionEmitter, EntryInitializerFunctionEmitter>();
        services.AddSingleton<IInstantiationStateInitializer, InstantiationStateInitializer>();
        services.AddSingleton<IFilterFuncletEmitter, FilterFuncletEmitter>();
        services.AddSingleton<IFilterSequenceEmitterFactory,
            FilterSequenceEmitterFactory>();
        services.AddSingleton<IFilterFunctionAppender, FilterFunctionAppender>();
        services.AddSingleton<IFilterFunctionSetAppender,
            FilterFunctionSetAppender>();
        services.AddSingleton<IHostCallbackFunctionEmitter,
            HostCallbackFunctionEmitter>();
        services.AddSingleton<IHostCallbackFunctionTypeResolver,
            HostCallbackFunctionTypeResolver>();
        services.AddSingleton<IHostCallbackFunctionAppender,
            HostCallbackFunctionAppender>();
        services.AddSingleton<IHostCallbackSetAppender, HostCallbackSetAppender>();
        services.AddSingleton<INativeCallbackBoundaryEmitter, NativeCallbackBoundaryEmitter>();
        services.AddSingleton<INativeCallbackThunkEmitter,
            NativeCallbackThunkEmitter>();
        services.AddSingleton<INativeCallbackFunctionAppender,
            NativeCallbackFunctionAppender>();
        services.AddSingleton<IAsyncImportTaskHandleEmitter, AsyncImportTaskHandleEmitter>();
        services.AddSingleton<IAsyncJSImportResolveEmitter,
            AsyncJSImportResolveEmitter>();
        services.AddSingleton<IAsyncJSImportRejectEmitter,
            AsyncJSImportRejectEmitter>();
        services.AddSingleton<IAsyncJSImportCancelEmitter,
            AsyncJSImportCancelEmitter>();
        services.AddSingleton<IAsyncJSImportResolveTypeResolver,
            AsyncJSImportResolveTypeResolver>();
        services.AddSingleton<IAsyncJSImportHelperAppender,
            AsyncJSImportHelperAppender>();
        services.TryAddSingleton<IJavaScriptImportNamer, JavaScriptImportNamer>();
        services.TryAddSingleton<IJavaScriptImportLinkNamer, JavaScriptImportLinkNamer>();
        services.TryAddSingleton<IHostCallbackExportNamer, HostCallbackExportNamer>();
        services.AddSingleton<IAsyncJSImportSetAppender, AsyncJSImportSetAppender>();
        services.AddAsyncExportEmission();
        services.AddSingleton<IAsyncJSExportWrapperEmitter,
            AsyncJSExportWrapperEmitter>();
        services.AddSingleton<IAsyncJSExportStatusEmitter,
            AsyncJSExportStatusEmitter>();
        services.AddSingleton<IAsyncJSExportResultEmitter,
            AsyncJSExportResultEmitter>();
        services.AddSingleton<IAsyncJSExportWatchEmitter, AsyncJSExportWatchEmitter>();
        services.AddSingleton<IAsyncTaskCompletionEmitter,
            AsyncTaskCompletionEmitter>();
        services.AddSingleton<IAsyncJSExportResultTypeResolver,
            AsyncJSExportResultTypeResolver>();
        services.AddSingleton<IAsyncJSExportHelperAppender,
            AsyncJSExportHelperAppender>();
        services.AddSingleton<IOutwardMethodFunctionAppender,
            OutwardMethodFunctionAppender>();
        services.AddSingleton<IJavaScriptValueFramePlanner,
            JavaScriptValueFramePlanner>();
        services.AddSingleton<IJavaScriptValueFrameEmitter,
            JavaScriptValueFrameEmitter>();
        services.AddSingleton<ISynchronousJSExportEmitter,
            SynchronousJSExportEmitter>();
        services.AddSingleton<ISynchronousJSExportFunctionTypeResolver,
            SynchronousJSExportFunctionTypeResolver>();
        services.AddSingleton<IRequestedExportFunctionAppender,
            RequestedExportFunctionAppender>();
        services.AddSingleton<IRequestedExportSetAppender,
            RequestedExportSetAppender>();
        services.AddSingleton<IFilterDispatcherEmitter, FilterDispatcherEmitter>();
        services.AddSingleton<IFinalizerDispatcherEmitter,
            FinalizerDispatcherEmitter>();
        services.AddSingleton<IRuntimeFunctionAppender, RuntimeFunctionAppender>();
        services.AddSingleton<IEntryPointEmitter, EntryPointEmitter>();
        services.AddSingleton<IComponentBoundaryEmitter, ComponentBoundaryEmitter>();
        services.AddSingleton<IComponentFunctionAppender, ComponentFunctionAppender>();
        return services;
    }
}
