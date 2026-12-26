// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>Lifts a span argument: a typed array over its elements in the program's memory.</summary>
public sealed class MemoryViewHostArgumentLifter : IHostArgumentLifter
{
    private readonly IReadOnlyDictionary<string, string> _views;
    private readonly IHostAddressWriter _addresses;
    private readonly HostInteropTargetLayout _layout;

    public MemoryViewHostArgumentLifter(IReadOnlyDictionary<string, string> views, IHostAddressWriter addresses,
        HostInteropTargetLayout layout)
    {
        _views = views ?? throw new ArgumentNullException(nameof(views));
        _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
        _layout = layout ?? throw new ArgumentNullException(nameof(layout));
    }

    public HostArgument? Lift(string type, string name)
    {
        if (!_views.TryGetValue(type, out var constructor)) return null;
        var function = $"liftView{_layout.ManagedReferenceSize * 8}";
        return new([name],
            new($"{function}(host, {_addresses.Write(name)}, {_layout.SpanLengthOffset}, {_layout.SpanReferenceOffset}, {constructor})",
                [new("host-value-lifting.mjs", function)]));
    }
}
