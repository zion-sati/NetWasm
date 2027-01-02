// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Completes a task without a result.</summary>
public sealed class VoidHostSettlingWriter : IHostSettlingWriter
{
    public HostExpression? Write(string type) =>
        type == "void" ? new("settleVoid", [new("host-async-import.mjs", "settleVoid")]) : null;
}
