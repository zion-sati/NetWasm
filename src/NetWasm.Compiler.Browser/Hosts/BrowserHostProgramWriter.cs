// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using System.Security.Cryptography;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.Core;
using NetWasm.Hosting.Generation;

namespace NetWasm.Compiler.Browser.Hosts;

internal sealed class BrowserHostProgramWriter : IBrowserHostProgramWriter
{
    // Two builds of one app are told apart, so half a digest is enough.
    private const int IdBytes = 16;

    private readonly IWasmFunctionImportReader _imports;
    private readonly IModuleInterfaceIdWriter _ids;
    private readonly IHostProgramGenerator _programs;
    private readonly IBrowserHostEntryWriter _entries;

    public BrowserHostProgramWriter(
        IWasmFunctionImportReader imports, IModuleInterfaceIdWriter ids, IHostProgramGenerator programs, IBrowserHostEntryWriter entries)
    {
        _imports = imports ?? throw new ArgumentNullException(nameof(imports));
        _ids = ids ?? throw new ArgumentNullException(nameof(ids));
        _programs = programs ?? throw new ArgumentNullException(nameof(programs));
        _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    }

    public BrowserHostProgram Write(BrowserHostProgramRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var imports = _imports.Read(request.Module) ?? throw Unsupported("its module has types NetWasm cannot read");
        // The host is written with each module, so the id can be the module's own.
        var id = Convert.ToHexStringLower(SHA256.HashData(request.Module).AsSpan(0, IdBytes));
        var host = new JavaScriptHostRequest(
            request.Interop, [.. imports.Select(import => new WasmFunctionImport(import.Identity.Module, import.Identity.Name))], id)
        {
            Grants = request.Grants,
        };
        var program = _programs.Generate(host, request.HelperFolder);
        if (program.Source is null) throw Unsupported(program.Unsupported!);
        return new(
            _ids.Write(request.Module, id),
            program.Source + _entries.Write(new(
                [.. request.Interop.Exports.Select(export => export.Name)], request.HelperFolder, host.MountsFiles)));
    }

    private static CompilerException Unsupported(string reason) => new(new(
        DiagnosticCode.ComponentContract, $"No JavaScript host can run this app: {reason}."));
}
