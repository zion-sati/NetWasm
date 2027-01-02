// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Passes a nullable as two Wasm values: whether it has a value, and the value or its type's default.</summary>
public sealed class NullableHostParameterWriter : IHostParameterWriter
{
    private readonly IHostValueLowerer _scalars;

    public NullableHostParameterWriter(IHostValueLowerer scalars) => _scalars = scalars ?? throw new ArgumentNullException(nameof(scalars));

    public HostParameter? Write(string type, string argument, string variable) =>
        NullableInteropType.Underlying(type) is { } underlying && _scalars.Lower(underlying, argument) is { } lowered
            ? new([variable, $"{variable}v"], $"{variable} = {argument} == null ? 0 : 1; {variable}v = {lowered.Code};", null, null, lowered.Helpers)
            : null;
}
