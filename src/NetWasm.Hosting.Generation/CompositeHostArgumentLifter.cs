// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Generation;

/// <summary>Lifts with the first of its lifters that takes the type.</summary>
public sealed class CompositeHostArgumentLifter : IHostArgumentLifter
{
    private readonly ImmutableArray<IHostArgumentLifter> _lifters;

    public CompositeHostArgumentLifter(IEnumerable<IHostArgumentLifter> lifters)
    {
        ArgumentNullException.ThrowIfNull(lifters);
        _lifters = [.. lifters];
    }

    public HostArgument? Lift(string type, string name) =>
        _lifters.Select(lifter => lifter.Lift(type, name)).FirstOrDefault(argument => argument is not null);
}
