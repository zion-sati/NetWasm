// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// One for each batch of queries. Once the plans went through more than they may, nothing is planned any more.
internal sealed class RecordedObjectInliner(IPassedObjectInliner objects, long maximumWalk) : IPassedObjectInliner, IUsedInstructionReader
{
    private readonly IPassedObjectInliner _objects = objects ?? throw new ArgumentNullException(nameof(objects));

    public int Most { get; private set; }

    public long Walked { get; private set; }

    public bool HadWalk => Walked <= maximumWalk;

    public PassedObjectInlining Inline(MethodInstanceModel method, CilMethodBody body, int maximumInstructions, int maximumDepth)
    {
        if (!HadWalk) return new(null, 0, 0);
        var inlining = _objects.Inline(method, body, maximumInstructions, maximumDepth);
        Most = Math.Max(Most, inlining.BroughtIn);
        // Each depth is a plan of the whole body, and so is the look that finds no call left.
        Walked += (long)body.NonNopInstructionCount * (inlining.Depth + 1);
        return inlining;
    }
}
