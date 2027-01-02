// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;

namespace NetWasm.Compiler.Tasks.Composition;

// What a component is built with when its module is a barebones program's.
internal static class BarebonesComponentServices
{
    public static IServiceCollection UseBarebonesComponents(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        return services.Replace(ServiceDescriptor.Singleton<IComponentImportModuleValidator, BarebonesComponentImportValidator>());
    }
}
