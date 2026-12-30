// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Suspensions;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

internal sealed class SuspensionCollector(ISuspensionPointReader points) : ISuspensionCollector
{
    private readonly ISuspensionPointReader _points = points ?? throw new ArgumentNullException(nameof(points));

    public FrozenDictionary<string, ImmutableArray<SuspensionPoint>> Collect(IEnumerable<ManagedMethodBody> methods, IReadOnlySet<string> assemblies,
        IFieldRepository fields)
    {
        ArgumentNullException.ThrowIfNull(methods);
        ArgumentNullException.ThrowIfNull(assemblies);
        ArgumentNullException.ThrowIfNull(fields);
        return methods
            .Where(body => assemblies.Contains(body.Method.Definition.Key.Assembly.Name))
            .Select(body => (body.Method.CanonicalName, Points: _points.Read(body.Body, fields)))
            .Where(static method => !method.Points.IsEmpty)
            .ToFrozenDictionary(static method => method.CanonicalName, static method => method.Points, StringComparer.Ordinal);
    }
}
