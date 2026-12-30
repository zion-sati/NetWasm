// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// One for each batch of queries.
internal sealed class RecordedObjectInliner(IPassedObjectInliner objects) : IPassedObjectInliner, IUsedInstructionReader
{
    private readonly IPassedObjectInliner _objects = objects ?? throw new ArgumentNullException(nameof(objects));

    public int Most { get; private set; }

    public PassedObjectInlining Inline(MethodInstanceModel method, CilMethodBody body, int maximumInstructions, int maximumDepth)
    {
        var inlining = _objects.Inline(method, body, maximumInstructions, maximumDepth);
        Most = Math.Max(Most, inlining.BroughtIn);
        return inlining;
    }
}
