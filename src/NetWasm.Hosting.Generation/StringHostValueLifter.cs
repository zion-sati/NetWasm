// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>Lifts a managed string, read from the program's memory at the layout's offsets.</summary>
public sealed class StringHostValueLifter : IHostValueLifter
{
    private static readonly HostHelper Helper = new("host-value-lifting.mjs", "liftString");

    private readonly IHostAddressWriter _addresses;
    private readonly HostInteropTargetLayout _layout;

    public StringHostValueLifter(IHostAddressWriter addresses, HostInteropTargetLayout layout)
    {
        _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
        _layout = layout ?? throw new ArgumentNullException(nameof(layout));
    }

    public HostExpression? Lift(string type, string value) => type == "string"
        ? new($"liftString(host, {_addresses.Write(value)}, {_layout.StringLengthOffset}, {_layout.StringDataOffset})", [Helper])
        : null;
}
