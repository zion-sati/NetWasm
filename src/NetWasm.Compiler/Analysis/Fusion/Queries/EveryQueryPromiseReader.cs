// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// For queries that were chosen by what becomes of their objects.
internal sealed class EveryQueryPromiseReader : IQueryPromiseReader
{
    public ImmutableArray<bool> Read(CilMethodBody body, CilMethodBody opened, ImmutableArray<ImmutableHashSet<int>> owners) =>
        [.. owners.Select(static _ => true)];
}
