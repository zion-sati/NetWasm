// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Validation.Delegates;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;

namespace NetWasm.Compiler.Validation;

internal static class ValidationServiceCollectionExtensions
{
    public static IServiceCollection AddCompilerValidation(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddDelegateValidation();
        services.TryAddSingleton<IMetadataInvariantValidator,
            MetadataInvariantValidator>();
        services.AddSingleton<IStructuredProgramInvariantValidator,
            StructuredProgramInvariantValidator>();
        services.AddSingleton<IReachabilityInvariantValidator,
            ReachabilityInvariantValidator>();
        services.AddSingleton<IRootMapInvariantValidator,
            RootMapInvariantValidator>();
        services.AddSingleton<IWasmEmissionInvariantValidator,
            WasmEmissionInvariantValidator>();
        services.AddSingleton<ILayoutInvariantValidator,
            LayoutInvariantValidator>();
        services.AddSingleton<ICompilerInvariantExceptionFactory,
            CompilerInvariantExceptionFactory>();
        services.AddSingleton<ICompilerComplexityInvariantValidator,
            CompilerComplexityInvariantValidator>();
        return services;
    }
}
