// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.LocalValues;

// Two locals stay in one class where they differ by the same number both ways. Most hold the same both ways, and a class named
// after a local that is in it both ways keeps its name, which needs no search for the others in it.
internal sealed class HeldValueJoiner : IHeldValueJoiner
{
    public ImmutableArray<HeldValue> Join(ImmutableArray<HeldValue> first, ImmutableArray<HeldValue> second)
    {
        var classes = new Dictionary<(int First, int Second, int Difference), int>();
        var joined = ImmutableArray.CreateBuilder<HeldValue>(first.Length);
        for (var local = 0; local < first.Length; local++)
        {
            var (before, after) = (first[local], second[local]);
            if (before == after && (before.Class == HeldValue.Constant || Names(first, before.Class) && Names(second, before.Class)))
            {
                joined.Add(before);
                continue;
            }
            var key = (before.Class, after.Class, unchecked(before.Offset - after.Offset));
            if (!classes.TryGetValue(key, out var named)) classes.Add(key, named = local);
            joined.Add(new(named, unchecked(before.Offset - first[named].Offset)));
        }
        return joined.MoveToImmutable();
    }

    private static bool Names(ImmutableArray<HeldValue> held, int local) => local < held.Length && held[local] == new HeldValue(local, 0);
}
