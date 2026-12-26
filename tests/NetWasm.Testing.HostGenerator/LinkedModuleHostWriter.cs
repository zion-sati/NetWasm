// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.Core;
using NetWasm.Hosting.Generation;

namespace NetWasm.Testing.HostGenerator;

/// <summary>
/// Writes the host program of a module that a test script compiled and linked without the SDK. The script answers the
/// module's WASI imports.
/// </summary>
public sealed class LinkedModuleHostWriter
{
    // Only the linker the SDK uses gives a module the ID of its interface. Nothing compares it here.
    private const string InterfaceId = "";

    private readonly IWasmFunctionImportReader _imports;
    private readonly IUnsupportedHostFeatureFinder _unsupported;
    private readonly IHostProgramWriterFactory _programs;

    public LinkedModuleHostWriter(
        IWasmFunctionImportReader imports, IUnsupportedHostFeatureFinder unsupported, IHostProgramWriterFactory programs)
    {
        _imports = imports ?? throw new ArgumentNullException(nameof(imports));
        _unsupported = unsupported ?? throw new ArgumentNullException(nameof(unsupported));
        _programs = programs ?? throw new ArgumentNullException(nameof(programs));
    }

    public string Write(byte[] module, HostInteropManifest interop, string helperFolder)
    {
        ArgumentNullException.ThrowIfNull(module);
        ArgumentNullException.ThrowIfNull(interop);
        ArgumentException.ThrowIfNullOrWhiteSpace(helperFolder);
        var imports = _imports.Read(module) ?? throw new InvalidOperationException("The module has types that cannot be read.");
        var request = new JavaScriptHostRequest(
            interop, [.. imports.Select(import => new WasmFunctionImport(import.Identity.Module, import.Identity.Name))], InterfaceId)
        {
            UsesAdapter = true,
        };
        return _unsupported.Find(request) is { } unsupported
            ? throw new InvalidOperationException($"The module needs a host that cannot be generated: {unsupported}.")
            : _programs.Create(interop, helperFolder).Write(request);
    }
}
