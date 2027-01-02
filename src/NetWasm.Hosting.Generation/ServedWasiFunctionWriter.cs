// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Text.Json;

namespace NetWasm.Hosting.Generation;

/// <summary>
/// Serves the WASI interfaces an app has functions for with those functions, and the others as another writer does. An
/// interface is the app's as a whole: this never fills a gap with the host's own function.
/// </summary>
public sealed class ServedWasiFunctionWriter : IHostWasiFunctionWriter
{
    private readonly FrozenDictionary<string, FrozenDictionary<string, ServedWasiFunction>> _served;
    private readonly IServedFunctionCalleeWriter _callees;
    private readonly IHostWasiFunctionWriter _others;

    public ServedWasiFunctionWriter(
        FrozenDictionary<string, FrozenDictionary<string, ServedWasiFunction>> served,
        IServedFunctionCalleeWriter callees,
        IHostWasiFunctionWriter others)
    {
        _served = served ?? throw new ArgumentNullException(nameof(served));
        _callees = callees ?? throw new ArgumentNullException(nameof(callees));
        _others = others ?? throw new ArgumentNullException(nameof(others));
    }

    public HostWasiFunction? Write(JavaScriptHostRequest request, WasmFunctionImport import)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(import);
        if (import.WasiInterface is not { } name || request.FindServed(name) is not { } app)
        {
            return _others.Write(request, import);
        }
        if (!_served.TryGetValue(name, out var functions) || !functions.TryGetValue(import.Name, out var function)) return null;
        var callee = _callees.Write(app, function.JavaScriptName);
        var label = JsonEncodedText.Encode($"{name} {function.JavaScriptName}");
        return new(
            new($"serveFunction(host, \"{label}\", {function.Serve.Name}({function.Given}, {callee.Code}))",
                [new("host-served-functions.mjs", "serveFunction"), function.Serve, .. callee.Helpers]),
            function.State);
    }
}
