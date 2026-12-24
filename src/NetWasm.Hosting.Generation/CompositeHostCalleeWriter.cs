// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>Writes with the first of its writers that knows the import.</summary>
public sealed class CompositeHostCalleeWriter : IHostCalleeWriter
{
    private readonly ImmutableArray<IHostCalleeWriter> _writers;

    public CompositeHostCalleeWriter(IEnumerable<IHostCalleeWriter> writers)
    {
        ArgumentNullException.ThrowIfNull(writers);
        _writers = [.. writers];
    }

    public HostExpression? Write(HostInteropImport import) =>
        _writers.Select(writer => writer.Write(import)).FirstOrDefault(expression => expression is not null);
}
