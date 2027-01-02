// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Generation;

/// <summary>Lifts with the first of its lifters that takes the type.</summary>
public sealed class CompositeHostValueLifter : IHostValueLifter
{
    private readonly ImmutableArray<IHostValueLifter> _lifters;

    public CompositeHostValueLifter(IEnumerable<IHostValueLifter> lifters)
    {
        ArgumentNullException.ThrowIfNull(lifters);
        _lifters = [.. lifters];
    }

    public HostExpression? Lift(string type, string value) =>
        _lifters.Select(lifter => lifter.Lift(type, value)).FirstOrDefault(expression => expression is not null);
}
