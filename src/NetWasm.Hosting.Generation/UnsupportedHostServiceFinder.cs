// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Finds an import of a host function a generated host does not have.</summary>
public sealed class UnsupportedHostServiceFinder : IUnsupportedHostFeatureFinder
{
    private readonly IHostCalleeWriter _callees;

    public UnsupportedHostServiceFinder(IHostCalleeWriter callees) =>
        _callees = callees ?? throw new ArgumentNullException(nameof(callees));

    public string? Find(JavaScriptHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var missing = request.Interop.Imports.FirstOrDefault(import => _callees.Write(import) is null);
        return missing is null ? null : $"it calls the host function {missing.Name}, which NetWasm does not have";
    }
}
