// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// The groups of calls one finder has and another has not, each with the same calls.
internal sealed class UntriedFactoryCallFinder(IObjectFactoryCallFinder all, IObjectFactoryCallFinder tried) : IObjectFactoryCallFinder
{
    private readonly IObjectFactoryCallFinder _all = all ?? throw new ArgumentNullException(nameof(all));
    private readonly IObjectFactoryCallFinder _tried = tried ?? throw new ArgumentNullException(nameof(tried));

    public ImmutableArray<ImmutableHashSet<int>> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var groups = _all.Find(body);
        if (groups.IsEmpty) return groups;
        var tried = _tried.Find(body);
        return [.. groups.Where(group => !tried.Any(group.SetEquals))];
    }
}
