// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Layout;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Symbols;

internal static class SymbolsServiceCollectionExtensions
{
    public static IServiceCollection AddCompilerSymbols(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<IRuntimeTypeNameReader, RuntimeTypeNameReader>();
        services.AddSingleton<IRuntimeTypeNameFormatter, RuntimeTypeNameFormatter>();
        services.AddSingleton<IRuntimeTypeSymbolTableBuilder, RuntimeTypeSymbolTableBuilder>();
        services.AddSingleton<IRuntimeTypeAssemblyResolverFactory, RuntimeTypeAssemblyResolverFactory>();
        services.AddSingleton<ISymbolSidecarWriter, SymbolSidecarWriter>();
        services.AddSingleton<ITypeSymbolReader, TypeSymbolReader>();
        services.AddSingleton<ITypeSymbolSidecarExtender, TypeSymbolSidecarExtender>();
        services.AddSingleton<ICompilationSymbolSidecarBinder, CompilationSymbolSidecarBinder>();
        return services;
    }
}
