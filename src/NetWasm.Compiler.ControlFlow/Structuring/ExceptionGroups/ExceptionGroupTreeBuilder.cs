// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

internal sealed class ExceptionGroupTreeBuilder(
    IExceptionGroupParentFinder parents,
    IExceptionScopeFinder scopes) : IExceptionGroupTreeBuilder
{
    private readonly IExceptionGroupParentFinder _parents = parents ?? throw new ArgumentNullException(nameof(parents));
    private readonly IExceptionScopeFinder _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));

    public ExceptionGroupTree Build(IReadOnlyList<ExceptionGroupSource> groups)
    {
        var placements = _parents.Find(groups).ToDictionary(
            nested => nested.Key,
            nested => new ExceptionGroupPlacement(nested.Value, _scopes.Find(nested.Value, nested.Key)!.Value));
        var children = groups
            .Where(placements.ContainsKey)
            .OrderBy(group => group.TryOffset)
            .ToLookup(group => placements[group].Parent);
        return new(
            groups,
            [.. groups.Where(group => !placements.ContainsKey(group)).OrderBy(group => group.TryOffset)],
            groups.ToDictionary(group => group, group => children[group].ToArray()),
            placements);
    }
}
