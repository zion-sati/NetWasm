// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// An iteration can go by without an inner loop, whose own iterations may still each run the instruction.
internal sealed class RareLoopInstructionFinder(ISkippableLoopInstructionFinder skippable) : IRareLoopInstructionFinder
{
    private readonly ISkippableLoopInstructionFinder _skippable = skippable ?? throw new ArgumentNullException(nameof(skippable));

    public bool[] Find(LoopFieldMethod method, RoslynLoop loop)
    {
        ArgumentNullException.ThrowIfNull(method);
        var rare = _skippable.Find(method.Layout, method.Handlers, loop);
        foreach (var inner in method.Loops.Where(inner => inner.Jump > loop.Jump && inner.End <= loop.End))
        {
            var skipped = _skippable.Find(method.Layout, method.Handlers, inner);
            for (var index = 0; index < skipped.Length; index++) rare[inner.Jump - loop.Jump + index] &= skipped[index];
        }
        return rare;
    }
}
