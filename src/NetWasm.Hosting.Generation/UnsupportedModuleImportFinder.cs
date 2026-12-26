// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>
/// Finds an import of the final module that is neither one of the program's JavaScript functions, nor of a module whose
/// functions it imports unchanged, nor a service the runtime calls, nor a WASI function a generated host serves.
/// </summary>
public sealed class UnsupportedModuleImportFinder : IUnsupportedHostFeatureFinder
{
    private readonly IHostWasiFunctionWriter _wasi;

    public UnsupportedModuleImportFinder(IHostWasiFunctionWriter wasi) => _wasi = wasi ?? throw new ArgumentNullException(nameof(wasi));

    public string? Find(JavaScriptHostRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var declared = request.Interop.Imports.Select(import => (import.Module, import.Name)).ToHashSet();
        var missing = request.Imports.FirstOrDefault(import => import.Module == HostModuleName.Host
                && !declared.Contains((import.Module, import.Name))
                && !HostRuntimeFunctions.Shared.Contains(import.Name)
                && !HostRuntimeFunctions.OnDemand.ContainsKey(import.Name))
            ?? request.CanonicalImports.FirstOrDefault(import => _wasi.Write(request, import) is null);
        return missing is null ? null : $"it imports {missing.Name} from {missing.Module}, which the host does not supply";
    }
}
