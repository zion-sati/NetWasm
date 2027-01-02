// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;

namespace NetWasm.Hosting.Generation;

/// <summary>Writes the calls on a stream the app serves, and leaves every other import to another writer.</summary>
public sealed class ServedWasiStreamWriter : IHostWasiFunctionWriter
{
    private readonly FrozenDictionary<string, HostWasiFunction> _calls;
    private readonly IHostWasiFunctionWriter _others;

    public ServedWasiStreamWriter(FrozenDictionary<string, HostWasiFunction> calls, IHostWasiFunctionWriter others)
    {
        _calls = calls ?? throw new ArgumentNullException(nameof(calls));
        _others = others ?? throw new ArgumentNullException(nameof(others));
    }

    public HostWasiFunction? Write(JavaScriptHostRequest request, WasmFunctionImport import)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(import);
        return import.WasiInterface is { } name && request.FindServed(name) is not null
            && _calls.TryGetValue($"{name}#{import.Name}", out var call)
                ? call
                : _others.Write(request, import);
    }
}
