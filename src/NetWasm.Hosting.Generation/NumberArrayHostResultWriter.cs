// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>Stores a number array as a block of memory the program frees, and its length.</summary>
public sealed class NumberArrayHostResultWriter : IHostResultWriter
{
    private readonly IReadOnlyDictionary<string, HostNumberArray> _arrays;
    private readonly HostInteropTargetLayout _layout;

    public NumberArrayHostResultWriter(IReadOnlyDictionary<string, HostNumberArray> arrays, HostInteropTargetLayout layout)
    {
        _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));
        _layout = layout ?? throw new ArgumentNullException(nameof(layout));
    }

    public HostExpression? Write(string type, string address, string value)
    {
        if (!_arrays.TryGetValue(type, out var array)) return null;
        var write = $"writeArray{_layout.ManagedReferenceSize * 8}";
        return new($"{write}(host, {address}, {array.Convert.Name}({value}, {array.Constructor}))",
            [new("host-result-writing.mjs", write), array.Convert]);
    }
}
