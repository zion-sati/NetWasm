// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A value dropped goes nowhere, and neither does an address.
internal sealed class DroppedValueStep : IValueFlowStep
{
    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.Pop];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        walk.Pop();
        return true;
    }
}
