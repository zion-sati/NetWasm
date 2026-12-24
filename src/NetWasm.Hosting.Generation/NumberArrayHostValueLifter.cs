// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>Lifts a number array: a copy of its elements.</summary>
public sealed class NumberArrayHostValueLifter : IHostValueLifter
{
    private readonly IReadOnlyDictionary<string, HostNumberArray> _arrays;
    private readonly IHostAddressWriter _addresses;
    private readonly HostInteropTargetLayout _layout;

    public NumberArrayHostValueLifter(IReadOnlyDictionary<string, HostNumberArray> arrays, IHostAddressWriter addresses,
        HostInteropTargetLayout layout)
    {
        _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));
        _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
        _layout = layout ?? throw new ArgumentNullException(nameof(layout));
    }

    public HostExpression? Lift(string type, string value)
    {
        if (!_arrays.TryGetValue(type, out var array)) return null;
        // The array's pointer to its elements is read from memory, at the program's pointer size.
        var function = $"liftArray{_layout.ManagedReferenceSize * 8}";
        return new($"{function}(host, {_addresses.Write(value)}, {_layout.ArrayLengthOffset}, {_layout.ArrayDataPointerOffset}, {array.Constructor})",
            [new("host-value-lifting.mjs", function)]);
    }
}
