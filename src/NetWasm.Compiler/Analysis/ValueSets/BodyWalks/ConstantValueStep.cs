// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// An integer constant, null and a string literal.
internal sealed class ConstantValueStep : IValueFlowStep
{
    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.LoadInt32, CilOperation.LoadNull, CilOperation.LoadString];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        if (instruction.Operation == CilOperation.LoadString)
        {
            walk.Push(ValueSource.Object);
            return true;
        }
        var constant = instruction.Operand is CilOperand.ConstantI4 { Value: var value } ? value : 0;
        walk.Push(walk.New(ValueSource.Constant(ValueSet.Of(constant))) with { Constant = constant });
        return true;
    }
}
