// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Stores a value as a handle the program releases or keeps.</summary>
public sealed class HandleHostResultWriter : IHostResultWriter
{
    private static readonly HostHelper Helper = new("host-result-writing.mjs", "writeHandle");

    private readonly IReadOnlyDictionary<string, HostHelper> _checks;

    public HandleHostResultWriter(IReadOnlyDictionary<string, HostHelper> checks) =>
        _checks = checks ?? throw new ArgumentNullException(nameof(checks));

    public HostExpression? Write(string type, string address, string value) => _checks.TryGetValue(type, out var check)
        ? new($"writeHandle(host, {address}, {check.Name}({value}))", [Helper, check])
        : null;
}
