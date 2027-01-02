// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Generation;

/// <summary>Writes with the first of its writers that takes the type.</summary>
public sealed class CompositeHostResultWriter : IHostResultWriter
{
    private readonly ImmutableArray<IHostResultWriter> _writers;

    public CompositeHostResultWriter(IEnumerable<IHostResultWriter> writers)
    {
        ArgumentNullException.ThrowIfNull(writers);
        _writers = [.. writers];
    }

    public HostExpression? Write(string type, string address, string value) =>
        _writers.Select(writer => writer.Write(type, address, value)).FirstOrDefault(expression => expression is not null);
}
