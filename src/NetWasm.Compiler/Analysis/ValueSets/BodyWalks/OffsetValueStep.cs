// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// The subtraction of a constant in front of a lowered switch, or its addition.
internal sealed class OffsetValueStep : IValueFlowStep
{
    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.Subtract, CilOperation.Add];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        if (walk.Top.Constant is not { } amount || amount == int.MinValue) return false;
        walk.Pop();
        walk.Push(walk.After(walk.Pop(), ValueTransform.Subtract(instruction.Operation == CilOperation.Add ? -amount : amount)));
        return true;
    }
}
