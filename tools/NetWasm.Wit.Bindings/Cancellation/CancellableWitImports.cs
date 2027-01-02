// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Wit.Bindings.Cancellation;

public sealed class CancellableWitImports : IWitImportCancellation
{
    public string Sent => "__sent";

    public string AddParameter(string parameters, string token)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        var parameter = $"global::System.Threading.CancellationToken {token}";
        return parameters.Length == 0 ? parameter : $"{parameters}, {parameter}";
    }

    public IReadOnlyList<string> Begin(string? sent, string token)
    {
        var check = $"{token}.ThrowIfCancellationRequested();";
        return sent is null ? [check] : [check, $"var {sent} = new WitSentHandles();"];
    }

    public string Await(string invocation, string? sent, string token) =>
        $"await CanonicalAbi.AwaitSubtask({invocation}, {sent ?? "null"}, {token})";
}
