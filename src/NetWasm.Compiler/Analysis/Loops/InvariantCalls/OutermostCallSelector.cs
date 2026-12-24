// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Loops.InvariantCalls;

internal sealed class OutermostCallSelector : IOutermostCallSelector
{
    public ImmutableArray<MovableCall> Select(ImmutableArray<MovableCall> movable)
    {
        var moved = new Stack<MovableCall>();
        for (var index = movable.Length - 1; index >= 0; index--)
        {
            if (moved.TryPeek(out var outer) && movable[index].Call >= outer.First) continue;
            moved.Push(movable[index]);
        }
        return [.. moved];
    }
}
