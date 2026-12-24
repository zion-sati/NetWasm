// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Targets filed under their type's own relationship key, each key's indexed by its targets' first type argument's (or
// element's) key, and the targets whose keys are unbounded, so a candidate classifies only the targets its keys admit
// (TypeRelationshipKeys). Instantiations of a generic definition the candidate reaches are filtered by their first type
// argument: every array type would otherwise be classified against every IEnumerable<T>, IList<T> and IReadOnlyList<T>
// in the program, and Newtonsoft.Json's program held over 12 GB of such pairs. An array's targets under the keys whose
// argument is its element are filtered one level further, by what the element admits of their argument's argument:
// every array of some IEnumerable<T> was classified against every other (about 5,000 targets a candidate on
// Devolutions' Avalonia sample, 380 million pairs). A key's targets are indexed by argument, so a candidate visits only
// those it admits: scanning each key's whole list filtered the same 175,000 runtime types for every candidate there,
// 840 of 916 s.
internal sealed class AssignableTargetIndex<T>(ITypeRelationshipKeyResolver keys)
{
    private readonly ITypeRelationshipKeyResolver _keys = keys ?? throw new ArgumentNullException(nameof(keys));
    private readonly Dictionary<string, KeyFiling> _byKey = new(StringComparer.Ordinal);
    private readonly List<T> _all = [];
    private readonly List<T> _unbounded = [];

    // Files the target under its type's keys.
    internal void Add(T target, CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(type);
        var keys = _keys.Resolve(type);
        _all.Add(target);
        if (keys.Unbounded)
        {
            _unbounded.Add(target);
            return;
        }
        if (!_byKey.TryGetValue(keys.Own, out var filing))
        {
            _byKey.Add(keys.Own, filing = new KeyFiling());
        }
        File(filing, new(target, keys.ArgumentKey, keys.NestedArgumentKey));
    }

    // The targets the candidate may be assignable to, each once, in a new list: every target in the order filed when
    // the candidate's keys are unbounded, otherwise those its keys admit and then the unbounded ones.
    internal List<T> Targets(CliTypeIdentity candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        var candidateKeys = _keys.Resolve(candidate);
        if (candidateKeys.Unbounded)
        {
            return [.. _all];
        }
        var targets = new List<T>();
        foreach (var key in candidateKeys.Reachable)
        {
            if (_byKey.GetValueOrDefault(key) is not { } filing)
            {
                continue;
            }
            IReadOnlySet<string>? admitted = null;
            var filtered = candidateKeys.Arguments?.TryGetValue(key, out admitted) == true && admitted is not null;
            var nested = candidateKeys.ElementKeys?.Contains(key) == true ? candidateKeys.ElementArguments : null;
            if (!filtered)
            {
                AddAdmitted(targets, filing.All, nested);
                continue;
            }
            // Those whose argument the set admits, and those without one.
            foreach (var argument in admitted!)
            {
                if (filing.ByArgument.GetValueOrDefault(argument) is { } filed) AddAdmitted(targets, filed, nested);
            }
            AddAdmitted(targets, filing.WithoutArgument, nested);
        }
        targets.AddRange(_unbounded);
        return targets;
    }

    // The filed targets whose nested argument the element's arguments admit, where they name one.
    private static void AddAdmitted(
        List<T> targets,
        List<FiledTarget> filed,
        IReadOnlyDictionary<string, IReadOnlySet<string>?>? nested)
    {
        foreach (var target in filed)
        {
            if (nested is null || target.Argument is null || target.NestedArgument is null ||
                nested.GetValueOrDefault(target.Argument) is not { } admittedNested ||
                admittedNested.Contains(target.NestedArgument))
            {
                targets.Add(target.Target);
            }
        }
    }

    private static void File(KeyFiling filing, FiledTarget target)
    {
        filing.All.Add(target);
        if (target.Argument is null)
        {
            filing.WithoutArgument.Add(target);
        }
        else if (filing.ByArgument.TryGetValue(target.Argument, out var filed))
        {
            filed.Add(target);
        }
        else
        {
            filing.ByArgument.Add(target.Argument, [target]);
        }
    }

    // One key's targets: all of them, and by argument key with those that have none.
    private sealed class KeyFiling
    {
        public List<FiledTarget> All { get; } = [];

        public List<FiledTarget> WithoutArgument { get; } = [];

        public Dictionary<string, List<FiledTarget>> ByArgument { get; } = new(StringComparer.Ordinal);
    }

    private sealed record FiledTarget(T Target, string? Argument, string? NestedArgument);
}
