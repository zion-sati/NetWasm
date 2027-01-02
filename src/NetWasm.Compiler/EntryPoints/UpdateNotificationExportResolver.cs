// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers;

namespace NetWasm.Compiler.EntryPoints;

// A hot-reload build of a program with update handlers exports CoreLib's call of them, which the host makes after each edit.
internal sealed class UpdateNotificationExportResolver(IMetadataUpdateHandlerFinder handlers) : ICompilationExportResolver
{
    private readonly IMetadataUpdateHandlerFinder _handlers = handlers ?? throw new ArgumentNullException(nameof(handlers));

    public IReadOnlyList<CompilationExportCandidate> Resolve(MetadataCompilationSnapshot metadata, IMethodFinder methods, CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(options);
        if (options.HotReloadAssemblies.IsEmpty || _handlers.Find(metadata).IsEmpty) return [];
        var notification = metadata.Types.Single(static type => type.FullName == MetadataUpdateNotificationBodyBuilder.Type).Key;
        var notifyAll = metadata.Methods.ContractMember(method => method.DeclaringType == notification && method.Name == MetadataUpdateNotificationBodyBuilder.NotifyAll,
            MetadataUpdateNotificationBodyBuilder.Type, MetadataUpdateNotificationBodyBuilder.NotifyAll);
        return [new(new ProgramExport(HotReloadExports.Updated, notifyAll.Key), DiagnosticCode.InvalidCommandLine,
            $"duplicate Wasm export name '{HotReloadExports.Updated}'", null)];
    }
}
