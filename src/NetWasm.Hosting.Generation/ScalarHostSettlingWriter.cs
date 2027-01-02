// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Completes a task with a scalar.</summary>
public sealed class ScalarHostSettlingWriter : IHostSettlingWriter
{
    private static readonly HostHelper Helper = new("host-async-import.mjs", "settleScalar");

    private readonly IHostHelperFinder _lowerers;

    public ScalarHostSettlingWriter(IHostHelperFinder lowerers) => _lowerers = lowerers ?? throw new ArgumentNullException(nameof(lowerers));

    public HostExpression? Write(string type) =>
        _lowerers.Find(type) is { } lower ? new($"settleScalar({lower.Name})", [Helper, lower]) : null;
}
