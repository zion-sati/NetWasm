// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Lifts a JavaScript object the program keeps by its handle: a JSObject's, or a subscription.</summary>
public sealed class ObjectHostValueLifter : IHostValueLifter
{
    private static readonly HostHelper Helper = new("host-value-lifting.mjs", "liftObject");

    public HostExpression? Lift(string type, string value) =>
        type is "object" or "subscription" ? new($"liftObject(host, {value})", [Helper]) : null;
}
