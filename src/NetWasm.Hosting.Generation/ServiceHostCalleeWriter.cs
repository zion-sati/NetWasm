// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>Finds one of the services the runtime imports from the host.</summary>
public sealed class ServiceHostCalleeWriter : IHostCalleeWriter
{
    private readonly IReadOnlyDictionary<string, HostExpression> _services;

    public ServiceHostCalleeWriter(IReadOnlyDictionary<string, HostExpression> services) =>
        _services = services ?? throw new ArgumentNullException(nameof(services));

    public HostExpression? Write(HostInteropImport import)
    {
        ArgumentNullException.ThrowIfNull(import);
        return import.Module == HostModuleName.Host ? _services.GetValueOrDefault(import.Function ?? import.Name) : null;
    }
}
