// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.ComponentModel.Snapshots;
using NetWasm.Hosting.Generation;

namespace NetWasm.Compiler.Tasks.JavaScriptHosts;

internal sealed class HostModuleReader : IHostModuleReader
{
    // What the host calls with each event an asynchronous Main waits for.
    private const string EntryCallback = "netwasm.entry.callback";

    private readonly IWasmFunctionImportReader _imports;
    private readonly IModuleInterfaceSectionReader _interfaces;
    private readonly IWasmFunctionExportFinder _exports;

    public HostModuleReader(
        IWasmFunctionImportReader imports, IModuleInterfaceSectionReader interfaces, IWasmFunctionExportFinder exports)
    {
        _imports = imports ?? throw new ArgumentNullException(nameof(imports));
        _interfaces = interfaces ?? throw new ArgumentNullException(nameof(interfaces));
        _exports = exports ?? throw new ArgumentNullException(nameof(exports));
    }

    public HostModule? Read(string modulePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modulePath);
        var module = File.ReadAllBytes(modulePath);
        if (_imports.Read(module) is not { } imports) return null;
        return new(
            [.. imports.Select(import => new WasmFunctionImport(import.Identity.Module, import.Identity.Name))],
            _interfaces.Read(module) ?? throw new InvalidTaskInputException(
                $"{modulePath} has no {ModuleHostInterface.SectionName} section. If a build step changes the module, have it keep the custom sections."),
            _exports.Finds(module, EntryCallback));
    }
}
