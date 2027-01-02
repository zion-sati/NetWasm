// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Completes a task with a value whose handle ends once the program read it.</summary>
public sealed class HandleHostSettlingWriter : IHostSettlingWriter
{
    private static readonly HostHelper Helper = new("host-async-import.mjs", "settleHandle");

    private readonly IReadOnlyDictionary<string, HostHelper> _checks;

    public HandleHostSettlingWriter(IReadOnlyDictionary<string, HostHelper> checks) =>
        _checks = checks ?? throw new ArgumentNullException(nameof(checks));

    public HostExpression? Write(string type) =>
        _checks.TryGetValue(type, out var check) ? new($"settleHandle({check.Name})", [Helper, check]) : null;
}
