// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation.Tests;

internal sealed class FixedLowerer(string takes) : IHostValueLowerer
{
    public HostExpression? Lower(string type, string value) => type == takes ? new($"low({value})", [new("m", "low")]) : null;
}
