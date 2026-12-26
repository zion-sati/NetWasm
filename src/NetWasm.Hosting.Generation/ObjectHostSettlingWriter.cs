// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Completes a task with an object whose handle its JSObject keeps.</summary>
public sealed class ObjectHostSettlingWriter : IHostSettlingWriter
{
    public HostExpression? Write(string type) =>
        type == "object" ? new("settleObject", [new("host-async-import.mjs", "settleObject")]) : null;
}
