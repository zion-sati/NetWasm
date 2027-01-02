// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>Completes a task with a number array.</summary>
public sealed class NumberArrayHostSettlingWriter : IHostSettlingWriter
{
    private readonly IReadOnlyDictionary<string, HostNumberArray> _arrays;
    private readonly HostInteropTargetLayout _layout;

    public NumberArrayHostSettlingWriter(IReadOnlyDictionary<string, HostNumberArray> arrays, HostInteropTargetLayout layout)
    {
        _arrays = arrays ?? throw new ArgumentNullException(nameof(arrays));
        _layout = layout ?? throw new ArgumentNullException(nameof(layout));
    }

    public HostExpression? Write(string type)
    {
        if (!_arrays.TryGetValue(type, out var array)) return null;
        var settle = $"settleArray{_layout.ManagedReferenceSize * 8}";
        return new($"{settle}({array.Convert.Name}, {array.Constructor})", [new("host-async-import.mjs", settle), array.Convert]);
    }
}
