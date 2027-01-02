// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>Writes with the first of its writers that takes the exported.</summary>
public sealed class CompositeHostExportWriter : IHostExportWriter
{
    private readonly ImmutableArray<IHostExportWriter> _writers;

    public CompositeHostExportWriter(IEnumerable<IHostExportWriter> writers)
    {
        ArgumentNullException.ThrowIfNull(writers);
        _writers = [.. writers];
    }

    public HostExpression? Write(HostInteropExport exported) =>
        _writers.Select(writer => writer.Write(exported)).FirstOrDefault(expression => expression is not null);
}
