// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;

namespace NetWasm.Hosting.Generation;

/// <summary>The calls of a program that sends HTTP requests with <c>HttpClient</c>, which a generated host sends through fetch.</summary>
public sealed class HttpWasiFunctionWriter : IHostWasiFunctionWriter
{
    private const string Types = "wasi:http/types#";
    private const string Messages = "host-http-messages.mjs";
    // The bindings name the functions of every stream and future after the first function that has one.
    private const string Request = "[static]request.new";

    private static readonly FrozenDictionary<string, HostWasiFunction> Functions = new Dictionary<string, HostWasiFunction>(StringComparer.Ordinal)
    {
        ["wasi:http/client#[async-lower]send"] = Call("host-http-send.mjs", "send"),
        [Types + "fields_drop"] = Call(Messages, "dropResource"),
        [Types + "request_drop"] = Call(Messages, "dropResource"),
        [Types + "response_drop"] = Call(Messages, "dropResource"),
        // Requests go without options, but a program that takes edits keeps the call that would drop them.
        [Types + "request-options_drop"] = Call(Messages, "dropResource"),
        [Types + "[static]fields.from-list"] = Call(Messages, "fieldsFromList"),
        [Types + "[method]fields.copy-all"] = Call(Messages, "copyFields"),
        [Types + Request] = Call(Messages, "createRequest"),
        [Types + "[method]request.set-method"] = Call(Messages, "setMethod"),
        [Types + "[method]request.set-scheme"] = Call(Messages, "setScheme"),
        [Types + "[method]request.set-authority"] = Call(Messages, "setAuthority"),
        [Types + "[method]request.set-path-with-query"] = Call(Messages, "setPathWithQuery"),
        [Types + "[method]response.get-status-code"] = Call(Messages, "getStatusCode"),
        [Types + "[method]response.get-headers"] = Call(Messages, "getHeaders"),
        [Types + "[static]response.consume-body"] = Call(Messages, "consumeResponse"),
        [Types + "[stream-new-0]" + Request] = Part("streams.open"),
        [Types + "[async-lower][stream-read-0]" + Request] = Part("streams.read"),
        [Types + "[async-lower][stream-write-0]" + Request] = Part("streams.write"),
        [Types + "[stream-cancel-read-0]" + Request] = Part("streams.cancelRead"),
        [Types + "[stream-cancel-write-0]" + Request] = Part("streams.cancelWrite"),
        [Types + "[stream-drop-readable-0]" + Request] = Part("streams.endRead"),
        [Types + "[stream-drop-writable-0]" + Request] = Part("streams.endWrite"),
        [Types + "[future-new-1]" + Request] = Part("futures.open"),
        [Types + "[async-lower][future-read-1]" + Request] = Call(Messages, "readTrailersFuture"),
        [Types + "[async-lower][future-write-1]" + Request] = Call(Messages, "writeTrailersFuture"),
        [Types + "[future-drop-readable-1]" + Request] = Part("futures.endRead"),
        [Types + "[future-drop-writable-1]" + Request] = Part("futures.endWrite"),
        [Types + "[future-new-2]" + Request] = Part("futures.open"),
        [Types + "[async-lower][future-read-2]" + Request] = Call(Messages, "readOutcomeFuture"),
        [Types + "[async-lower][future-write-2]" + Request] = Call(Messages, "writeOutcomeFuture"),
        [Types + "[future-drop-readable-2]" + Request] = Part("futures.endRead"),
        [Types + "[future-drop-writable-2]" + Request] = Part("futures.endWrite"),
    }.ToFrozenDictionary(StringComparer.Ordinal);

    private readonly IHostWasiFunctionWriter _others;

    public HttpWasiFunctionWriter(IHostWasiFunctionWriter others) =>
        _others = others ?? throw new ArgumentNullException(nameof(others));

    public HostWasiFunction? Write(JavaScriptHostRequest request, WasmFunctionImport import)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(import);
        return Functions.TryGetValue($"{import.WasiInterface}#{import.Name}", out var function) ? function : _others.Write(request, import);
    }

    private static HostWasiFunction Call(string module, string helper) => new(new($"{helper}(http)", [new(module, helper)]), HostWasiStates.Http);

    private static HostWasiFunction Part(string member) => new(new("http." + member), HostWasiStates.Http);
}
