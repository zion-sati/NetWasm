// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface ISkippableLoopInstructionFinder
{
    // Whether each instruction of the loop, from the entry jump's successor to the backward branch, can be skipped on
    // an iteration that goes on: one inside the arm of a forward branch that lands in the loop, or in a handler. A
    // branch out of the loop ends the iteration, so code after it still runs on every iteration but the last.
    bool[] Find(int[] targets, bool[] handlers, int jump, int end);
}

// For a pass that computes a value ahead of a Roslyn loop only where every iteration computes it.
internal sealed class SkippableLoopInstructionFinder : ISkippableLoopInstructionFinder
{
    public bool[] Find(int[] targets, bool[] handlers, int jump, int end)
    {
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(handlers);
        // Each forward branch adds one at its successor and takes it back at its landing.
        var arms = new int[end - jump + 1];
        for (var source = jump + 1; source <= end; source++)
        {
            var target = targets[source];
            if (target <= source || target > end) continue;
            arms[source + 1 - jump - 1]++;
            arms[target - jump - 1]--;
        }
        var rare = new bool[end - jump];
        var depth = 0;
        for (var index = jump + 1; index <= end; index++)
        {
            depth += arms[index - jump - 1];
            rare[index - jump - 1] = depth > 0 || handlers[index];
        }
        return rare;
    }
}
