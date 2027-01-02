// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Lifts a nullable an export returns: the address of a record in the program's memory.</summary>
public sealed class NullableHostValueLifter : IHostValueLifter
{
    private static readonly HostHelper Helper = new("host-value-lifting.mjs", "liftNullable");

    private readonly IHostHelperFinder _readers;
    private readonly IHostAddressWriter _addresses;

    public NullableHostValueLifter(IHostHelperFinder readers, IHostAddressWriter addresses)
    {
        _readers = readers ?? throw new ArgumentNullException(nameof(readers));
        _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
    }

    public HostExpression? Lift(string type, string value) =>
        NullableInteropType.Underlying(type) is { } underlying && _readers.Find(underlying) is { } reader
            ? new($"liftNullable(host, {_addresses.Write(value)}, {reader.Name})", [Helper, reader])
            : null;
}
