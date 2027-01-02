// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0


namespace NetWasm.Hosting.Generation;

/// <summary>Takes the imports of a program that uses its raw adapter from there. Any other program's are the next writer's.</summary>
public sealed class AdapterWasiFunctionWriter : IHostWasiFunctionWriter
{
    private static readonly HostWasiState Adapter = new("adapter", new("wasi.createImports(host)"));

    private readonly IHostWasiFunctionWriter _others;

    public AdapterWasiFunctionWriter(IHostWasiFunctionWriter others) =>
        _others = others ?? throw new ArgumentNullException(nameof(others));

    public HostWasiFunction? Write(JavaScriptHostRequest request, WasmFunctionImport import)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(import);
        return request.UsesAdapter
            ? new(new($"adapter[{JavaScriptText.Quote(import.Module)}][{JavaScriptText.Quote(import.Name)}]"), Adapter)
            : _others.Write(request, import);
    }
}
