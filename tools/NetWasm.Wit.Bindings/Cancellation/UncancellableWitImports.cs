// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Wit.Bindings.Cancellation;

public sealed class UncancellableWitImports : IWitImportCancellation
{
    public string? Sent => null;

    public string AddParameter(string parameters, string token) => parameters;

    public IReadOnlyList<string> Begin(string? sent, string token) => [];

    public string Await(string invocation, string? sent, string token) => $"await CanonicalAbi.AwaitSubtask({invocation})";
}
