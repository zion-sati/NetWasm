// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Hosting.Generation;

/// <summary>Writes with the first of its writers that takes the import.</summary>
public sealed class CompositeHostImportWriter : IHostImportWriter
{
    private readonly ImmutableArray<IHostImportWriter> _writers;

    public CompositeHostImportWriter(IEnumerable<IHostImportWriter> writers)
    {
        ArgumentNullException.ThrowIfNull(writers);
        _writers = [.. writers];
    }

    public HostExpression? Write(HostInteropImport import, string callee) =>
        _writers.Select(writer => writer.Write(import, callee)).FirstOrDefault(expression => expression is not null);
}
