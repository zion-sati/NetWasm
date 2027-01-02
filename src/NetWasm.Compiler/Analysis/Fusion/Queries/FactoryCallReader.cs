// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// The calls that make objects.
internal sealed class FactoryCallReader(IObjectFactoryCallFinder factories) : IQueryCallReader
{
    private readonly IObjectFactoryCallFinder _factories = factories ?? throw new ArgumentNullException(nameof(factories));

    public ImmutableArray<QueryCalls> Read(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var groups = _factories.Find(body);
        if (groups.IsEmpty) return [];
        var lines = body.Instructions.ToDictionary(static instruction => instruction.Offset, static instruction => instruction.LineOffset);
        return [.. groups.Select(calls => new QueryCalls(calls, [.. calls.Select(call => lines[call])]))];
    }
}
