// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;

namespace NetWasm.Compiler.Wasm.Emission.PatchedPrograms;

// The code of a program that edits patch as it runs, where it differs from any other program's.
internal static class PatchedProgramServiceCollectionExtensions
{
    public static IServiceCollection UsePatchedProgramBodies(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton<IEnumNumberClassifier, EnumNumberClassifier>();
        services.Replace(ServiceDescriptor.Singleton<IBoxedValueTypeValidator>(static provider => new EditedBoxedValueTypeValidator(
            ActivatorUtilities.CreateInstance<BoxedValueTypeValidator>(provider),
            provider.GetRequiredService<IEnumNumberClassifier>(),
            provider.GetRequiredService<ITypeLayoutProvider>(),
            provider.GetRequiredService<IStaticDataLayout>(),
            provider.GetRequiredService<IAddressInstructionEmitter>(),
            provider.GetRequiredService<IRuntimeImportResolver>(),
            provider.GetRequiredService<IImplicitExceptionEmitter>())));
        return services;
    }
}
