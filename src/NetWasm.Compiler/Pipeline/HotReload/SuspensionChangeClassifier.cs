// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// A waiting call knows its place by a number and its values by where it keeps them, so both have to be what they were. The
/// code before a place may differ, an edit of the awaited call or the yielded value, unless the method had that code at
/// another place or has the old code there now: then the place moved. Places after all the old ones move none of them.
/// </summary>
internal sealed class SuspensionChangeClassifier : ISuspensionChangeClassifier
{
    public bool Keeps(ImmutableArray<SuspensionPoint> before, ImmutableArray<SuspensionPoint> now)
    {
        if (now.Length < before.Length) return false;
        if (now.Length > before.Length) return now.Take(before.Length).SequenceEqual(before);
        var had = before.Select(static point => point.Place).ToHashSet();
        var has = now.Select(static point => point.Place).ToHashSet();
        return before.Zip(now).All(pair => pair.First with { Place = "" } == pair.Second with { Place = "" } &&
            (pair.First.Place == pair.Second.Place || !had.Contains(pair.Second.Place) && !has.Contains(pair.First.Place)));
    }
}
