// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Lifts a value the program made for JavaScript, whose handle ends as it is read.</summary>
public sealed class GivenHostValueLifter : IHostValueLifter
{
    private static readonly HostHelper Helper = new("host-value-lifting.mjs", "takeHandle");

    public HostExpression? Lift(string type, string value) =>
        type is "any" or "error" or "any[]" or "string[]" or "object[]" or "memory-view"
            ? new($"takeHandle(host, {value})", [Helper])
            : null;
}
