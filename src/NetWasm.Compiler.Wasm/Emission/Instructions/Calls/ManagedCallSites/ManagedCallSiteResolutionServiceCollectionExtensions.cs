// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.IntermediateRepresentation.Identity;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Calls.ManagedCallSites;

internal static class ManagedCallSiteResolutionServiceCollectionExtensions
{
    public static IServiceCollection AddManagedCallSiteResolution(this IServiceCollection services)
    {
        services.AddSingleton<IManagedMethodIdentityFactory, ManagedMethodIdentityFactory>();
        services.AddSingleton<IManagedCallSiteResolver, ManagedCallSiteResolver>();
        return services;
    }
}
