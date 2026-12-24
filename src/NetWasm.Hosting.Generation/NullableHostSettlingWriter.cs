// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Completes a task with a nullable.</summary>
public sealed class NullableHostSettlingWriter : IHostSettlingWriter
{
    private static readonly HostHelper Helper = new("host-async-import.mjs", "settleNullable");

    private readonly IHostHelperFinder _lowerers;

    public NullableHostSettlingWriter(IHostHelperFinder lowerers) => _lowerers = lowerers ?? throw new ArgumentNullException(nameof(lowerers));

    public HostExpression? Write(string type) =>
        NullableInteropType.Underlying(type) is { } underlying && _lowerers.Find(underlying) is { } lower
            ? new($"settleNullable({lower.Name})", [Helper, lower])
            : null;
}
