// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation;

/// <summary>Lifts an argument that crosses as one Wasm value.</summary>
public sealed class ValueHostArgumentLifter : IHostArgumentLifter
{
    private readonly IHostValueLifter _lifter;

    public ValueHostArgumentLifter(IHostValueLifter lifter) => _lifter = lifter ?? throw new ArgumentNullException(nameof(lifter));

    public HostArgument? Lift(string type, string name) =>
        _lifter.Lift(type, name) is { } value ? new([name], value) : null;
}
