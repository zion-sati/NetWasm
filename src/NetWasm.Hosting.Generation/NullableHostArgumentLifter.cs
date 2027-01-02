// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Lifts a nullable argument, which crosses as two Wasm values: whether it has a value, and the value.</summary>
public sealed class NullableHostArgumentLifter : IHostArgumentLifter
{
    private readonly IHostValueLifter _scalars;

    public NullableHostArgumentLifter(IHostValueLifter scalars) => _scalars = scalars ?? throw new ArgumentNullException(nameof(scalars));

    public HostArgument? Lift(string type, string name)
    {
        var value = $"{name}v";
        return NullableInteropType.Underlying(type) is { } underlying && _scalars.Lift(underlying, value) is { } lifted
            ? new([name, value], lifted with { Code = $"{name} === 0 ? null : {lifted.Code}" })
            : null;
    }
}
