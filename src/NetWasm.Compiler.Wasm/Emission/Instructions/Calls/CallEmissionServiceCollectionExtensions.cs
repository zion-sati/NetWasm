// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Types;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Emission.Instructions.Interop;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Extensions.DependencyInjection;

using NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls.ManagedCallSites;
using NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;
using NetWasm.Compiler.Wasm.Emission.AddressTakenValues;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls;

internal static class CallEmissionServiceCollectionExtensions
{
    public static IServiceCollection AddWasmCallEmission(this IServiceCollection services)
    {
        services.AddAddressTakenValuePromotion();
        services.AddManagedCallSiteResolution();
        services.AddSingleton<IConstrainedReferenceReceiverEmitter,
            ConstrainedReferenceReceiverEmitter>();
        services.AddSingleton<IVirtualDispatchEmissionPlanBuilder,
            VirtualDispatchEmissionPlanBuilder>();
        services.AddSingleton<IVirtualDispatchCasePlanner, VirtualDispatchCasePlanner>();
        services.AddSingleton<IVirtualDispatchCaseSharing, VirtualDispatchCaseSharing>();
        services.AddSingleton<IProgramNumberOrderer, ProgramNumberOrderer>();
        services.AddSingleton<IKeyedDispatchEmitter, KeyedDispatchEmitter>();
        services.AddSingleton<IReceiverFlowAuditEmitter, ReceiverFlowAuditEmitter>();
        services.AddDispatchTargetEmission();
        services.AddSingleton<DelegateInvokeCallEmitter>();
        services.AddSingleton<VirtualDispatchCallEmitter>();
        services.AddSingleton<SharedObjectDispatchCallEmitter>();
        services.AddSingleton<SharedVirtualDispatchCallEmitter>();
        services.AddSingleton<IJSImportInvocationEmitter, JSImportInvocationEmitter>();
        services.AddSingleton<JSImportCallEmitter>();
        services.AddSingleton<AsyncJSImportCallEmitter>();
        services.AddSingleton<DirectCallEmitter>();
        services.AddSingleton<IHostCallBoundaryEmitter, HostCallBoundaryEmitter>();
        services.AddSingleton<INativeAbiCallEmitter, NativeAbiCallEmitter>();
        services.AddSingleton<NativeCallEmitter>();
        services.AddSingleton<IIntrinsicTargetFinder, IntrinsicTargetFinder>();
        services.AddSingleton<ISharedVirtualDispatchPolicy, SharedVirtualDispatchPolicy>();
        services.AddSingleton<ISharedVirtualDispatchPlanner, SharedVirtualDispatchPlanner>();
        services.AddSingleton<ICallEmissionKindResolver, CallEmissionKindResolver>();
        services.AddSingleton<CallEmissionRegistration>(provider => new(
            CallEmissionKind.SharedVirtualDispatch,
            provider.GetRequiredService<SharedVirtualDispatchCallEmitter>()));
        services.AddSingleton<CallEmissionRegistration>(provider => new(
            CallEmissionKind.DelegateInvoke,
            provider.GetRequiredService<DelegateInvokeCallEmitter>()));
        services.AddSingleton<CallEmissionRegistration>(provider => new(
            CallEmissionKind.VirtualDispatch,
            provider.GetRequiredService<VirtualDispatchCallEmitter>()));
        services.AddSingleton<CallEmissionRegistration>(provider => new(
            CallEmissionKind.SharedObjectDispatch,
            provider.GetRequiredService<SharedObjectDispatchCallEmitter>()));
        services.AddSingleton<CallEmissionRegistration>(provider => new(
            CallEmissionKind.RuntimeIntrinsic,
            new InitializingCallEmitter(provider.GetRequiredService<RuntimeIntrinsicCallEmitter>(),
                provider.GetRequiredService<IMethodInitializationTriggerClassifier>(),
                provider.GetRequiredService<IStaticInitializationEmitter>())));
        services.AddSingleton<CallEmissionRegistration>(provider => new(
            CallEmissionKind.AsyncJSImport,
            new InitializingCallEmitter(provider.GetRequiredService<AsyncJSImportCallEmitter>(),
                provider.GetRequiredService<IMethodInitializationTriggerClassifier>(),
                provider.GetRequiredService<IStaticInitializationEmitter>())));
        services.AddSingleton<CallEmissionRegistration>(provider => new(
            CallEmissionKind.JavaScriptImport,
            new InitializingCallEmitter(provider.GetRequiredService<JSImportCallEmitter>(),
                provider.GetRequiredService<IMethodInitializationTriggerClassifier>(),
                provider.GetRequiredService<IStaticInitializationEmitter>())));
        services.AddSingleton<CallEmissionRegistration>(provider => new(
            CallEmissionKind.Direct,
            provider.GetRequiredService<DirectCallEmitter>()));
        services.AddSingleton<CallEmissionRegistration>(provider => new(
            CallEmissionKind.Native,
            provider.GetRequiredService<NativeCallEmitter>()));
        services.AddSingleton<ICallEmissionRegistry, CallEmissionRegistry>();
        services.AddSingleton<INativeFunctionAddressEmitter,
            NativeFunctionAddressEmitter>();
        services.AddSingleton<FunctionLoadEmitter>();
        services.AddSingleton<IFunctionLoader>(provider =>
            provider.GetRequiredService<FunctionLoadEmitter>());
        services.AddSingleton<VirtualFunctionLoadEmitter>();
        services.AddSingleton<IVirtualFunctionLoader>(provider =>
            provider.GetRequiredService<VirtualFunctionLoadEmitter>());
        services.AddInstructionCommandProvider<CallableLoadingEmitter>();
        services.AddSingleton<ICallIndirectTargetMatcher, CallIndirectTargetMatcher>();
        services.AddInstructionCommandProvider<CallIndirectEmitter>();
        services.AddSingleton<ITargetPublicationClassifier, TargetPublicationClassifier>();
        services.AddInstructionCommandProvider<CallInstructionEmitter>();
        return services;
    }
}
