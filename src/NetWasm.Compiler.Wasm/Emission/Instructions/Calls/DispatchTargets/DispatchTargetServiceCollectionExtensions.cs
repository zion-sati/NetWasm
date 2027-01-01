// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Core;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls.DispatchTargets;

internal static class DispatchTargetServiceCollectionExtensions
{
    public static IServiceCollection AddDispatchTargetEmission(this IServiceCollection services)
    {
        services.AddSingleton<IDispatchCallSiteReader, DispatchCallSiteReader>();
        services.AddSingleton<IDispatchReceiverEmitter, DispatchReceiverEmitter>();
        services.AddSingleton<DispatchTargetEmitter>();
        services.AddSingleton<IDispatchTargetEmitter>(static provider => new PublishingDispatchTargetEmitter(
            provider.GetRequiredService<DispatchTargetEmitter>(), provider.GetRequiredService<IRootPublicationEmitter>()));
        services.AddSingleton<IDispatchTargetCallEmitter, DispatchTargetCallEmitter>();
        services.AddSingleton<IReceiverTypeDispatchEmitter, ReceiverTypeDispatchEmitter>();
        services.AddSingleton<IDispatchIntrinsicEmitterFinder, DispatchIntrinsicEmitterFinder>();
        services.AddSingleton<EnumEqualsDispatchEmitter>();
        services.AddSingleton<EnumHashCodeDispatchEmitter>();
        services.AddSingleton<EnumCompareToDispatchEmitter>();
        services.AddSingleton<EnumTypeCodeDispatchEmitter>();
        services.AddSingleton<EnumHasFlagDispatchEmitter>();
        services.AddSingleton<EnumToStringDispatchEmitter>();
        services.AddSingleton<EnumConvertDispatchEmitter>();
        services.AddSingleton<ValueTypeEqualsDispatchEmitter>();
        services.AddSingleton<ValueTypeHashCodeDispatchEmitter>();
        services.AddSingleton<DispatchIntrinsicRegistration>(static provider => new(
            RuntimeIntrinsic.EnumEquals, provider.GetRequiredService<EnumEqualsDispatchEmitter>()));
        services.AddSingleton<DispatchIntrinsicRegistration>(static provider => new(
            RuntimeIntrinsic.EnumGetHashCode, provider.GetRequiredService<EnumHashCodeDispatchEmitter>()));
        services.AddSingleton<DispatchIntrinsicRegistration>(static provider => new(
            RuntimeIntrinsic.EnumCompareTo, provider.GetRequiredService<EnumCompareToDispatchEmitter>()));
        services.AddSingleton<DispatchIntrinsicRegistration>(static provider => new(
            RuntimeIntrinsic.EnumGetTypeCode, provider.GetRequiredService<EnumTypeCodeDispatchEmitter>()));
        services.AddSingleton<DispatchIntrinsicRegistration>(static provider => new(
            RuntimeIntrinsic.EnumHasFlag, provider.GetRequiredService<EnumHasFlagDispatchEmitter>()));
        services.AddSingleton<DispatchIntrinsicRegistration>(static provider => new(
            RuntimeIntrinsic.EnumToString, provider.GetRequiredService<EnumToStringDispatchEmitter>()));
        services.AddSingleton<DispatchIntrinsicRegistration>(static provider => new(
            RuntimeIntrinsic.EnumConvert, provider.GetRequiredService<EnumConvertDispatchEmitter>()));
        services.AddSingleton<DispatchIntrinsicRegistration>(static provider => new(
            RuntimeIntrinsic.ValueTypeEquals, provider.GetRequiredService<ValueTypeEqualsDispatchEmitter>()));
        services.AddSingleton<DispatchIntrinsicRegistration>(static provider => new(
            RuntimeIntrinsic.ValueTypeGetHashCode, provider.GetRequiredService<ValueTypeHashCodeDispatchEmitter>()));
        return services;
    }
}
