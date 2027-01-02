// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Wit.Bindings.Cancellation;

// One method of an async import. `token` names its cancellation token, and `sent` the variable that keeps the handles it
// passes, or is null for a call that passes none.
public interface IWitImportCancellation
{
    // The variable that keeps the handles a call passes, or null for a method that need not take them back.
    string? Sent { get; }

    // The method's parameter list with what cancellation adds to it.
    string AddParameter(string parameters, string token);

    // What the method does before it lowers its arguments.
    IReadOnlyList<string> Begin(string? sent, string token);

    // The expression that waits for the call.
    string Await(string invocation, string? sent, string token);
}
