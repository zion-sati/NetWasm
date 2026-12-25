// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.Loops;

// For a pass that computes a value ahead of a Roslyn loop only where every iteration computes it.
internal sealed class SkippableLoopInstructionFinder(ILoopExitFinder exits) : ISkippableLoopInstructionFinder
{
    private readonly ILoopExitFinder _exits = exits ?? throw new ArgumentNullException(nameof(exits));

    public bool[] Find(MethodBranchLayout layout, bool[] handlers, RoslynLoop loop)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(handlers);
        var (jump, _, end) = loop;
        var leaves = _exits.Find(layout, loop);
        // Each forward branch adds one at its successor and takes it back at its landing.
        var arms = new int[end - jump + 1];
        for (var source = jump + 1; source <= end; source++)
        {
            var target = layout.Targets[source];
            if (target <= source || target > end || leaves[target - jump - 1]) continue;
            arms[source + 1 - jump - 1]++;
            arms[target - jump - 1]--;
        }
        var skippable = new bool[end - jump];
        var depth = 0;
        for (var index = jump + 1; index <= end; index++)
        {
            depth += arms[index - jump - 1];
            skippable[index - jump - 1] = depth > 0 || handlers[index];
        }
        return skippable;
    }
}
