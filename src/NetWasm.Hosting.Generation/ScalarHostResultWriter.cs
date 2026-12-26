// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Stores a scalar at its Wasm type's width.</summary>
public sealed class ScalarHostResultWriter : IHostResultWriter
{
    private readonly IHostValueLowerer _lowerer;
    private readonly IHostHelperFinder _stores;

    public ScalarHostResultWriter(IHostValueLowerer lowerer, IHostHelperFinder stores)
    {
        _lowerer = lowerer ?? throw new ArgumentNullException(nameof(lowerer));
        _stores = stores ?? throw new ArgumentNullException(nameof(stores));
    }

    public HostExpression? Write(string type, string address, string value) =>
        _lowerer.Lower(type, value) is { } lowered && _stores.Find(type) is { } store
            ? new($"{store.Name}(host, {address}, {lowered.Code})", [store, .. lowered.Helpers])
            : null;
}
