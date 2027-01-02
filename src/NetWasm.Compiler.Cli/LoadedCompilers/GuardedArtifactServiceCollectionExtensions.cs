// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.LoadedCompilers;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Cli.LoadedCompilers;

internal static class GuardedArtifactServiceCollectionExtensions
{
    // After nwc's own services, whose place they take.
    public static IServiceCollection AddGuardedArtifacts(this IServiceCollection services, IProjectFilesGuard guard)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(guard);
        services.AddSingleton<ITextFileWriter>(new GuardedTextFileWriter(new SystemTextFileWriter(), guard));
        services.AddSingleton<IBinaryFileWriter>(new GuardedBinaryFileWriter(new SystemBinaryFileWriter(), guard));
        services.AddSingleton<IFileDeleter>(new GuardedFileDeleter(new SystemFileDeleter(), guard));
        return services;
    }
}
