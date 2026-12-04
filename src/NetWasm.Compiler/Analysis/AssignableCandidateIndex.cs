// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Items filed under every relationship key their type reaches, so a target classifies only the items filed under its
// own key and the items whose type's keys are unbounded: a target whose key is not among a type's keys is never
// assignable from it (TypeRelationshipKeys). An unbounded target classifies every item. Classifying every item against
// every target was quadratic in the program's types. Building it resolves every item's keys; asking reads only, from
// any thread.
internal sealed class AssignableCandidateIndex<T>
{
    private readonly IReadOnlyList<T> _items;
    private readonly ITypeRelationshipKeyResolver _keys;
    private readonly Dictionary<string, List<int>> _byKey = new(StringComparer.Ordinal);
    private readonly List<int> _unbounded = [];

    internal AssignableCandidateIndex(
        IReadOnlyList<T> items,
        Func<T, CliTypeIdentity> typeOf,
        ITypeRelationshipKeyResolver keys)
    {
        _items = items ?? throw new ArgumentNullException(nameof(items));
        ArgumentNullException.ThrowIfNull(typeOf);
        _keys = keys ?? throw new ArgumentNullException(nameof(keys));
        for (var position = 0; position < items.Count; position++)
        {
            var reached = keys.Resolve(typeOf(items[position]));
            if (reached.Unbounded)
            {
                _unbounded.Add(position);
                continue;
            }
            foreach (var key in reached.Reachable)
            {
                if (!_byKey.TryGetValue(key, out var filed))
                {
                    _byKey.Add(key, filed = []);
                }
                filed.Add(position);
            }
        }
    }

    // The items whose types the target may be assignable from, in the order given.
    internal IEnumerable<T> Candidates(CliTypeIdentity target) => Candidates(_keys.Resolve(target));

    internal IEnumerable<T> Candidates(TypeRelationshipKeys target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return target.Unbounded ? _items : Merged(_byKey.GetValueOrDefault(target.Own) ?? [], _unbounded);
    }

    // The two ascending position lists as one, in order; no position is in both.
    private IEnumerable<T> Merged(List<int> filed, List<int> unbounded)
    {
        var (left, right) = (0, 0);
        while (left < filed.Count || right < unbounded.Count)
        {
            yield return _items[right == unbounded.Count || left < filed.Count && filed[left] < unbounded[right]
                ? filed[left++]
                : unbounded[right++]];
        }
    }
}
