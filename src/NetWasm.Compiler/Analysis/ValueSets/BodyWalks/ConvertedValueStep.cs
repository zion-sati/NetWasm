// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// A conversion to 32 bits keeps a value, and one to fewer keeps 0 to 127.
internal sealed class ConvertedValueStep : IValueFlowStep
{
    public IReadOnlyList<CilOperation> Operations { get; } =
        [CilOperation.ConvertInt32, CilOperation.ConvertInt32Unsigned, CilOperation.ConvertNumeric];

    public bool Apply(CilInstruction instruction, ValueWalk walk)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(walk);
        var isNarrowing = instruction.Operation == CilOperation.ConvertNumeric;
        if (isNarrowing && instruction.Operand is not CilOperand.NumericConversion { BitWidth: <= 32, Native: false }) return false;
        walk.Push(walk.After(walk.Pop(), isNarrowing ? ValueTransform.Narrow : ValueTransform.Identity));
        return true;
    }
}
