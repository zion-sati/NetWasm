// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Objects;

/// <summary>
/// The runs of each type the program tests for, by its canonical name, planned at the first test for it. The types a test
/// matches depend on its target alone, and a program tests few targets at many sites.
/// </summary>
internal sealed class TypeTestRunLookup : IEntryLookup<string, TypeTestRuns>
{
    private readonly Dictionary<string, Lazy<TypeTestRuns>> _byTarget = new(StringComparer.Ordinal);

    public TypeTestRunLookup(IEnumerable<TypeTestSiteModel> sites, ITypeTestRunPlanner planner)
    {
        ArgumentNullException.ThrowIfNull(sites);
        ArgumentNullException.ThrowIfNull(planner);
        foreach (var site in sites)
        {
            _byTarget.TryAdd(site.TargetType.CanonicalName,
                new(() => planner.Plan(site.TargetType, site.MatchingTypes), LazyThreadSafetyMode.ExecutionAndPublication));
        }
    }

    public bool TryGetValue(string key, [MaybeNullWhen(false)] out TypeTestRuns value)
    {
        var tested = _byTarget.TryGetValue(key, out var runs);
        value = tested ? runs!.Value : null;
        return tested;
    }
}
