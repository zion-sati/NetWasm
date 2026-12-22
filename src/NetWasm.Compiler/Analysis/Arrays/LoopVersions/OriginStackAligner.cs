// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

internal sealed class OriginStackAligner : IOriginStackAligner
{
    public void Align(
        List<ValueOrigin> origins,
        Dictionary<int, ValueOrigin> copies,
        IReadOnlyDictionary<int, ValueOrigin> seed,
        ImmutableArray<CliValueKind> stack)
    {
        if (origins.Count == stack.Length) return;
        origins.Clear();
        copies.Clear();
        foreach (var (local, sum) in seed) copies.Add(local, sum);
        origins.AddRange(Enumerable.Repeat(ValueOrigin.Unknown, stack.Length));
    }
}
