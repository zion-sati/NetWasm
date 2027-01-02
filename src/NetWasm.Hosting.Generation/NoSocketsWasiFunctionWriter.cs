// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;

namespace NetWasm.Hosting.Generation;

/// <summary>
/// Answers the socket functions of a program for a host without sockets: a new socket is not supported and a name lookup
/// fails, so the program runs and only such a call fails. SslStream asks for no TLS here, but a program can still import
/// it. Every other import is the next writer's.
/// </summary>
public sealed class NoSocketsWasiFunctionWriter : IHostWasiFunctionWriter
{
    private const string Types = "wasi:sockets/types";
    private const string Lookup = "wasi:sockets/ip-name-lookup";

    private static readonly HostWasiFunction NewSocket = new(Call("refuseSocket(canonical)", "refuseSocket"), null);

    private static readonly FrozenDictionary<string, HostWasiFunction> Functions = new Dictionary<string, HostWasiFunction>(StringComparer.Ordinal)
    {
        [Types + "#[static]tcp-socket.create"] = NewSocket,
        [Types + "#[static]udp-socket.create"] = NewSocket,
        [Lookup + "#[async-lower]resolve-addresses"] = new(Call("refuseLookup(canonical)", "refuseLookup"), null),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    // Their functions need a socket or a TLS connection, which the program never has, or make a TLS connection.
    private static readonly FrozenSet<string> Interfaces =
        new[] { Types, Lookup, "wasi:tls/types", "wasi:tls/client" }.ToFrozenSet(StringComparer.Ordinal);

    private static readonly HostWasiFunction Unexpected = new(Call("unexpectedSocket", "unexpectedSocket"), null);

    private readonly IHostWasiFunctionWriter _others;

    public NoSocketsWasiFunctionWriter(IHostWasiFunctionWriter others) =>
        _others = others ?? throw new ArgumentNullException(nameof(others));

    public HostWasiFunction? Write(JavaScriptHostRequest request, WasmFunctionImport import)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(import);
        return import.WasiInterface is { } name && Interfaces.Contains(name)
            ? Functions.GetValueOrDefault($"{name}#{import.Name}", Unexpected)
            : _others.Write(request, import);
    }

    private static HostExpression Call(string code, string helper) => new(code, [new("host-wasi-no-sockets.mjs", helper)]);
}
