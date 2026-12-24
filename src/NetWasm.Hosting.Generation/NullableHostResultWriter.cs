// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Stores a nullable's record: whether it has a value, then the value.</summary>
public sealed class NullableHostResultWriter : IHostResultWriter
{
    private static readonly HostHelper Helper = new("host-result-writing.mjs", "writeNullable");

    private readonly IHostHelperFinder _lowerers;
    private readonly IHostHelperFinder _stores;

    public NullableHostResultWriter(IHostHelperFinder lowerers, IHostHelperFinder stores)
    {
        _lowerers = lowerers ?? throw new ArgumentNullException(nameof(lowerers));
        _stores = stores ?? throw new ArgumentNullException(nameof(stores));
    }

    public HostExpression? Write(string type, string address, string value) =>
        NullableInteropType.Underlying(type) is { } underlying && _lowerers.Find(underlying) is { } lower
            && _stores.Find(underlying) is { } store
            ? new($"writeNullable(host, {address}, {value}, {store.Name}, {lower.Name})", [Helper, store, lower])
            : null;
}
