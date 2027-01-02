// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;

namespace NetWasm.Hosting.Generation;

/// <summary>Finds an interface the app says it serves that is none an app can serve.</summary>
public sealed class UnservableInterfaceFinder : IUnsupportedHostFeatureFinder
{
    private readonly FrozenSet<string> _interfaces;

    public UnservableInterfaceFinder(IEnumerable<string> interfaces) =>
        _interfaces = (interfaces ?? throw new ArgumentNullException(nameof(interfaces))).ToFrozenSet(StringComparer.Ordinal);

    public string? Find(JavaScriptHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var unknown = request.ServedInterfaces.FirstOrDefault(served => served.Interface is not { } name || !_interfaces.Contains(name));
        return unknown is null
            ? null
            : $"an app cannot serve {unknown.Name}, only {string.Join(", ", _interfaces.Order(StringComparer.Ordinal))} of WASI {WasiInterfaceName.SupportedVersion}";
    }
}
