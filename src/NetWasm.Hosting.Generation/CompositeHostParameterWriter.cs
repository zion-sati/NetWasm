// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Generation;

/// <summary>Writes with the first of its writers that takes the type.</summary>
public sealed class CompositeHostParameterWriter : IHostParameterWriter
{
    private readonly ImmutableArray<IHostParameterWriter> _writers;

    public CompositeHostParameterWriter(IEnumerable<IHostParameterWriter> writers)
    {
        ArgumentNullException.ThrowIfNull(writers);
        _writers = [.. writers];
    }

    public HostParameter? Write(string type, string argument, string variable) =>
        _writers.Select(writer => writer.Write(type, argument, variable)).FirstOrDefault(parameter => parameter is not null);
}
