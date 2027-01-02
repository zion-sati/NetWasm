// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Generation;

/// <summary>Writes with the first of its writers that takes the type.</summary>
public sealed class CompositeHostSettlingWriter : IHostSettlingWriter
{
    private readonly ImmutableArray<IHostSettlingWriter> _writers;

    public CompositeHostSettlingWriter(IEnumerable<IHostSettlingWriter> writers)
    {
        ArgumentNullException.ThrowIfNull(writers);
        _writers = [.. writers];
    }

    public HostExpression? Write(string type) =>
        _writers.Select(writer => writer.Write(type)).FirstOrDefault(expression => expression is not null);
}
