// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

public sealed class ScalarHostParameterWriter : IHostParameterWriter
{
    private readonly IHostValueLowerer _lowerer;

    public ScalarHostParameterWriter(IHostValueLowerer lowerer) =>
        _lowerer = lowerer ?? throw new ArgumentNullException(nameof(lowerer));

    public HostParameter? Write(string type, string argument, string variable) =>
        _lowerer.Lower(type, argument) is { } lowered
            ? new([variable], $"{variable} = {lowered.Code};", null, null, lowered.Helpers)
            : null;
}
