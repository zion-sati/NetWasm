// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions.Startup;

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
        services.AddSingleton<IManagedThrowFunctionAppender,
            ManagedThrowFunctionAppender>();
        services.AddSingleton<ImplicitThrows.IImplicitThrowFolder, ImplicitThrows.ImplicitThrowFolder>();
        services.AddSingleton<Outlining.IWasmFunctionOutliner, Outlining.WasmFunctionOutliner>();
        services.AddSingleton<Outlining.IWasmOutlineRegionSelectorProvider, Outlining.SuspendPathRegionSelectorFactory>();
        services.AddSingleton<IReferenceComparisonEmitter,
            ReferenceComparisonEmitter>();
        services.AddSingleton<IDelegateArgumentRootEmitter, DelegateArgumentRootEmitter>();
        services.AddSingleton<IDelegateDispatchEmitter, DelegateDispatchEmitter>();
        services.AddSingleton<IDelegateInvokeFunctionEmitter,
            DelegateInvokeFunctionEmitter>();
        services.AddSingleton<IDelegateMulticastFunctionEmitter,
            DelegateMulticastFunctionEmitter>();
        services.AddSingleton<IDelegateInvocationTargetSelector,
            DelegateInvocationTargetSelector>();
        services.AddSingleton<IDelegateFunctionAppender, DelegateFunctionAppender>();
        services.AddSingleton<ISharedVirtualDispatchFunctionEmitter, SharedVirtualDispatchFunctionEmitter>();
        services.AddSingleton<ISharedVirtualDispatchFunctionAppender, SharedVirtualDispatchFunctionAppender>();
        services.AddSingleton<IJSImportForwarderFunctionEmitter, JSImportForwarderFunctionEmitter>();
        services.AddSingleton<IJSImportForwarderFunctionAppender, JSImportForwarderFunctionAppender>();
        services.AddSingleton<IRuntimeCoreInitializer, RuntimeCoreInitializer>();
        services.AddSingleton<IEntryRuntimeInitializer, EntryRuntimeInitializer>();
        services.AddSingleton<IRuntimeInitializerFunctionEmitter, RuntimeInitializerFunctionEmitter>();
        services.AddSingleton<IRuntimeInitializerFunctionAppender, RuntimeInitializerFunctionAppender>();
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
        services.AddSingleton<IAsyncJSImportSetAppender, AsyncJSImportSetAppender>();
        services.AddSingleton<IAsyncJSExportWrapperEmitter,
            AsyncJSExportWrapperEmitter>();
        services.AddSingleton<IAsyncJSExportStatusEmitter,
            AsyncJSExportStatusEmitter>();
        services.AddSingleton<IAsyncJSExportResultEmitter,
            AsyncJSExportResultEmitter>();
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
