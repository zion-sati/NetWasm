// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Attributes;

internal static class AttributeAnalysisServiceCollectionExtensions
{
    public static IServiceCollection AddAttributeAnalysis(this IServiceCollection services)
    {
        services.TryAddSingleton<ITypeNamesakeResolver, TypeNamesakeResolver>();
        return services.AddSingleton<IAttributeQueryMethodSpecializerFactory, AttributeQueryMethodSpecializerFactory>();
    }
}
