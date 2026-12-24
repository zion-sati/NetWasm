// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

// Each method's place in the reduction's bodies (-1 for none), by name, remembered by method model and by targets
// array: sites' targets arrays share their slot use's targets, so one model is asked about many times, and its canonical
// name is hashed only the first time.
internal sealed class MethodPlaces(Dictionary<string, int> positions)
{
    private readonly Dictionary<MethodInstanceModel, int> _methods = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<ImmutableArray<DispatchTargetModel>, int[]> _targets = [];

    internal bool TryFind(string name, out int position) => positions.TryGetValue(name, out position);

    internal int Of(MethodInstanceModel method)
    {
        if (_methods.TryGetValue(method, out var place)) return place;
        _methods.Add(method, place = positions.TryGetValue(method.CanonicalName, out var position) ? position : -1);
        return place;
    }

    // The places of a targets array's methods, found once a reduction for each array.
    internal int[] Of(ImmutableArray<DispatchTargetModel> targets)
    {
        if (_targets.TryGetValue(targets, out var places)) return places;
        var found = new List<int>(targets.Length);
        foreach (var target in targets)
        {
            var position = Of(target.Method);
            if (position >= 0) found.Add(position);
        }
        _targets.Add(targets, places = [.. found]);
        return places;
    }
}
