// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>
/// Sends the requests of a program with the app's own <c>wasi:http/client</c>. The program's fields, requests and responses
/// stay the host's; the app gets them as objects of <c>wasi:http/types</c>, whose classes are the app's if it serves that
/// interface as well. Every other import is another writer's.
/// </summary>
public sealed class ServedHttpWasiFunctionWriter : IHostWasiFunctionWriter
{
    public const string Client = "wasi:http/client";
    public const string Types = "wasi:http/types";

    private const string Served = "host-served-http.mjs";
    private const string OwnClasses = "http-messages.mjs";
    private static readonly string[] Classes = ["Fields", "Request", "Response"];

    private readonly IServedFunctionCalleeWriter _functions;
    private readonly IServedFunctionCalleeWriter _classes;
    private readonly IHostWasiFunctionWriter _requests;
    private readonly IHostWasiFunctionWriter _others;

    /// <param name="functions">Writes the app's function that sends a request.</param>
    /// <param name="classes">Writes the classes of an app that has its own.</param>
    /// <param name="requests">Writes the calls that make a request and read a response.</param>
    /// <param name="others">Writes the imports of a program whose requests the app does not send.</param>
    public ServedHttpWasiFunctionWriter(
        IServedFunctionCalleeWriter functions,
        IServedFunctionCalleeWriter classes,
        IHostWasiFunctionWriter requests,
        IHostWasiFunctionWriter others)
    {
        _functions = functions ?? throw new ArgumentNullException(nameof(functions));
        _classes = classes ?? throw new ArgumentNullException(nameof(classes));
        _requests = requests ?? throw new ArgumentNullException(nameof(requests));
        _others = others ?? throw new ArgumentNullException(nameof(others));
    }

    public HostWasiFunction? Write(JavaScriptHostRequest request, WasmFunctionImport import)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(import);
        if (import.WasiInterface is not (Client or Types) || request.FindServed(Client) is not { } client)
        {
            return _others.Write(request, import);
        }
        return import.Name switch
        {
            "[async-lower]send" => Send(client, request.FindServed(Types)),
            "[async-lower][future-read-1][static]request.new" => Read("readServedTrailers"),
            "[async-lower][future-read-2][static]request.new" => Read("readServedOutcome"),
            _ => _requests.Write(request, import),
        };
    }

    private HostWasiFunction Send(ServedWasiInterface client, ServedWasiInterface? types)
    {
        var send = _functions.Write(client, "send");
        var classes = Classes.Select(name => (Name: name, Class: types is null ? OwnClass(name) : _classes.Write(types, name))).ToArray();
        var given = string.Join(", ", classes.Select(item => $"{item.Name}: {item.Class.Code}"));
        return new(
            new($"serveSend(http, host, {{ {given} }}, {send.Code})",
                [new(Served, "serveSend"), .. classes.SelectMany(item => item.Class.Helpers), .. send.Helpers]),
            HostWasiStates.Http);
    }

    // Under another name: JavaScript has a Request and a Response itself.
    private static HostExpression OwnClass(string name) => new("Http" + name, [new(OwnClasses, name) { Alias = "Http" + name }]);

    private static HostWasiFunction Read(string helper) => new(new($"{helper}(http)", [new(Served, helper)]), HostWasiStates.Http);
}
